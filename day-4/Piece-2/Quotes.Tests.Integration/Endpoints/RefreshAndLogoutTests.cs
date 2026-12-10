using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class RefreshAndLogoutTests : ApiTestBase
{
    public RefreshAndLogoutTests(SqlServerFixture sql) : base(sql)
    {
    }
    private static Task<HttpResponseMessage> Refresh(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = refreshToken });

    [Fact]
    public async Task Refresh_WithAValidToken_Returns200AndARotatedPair()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        var (_, first) = await client.RegisterAndLoginAsync();

        // Act
        var response = await Refresh(client, first.RefreshToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var second = await response.Content.ReadFromJsonAsync<TokenDto>();
        second!.RefreshToken.Should().NotBe(first.RefreshToken);
        second.AccessToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Refresh_WhenAnOldTokenIsReplayed_Returns401AndTheNewestTokenIsRevokedToo()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        var (_, first) = await client.RegisterAndLoginAsync();
        var second = (await (await Refresh(client, first.RefreshToken)).Content.ReadFromJsonAsync<TokenDto>())!;

        // Act
        var replay = await Refresh(client, first.RefreshToken);
        var newest = await Refresh(client, second.RefreshToken);

        // Assert
        replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        newest.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_WithATokenThatWasNeverIssued_Returns401()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await Refresh(client, "this-token-was-never-issued");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_WhenTheTokenPropertyIsMissingFromTheBody_Returns400()
    {
        // Arrange: the property is `required`, so the JSON binder rejects the request before
        // the app's own validation runs (that rejection has an empty body, not ProblemDetails)
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/refresh", new { });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Refresh_WithAnEmptyToken_Returns400ProblemDetails()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = "" });

        // Assert
        var errors = (await response.ShouldBeProblemAsync(400)).ValidationErrors();
        errors.Should().ContainKey("RefreshToken");
    }

    [Fact]
    public async Task Refresh_AfterTheSevenDayLifetimeOnTheFakeClock_Returns401()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        var (_, tokens) = await client.RegisterAndLoginAsync();
        Factory.Clock.Advance(TimeSpan.FromDays(7));

        // Act
        var response = await Refresh(client, tokens.RefreshToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_JustBeforeTheSevenDayLifetimeEnds_StillReturns200()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        var (_, tokens) = await client.RegisterAndLoginAsync();
        Factory.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1));

        // Act
        var response = await Refresh(client, tokens.RefreshToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_Returns204AndTheTokenCanNoLongerBeRefreshed()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        var (_, tokens) = await client.RegisterAndLoginAsync();

        // Act
        var logout = await client.PostAsJsonAsync("/api/auth/logout", new { refresh_token = tokens.RefreshToken });
        var refresh = await Refresh(client, tokens.RefreshToken);

        // Assert
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_WhenTheTokenPropertyIsMissingFromTheBody_Returns400()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/logout", new { });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Logout_WithAnEmptyToken_Returns400ProblemDetails()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/logout", new { refresh_token = "" });

        // Assert
        await response.ShouldBeProblemAsync(400);
    }
}
