using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quotes.Tests.Integration.Support;
using QuotesApi.Data;
using QuotesApi.Models;

namespace Quotes.Tests.Integration.Database;

/// <summary>
/// The reason this suite runs on real SQL Server: behaviours that an in-memory SQLite database
/// gets wrong, or silently forgives. Each test would have passed (or been impossible) on SQLite.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class SqlServerBehaviourTests : ApiTestBase
{
    public SqlServerBehaviourTests(SqlServerFixture sql) : base(sql)
    {
    }

    // ---------- collation ----------

    [Fact]
    public async Task UsersTable_WhenTwoEmailsDifferOnlyInCase_TheDatabaseItselfRejectsTheSecond()
    {
        // Arrange: bypass the app's own lower-casing and talk to the table directly
        _ = Factory.CreateClient();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();
        db.Users.Add(new User { Id = Guid.NewGuid(), Email = "alice@example.com", PasswordHash = "x" });
        await db.SaveChangesAsync();
        db.Users.Add(new User { Id = Guid.NewGuid(), Email = "ALICE@EXAMPLE.COM", PasswordHash = "x" });

        // Act
        var act = () => db.SaveChangesAsync();

        // Assert: 2601 = duplicate key in a unique index
        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        exception.Which.InnerException.Should().BeOfType<SqlException>()
            .Which.Number.Should().BeOneOf(2601, 2627);
    }

    [Fact]
    public async Task UsersTable_EmailLookupIgnoresCase()
    {
        // Arrange
        _ = Factory.CreateClient();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();
        db.Users.Add(new User { Id = Guid.NewGuid(), Email = "alice@example.com", PasswordHash = "x" });
        await db.SaveChangesAsync();

        // Act
        var found = await db.Users.CountAsync(user => user.Email == "ALICE@Example.COM");

        // Assert
        found.Should().Be(1);
    }

    [Fact]
    public async Task UsersTable_EmailColumnUsesTheExplicitCaseInsensitiveCollation()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var collation = await Factory.QueryStringsAsync(
            "SELECT COLLATION_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Users' AND COLUMN_NAME = 'Email'");

        // Assert: pinned by the model, not inherited from whatever the server default happens to be
        collation.Should().ContainSingle().Which.Should().Be("SQL_Latin1_General_CP1_CI_AS");
    }

    // ---------- datetime precision ----------

    [Fact]
    public async Task QuotesCreatedAt_KeepsSubMillisecondPrecisionThroughTheDatabase()
    {
        // Arrange: 0.1234567 s. The old SQL Server `datetime` type rounds to ~3 ms and would fail this.
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        Factory.Clock.Advance(TimeSpan.FromTicks(1_234_567));
        var created = await client.CreateQuoteAsync();

        // Act: read it back from the database through a second request
        var fetched = await Factory.CreateAnonymousClient().GetFromJsonAsync<QuoteDto>($"/api/quotes/{created.Id}");

        // Assert
        fetched!.CreatedAt.Should().Be(Factory.Clock.UtcNow.UtcDateTime);
    }

    [Fact]
    public async Task QuotesCreatedAt_IsStoredAsDatetime2()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var type = await Factory.QueryStringsAsync(
            "SELECT DATA_TYPE AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Quotes' AND COLUMN_NAME = 'CreatedAt'");

        // Assert
        type.Should().ContainSingle().Which.Should().Be("datetime2");
    }

    // ---------- text encoding ----------

    [Fact]
    public async Task Quotes_WithUnicodeAuthorAndText_RoundTripUnchanged()
    {
        // Arrange: a varchar column would turn these into question marks
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var created = await client.CreateQuoteAsync("Zoë Müller 田中", "日本語 – ελληνικά – 😀 quote");

        // Act
        var fetched = await Factory.CreateAnonymousClient().GetFromJsonAsync<QuoteDto>($"/api/quotes/{created.Id}");

        // Assert
        fetched!.Author.Should().Be("Zoë Müller 田中");
        fetched.Text.Should().Be("日本語 – ελληνικά – 😀 quote");
    }

    // ---------- concurrency / transaction behaviour ----------

    [Fact]
    public async Task Refresh_WhenTwoRequestsPresentTheSameTokenAtOnce_ExactlyOneWins()
    {
        // Arrange: SQLite serialises every writer, so this race can't really happen there.
        // On SQL Server two requests genuinely run in parallel (READ COMMITTED by default).
        var (_, tokens) = await Factory.CreateAnonymousClient().RegisterAndLoginAsync();
        var first = Factory.CreateAnonymousClient();
        var second = Factory.CreateAnonymousClient();

        // Act
        var responses = await Task.WhenAll(
            first.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = tokens.RefreshToken }),
            second.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = tokens.RefreshToken }));

        // Assert: never two winners (that would be a token-theft hole), never two failures
        responses.Select(r => r.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Unauthorized]);
    }
}
