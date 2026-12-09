using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Startup;

public class SchemaAndIsolationTests : ApiTestBase
{
    // ---------- schema is created/upgraded while the app starts ----------

    [Fact]
    public async Task Startup_OnAnEmptyDatabase_CreatesTheTablesTheAppNeeds()
    {
        // Arrange
        _ = Factory.CreateClient();   // booting the app is what creates the schema

        // Act
        var tables = await Factory.SchemaObjectsAsync("table");

        // Assert
        tables.Should().Contain(["Quotes", "Users", "RefreshTokens"]);
    }

    [Fact]
    public async Task Startup_OnAnEmptyDatabase_CreatesTheUniqueEmailAndRefreshTokenIndexes()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var indexes = await Factory.SchemaObjectsAsync("index");

        // Assert
        indexes.Should().Contain(["IX_Users_Email", "IX_RefreshTokens_UserId", "IX_RefreshTokens_FamilyId"]);
    }

    [Fact]
    public async Task Startup_OnAnEmptyDatabase_GivesTheQuotesTableAnOwnerIdColumn()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var columns = await Factory.ColumnsOfAsync("Quotes");

        // Assert
        columns.Should().Contain(["Id", "Author", "Text", "CreatedAt", "OwnerId"]);
    }

    [Fact]
    public async Task Startup_OnALegacyDatabaseWithoutOwnerId_AddsTheColumnAndKeepsTheOldRow()
    {
        // Arrange: an old-shaped database exists BEFORE the app starts
        Factory.UseLegacyQuotesSchema();

        // Act
        var client = Factory.CreateAnonymousClient();   // boots the app -> upgrade runs
        var legacy = await client.GetFromJsonAsync<QuoteDto>("/api/quotes/1");

        // Assert
        (await Factory.ColumnsOfAsync("Quotes")).Should().Contain("OwnerId");
        legacy!.Author.Should().Be("Legacy");
        legacy.OwnerId.Should().BeNull();
    }

    [Fact]
    public async Task Startup_OnALegacyDatabase_StillAcceptsNewOwnedQuotes()
    {
        // Arrange
        Factory.UseLegacyQuotesSchema();
        var userId = Guid.NewGuid();
        var writer = Factory.CreateClientFor(userId, Permission.Read, Permission.Write);

        // Act
        var created = await writer.CreateQuoteAsync();

        // Assert
        created.OwnerId.Should().Be(userId.ToString());
        created.Id.Should().BeGreaterThan(1);   // after the legacy row
    }

    // ---------- isolation: tests never share state ----------

    [Fact]
    public async Task TwoFactories_DoNotShareDataOrUsers()
    {
        // Arrange
        var writerA = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        await writerA.CreateQuoteAsync("Only in A", "this lives in database A");
        var (email, _) = await Factory.CreateAnonymousClient().RegisterAndLoginAsync();

        // Act
        using var other = new QuotesApiFactory();
        var quotesInB = await other.CreateAnonymousClient().GetFromJsonAsync<List<QuoteDto>>("/api/quotes");
        var loginInB = await other.CreateAnonymousClient().PostAsJsonAsync("/api/auth/login",
            new { email, password = ApiHelpers.Password });

        // Assert
        quotesInB.Should().BeEmpty();
        loginInB.StatusCode.Should().Be(HttpStatusCode.Unauthorized);   // user from A does not exist in B
    }

    [Fact]
    public async Task EachTestStartsWithAnEmptyDatabase_ProvedByTheFirstQuoteGettingIdOne()
    {
        // Arrange
        var writer = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);

        // Act
        var first = await writer.CreateQuoteAsync();

        // Assert: if another test had left a row behind, the id would be higher
        first.Id.Should().Be(1);
    }
}
