using System.IdentityModel.Tokens.Jwt;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Quotes.Tests.Integration.Support;
using QuotesApi.Auth;
using QuotesApi.DTOs;
using QuotesApi.Services;

namespace Quotes.Tests.Integration.Services;

/// <summary>
/// Real AuthService + real SQL Server (Testcontainers, a fresh migrated database per test) + a fake
/// clock. These live in the integration project because they need a real database. Every service call gets its own
/// DbContext via Sut(), just like one DbContext per HTTP request in production; reusing one
/// context would hand back stale cached entities and hide the database state we want to test.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class AuthServiceTests
{
    private readonly SqlServerFixture _sql;

    public AuthServiceTests(SqlServerFixture sql) => _sql = sql;

    private static readonly DateTimeOffset Start = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private const string Email = "alice@example.com";
    private const string Password = "Passw0rd!";

    private static readonly JwtSettings Jwt = new(
        "QuotesApi", "QuotesApiClient", Enumerable.Repeat((byte)7, 32).ToArray(), AccessTokenSeconds: 900);

    // A new service instance (and new DbContext) per call.
    private static AuthService Sut(TestDatabase db, FakeClock clock, ILogger<AuthService>? logger = null) =>
        new(db.NewContext(), Jwt, clock, logger ?? Substitute.For<ILogger<AuthService>>());

    private static RegisterRequest Register(string email = Email) => new() { Email = email, Password = Password };

    private static LoginRequest Login(string email = Email, string password = Password) =>
        new() { Email = email, Password = password };

    // ---------------- RegisterAsync ----------------

    [Fact]
    public async Task RegisterAsync_WithNewEmail_ReturnsIdAndStoresHashedPassword()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);

        // Act
        var id = await Sut(db, clock).RegisterAsync(Register("  Alice@Example.COM "), default);

        // Assert
        id.Should().NotBeNull();
        var user = await db.NewContext().Users.SingleAsync();
        user.Email.Should().Be("alice@example.com");           // trimmed + lower-cased
        user.PasswordHash.Should().NotBe(Password);             // never stored in plain text
        user.PasswordHash.Should().StartWith("$2");             // BCrypt
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailExistsWithDifferentCasing_ReturnsNull()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register("alice@example.com"), default);

        // Act
        var duplicate = await Sut(db, clock).RegisterAsync(Register("ALICE@example.com"), default);

        // Assert
        duplicate.Should().BeNull();
        (await db.NewContext().Users.CountAsync()).Should().Be(1);
    }

    // ---------------- LoginAsync ----------------

    [Fact]
    public async Task LoginAsync_WithValidCredentials_ReturnsTokensAndStoresOnlyTheRefreshTokenHash()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);

        // Act
        var tokens = await Sut(db, clock).LoginAsync(Login(), default);

        // Assert
        tokens.Should().NotBeNull();
        tokens!.ExpiresIn.Should().Be(900);
        var stored = await db.NewContext().RefreshTokens.SingleAsync();
        stored.TokenHash.Should().NotBe(tokens.RefreshToken);        // hashed at rest
        stored.ExpiresAt.Should().Be(Start.AddDays(7));              // 7 days from the fake clock
        stored.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task LoginAsync_WithValidCredentials_IssuesAccessTokenValidForConfiguredSecondsFromClock()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);

        // Act
        var tokens = await Sut(db, clock).LoginAsync(Login(), default);

        // Assert
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens!.AccessToken);
        jwt.ValidFrom.Should().Be(Start.UtcDateTime);
        jwt.ValidTo.Should().Be(Start.AddSeconds(900).UtcDateTime);
        jwt.Claims.Should().Contain(c => c.Type == "scope" && c.Value == "quotes.write");
        jwt.Claims.Should().Contain(c => c.Type == "scope" && c.Value == "quotes.read");
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ReturnsNullAndIssuesNoRefreshToken()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);

        // Act
        var tokens = await Sut(db, clock).LoginAsync(Login(password: "wrong-password"), default);

        // Assert
        tokens.Should().BeNull();
        (await db.NewContext().RefreshTokens.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ReturnsNull()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);

        // Act
        var tokens = await Sut(db, clock).LoginAsync(Login("nobody@example.com"), default);

        // Assert
        tokens.Should().BeNull();
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordExceeds72Bytes_ReturnsNullWithoutHashing()
    {
        // Arrange (BCrypt silently ignores bytes past 72, so these are rejected up front)
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);

        // Act
        var tokens = await Sut(db, clock).LoginAsync(Login(password: new string('p', 73)), default);

        // Assert
        tokens.Should().BeNull();
    }

    // ---------------- RefreshAsync: rotation ----------------

    [Fact]
    public async Task RefreshAsync_WithValidToken_RotatesWithinTheSameFamilyAndRevokesTheOldToken()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);
        clock.Advance(TimeSpan.FromMinutes(5));

        // Act
        var rotated = await Sut(db, clock).RefreshAsync(login!.RefreshToken, default);

        // Assert
        rotated.Should().NotBeNull();
        rotated!.RefreshToken.Should().NotBe(login.RefreshToken);
        var rows = await db.NewContext().RefreshTokens.AsNoTracking().ToListAsync();
        rows.Should().HaveCount(2);
        rows.Select(r => r.FamilyId).Distinct().Should().HaveCount(1);
        var old = rows.Single(r => r.RevokedAt != null);
        old.RevokedAt.Should().Be(Start.AddMinutes(5));
        old.ReplacedByTokenHash.Should().Be(rows.Single(r => r.RevokedAt == null).TokenHash);
    }

    [Fact]
    public async Task RefreshAsync_WhenLegitimatelyRotated_LogsNoSecurityWarning()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        var logger = Substitute.For<ILogger<AuthService>>();
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);

        // Act
        await Sut(db, clock, logger).RefreshAsync(login!.RefreshToken, default);

        // Assert
        logger.DidNotReceive().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<Arg.AnyType>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<Arg.AnyType, Exception?, string>>());
    }

    // ---------------- RefreshAsync: reuse detection ----------------

    [Fact]
    public async Task RefreshAsync_WhenAnAlreadyRotatedTokenIsReplayed_ReturnsNull()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);
        await Sut(db, clock).RefreshAsync(login!.RefreshToken, default);   // legitimate use

        // Act
        var replay = await Sut(db, clock).RefreshAsync(login.RefreshToken, default);

        // Assert
        replay.Should().BeNull();
    }

    [Fact]
    public async Task RefreshAsync_WhenAnAlreadyRotatedTokenIsReplayed_RevokesTheWholeFamily()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);
        var rotated = await Sut(db, clock).RefreshAsync(login!.RefreshToken, default);
        await Sut(db, clock).RefreshAsync(login.RefreshToken, default);    // the replay

        // Act: the newest token was never misused, but its family is now burned
        var newest = await Sut(db, clock).RefreshAsync(rotated!.RefreshToken, default);

        // Assert
        newest.Should().BeNull();
        var rows = await db.NewContext().RefreshTokens.AsNoTracking().ToListAsync();
        rows.Should().OnlyContain(r => r.RevokedAt != null);
    }

    [Fact]
    public async Task RefreshAsync_WhenAnAlreadyRotatedTokenIsReplayed_LogsOneSecurityWarning()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        var logger = Substitute.For<ILogger<AuthService>>();
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);
        await Sut(db, clock).RefreshAsync(login!.RefreshToken, default);

        // Act
        await Sut(db, clock, logger).RefreshAsync(login.RefreshToken, default);

        // Assert
        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<Arg.AnyType>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<Arg.AnyType, Exception?, string>>());
    }

    [Fact]
    public async Task RefreshAsync_WhenReplayHappensInADifferentFamily_LeavesOtherFamiliesAlone()
    {
        // Arrange: Alice logs in on two devices = two independent families
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);
        var phone = await Sut(db, clock).LoginAsync(Login(), default);
        var laptop = await Sut(db, clock).LoginAsync(Login(), default);
        await Sut(db, clock).RefreshAsync(phone!.RefreshToken, default);

        // Act: the phone's old token is replayed
        await Sut(db, clock).RefreshAsync(phone.RefreshToken, default);
        var laptopStillWorks = await Sut(db, clock).RefreshAsync(laptop!.RefreshToken, default);

        // Assert
        laptopStillWorks.Should().NotBeNull();
    }

    // ---------------- RefreshAsync: expiry (fake clock) ----------------

    [Theory]
    [InlineData(7 * 24 * 60 - 1, true)]   // one minute before the 7-day limit
    [InlineData(7 * 24 * 60, false)]      // exactly at the limit counts as expired
    [InlineData(8 * 24 * 60, false)]      // a day past it
    public async Task RefreshAsync_AroundTheSevenDayExpiry_OnlyAcceptsTokensBeforeTheLimit(
        int minutesLater, bool expectedAccepted)
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);
        clock.Advance(TimeSpan.FromMinutes(minutesLater));

        // Act
        var result = await Sut(db, clock).RefreshAsync(login!.RefreshToken, default);

        // Assert
        (result is not null).Should().Be(expectedAccepted);
    }

    [Fact]
    public async Task RefreshAsync_WhenTokenIsExpired_RevokesItAndDoesNotTriggerReuseWarning()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        var logger = Substitute.For<ILogger<AuthService>>();
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);
        clock.Advance(TimeSpan.FromDays(8));

        // Act
        var result = await Sut(db, clock, logger).RefreshAsync(login!.RefreshToken, default);

        // Assert
        result.Should().BeNull();
        var stored = await db.NewContext().RefreshTokens.AsNoTracking().SingleAsync();
        stored.RevokedAt.Should().Be(clock.UtcNow);
        logger.DidNotReceive().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<Arg.AnyType>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<Arg.AnyType, Exception?, string>>());
    }

    // ---------------- RefreshAsync: bad input ----------------

    [Fact]
    public async Task RefreshAsync_WithATokenThatWasNeverIssued_ReturnsNull()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);

        // Act
        var result = await Sut(db, clock).RefreshAsync("this-token-was-never-issued", default);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RefreshAsync_WithBlankToken_ReturnsNull(string blank)
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);

        // Act
        var result = await Sut(db, clock).RefreshAsync(blank, default);

        // Assert
        result.Should().BeNull();
    }

    // ---------------- LogoutAsync ----------------

    [Fact]
    public async Task LogoutAsync_WithAValidToken_MakesThatTokenUnusableForRefresh()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        await Sut(db, clock).RegisterAsync(Register(), default);
        var login = await Sut(db, clock).LoginAsync(Login(), default);

        // Act
        await Sut(db, clock).LogoutAsync(login!.RefreshToken, default);
        var refreshAfterLogout = await Sut(db, clock).RefreshAsync(login.RefreshToken, default);

        // Assert
        refreshAfterLogout.Should().BeNull();
    }

    [Fact]
    public async Task LogoutAsync_WithAnUnknownToken_DoesNotThrow()
    {
        // Arrange
        await using var db = await TestDatabase.CreateAsync(_sql);
        var clock = new FakeClock(Start);
        var sut = Sut(db, clock);

        // Act
        var act = () => sut.LogoutAsync("never-issued", default);

        // Assert
        await act.Should().NotThrowAsync();
    }
}
