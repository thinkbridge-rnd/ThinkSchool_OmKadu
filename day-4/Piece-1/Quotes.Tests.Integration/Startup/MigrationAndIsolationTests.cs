using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quotes.Tests.Integration.Support;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Startup;

[Collection(SqlServerCollection.Name)]
public class MigrationAndIsolationTests : ApiTestBase
{
    public MigrationAndIsolationTests(SqlServerFixture sql) : base(sql)
    {
    }

    // ---------- the app applies its EF migrations while it starts ----------

    [Fact]
    public async Task Startup_OnAnEmptyServer_CreatesTheDatabaseAndAppliesEveryMigration()
    {
        // Arrange
        _ = Factory.CreateClient();   // booting the app is what runs Database.Migrate()
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();

        // Act
        var applied = await db.Database.GetAppliedMigrationsAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();

        // Assert
        applied.Should().ContainSingle(name => name.EndsWith("_InitialCreate"));
        pending.Should().BeEmpty();
    }

    [Fact]
    public async Task Startup_CreatesTheTablesTheAppNeeds()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var tables = await Factory.QueryStringsAsync("SELECT name AS [Value] FROM sys.tables");

        // Assert
        tables.Should().Contain(["Quotes", "Users", "RefreshTokens", "__EFMigrationsHistory"]);
    }

    [Fact]
    public async Task Startup_CreatesTheUniqueEmailIndexAndTheRefreshTokenIndexes()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var unique = await Factory.QueryStringsAsync(
            "SELECT name AS [Value] FROM sys.indexes WHERE is_unique = 1 AND name = 'IX_Users_Email'");
        var all = await Factory.QueryStringsAsync(
            "SELECT name AS [Value] FROM sys.indexes WHERE name IS NOT NULL");

        // Assert
        unique.Should().ContainSingle();
        all.Should().Contain(["IX_RefreshTokens_UserId", "IX_RefreshTokens_FamilyId"]);
    }

    [Fact]
    public async Task Startup_GivesTheQuotesTableItsOwnerIdColumn()
    {
        // Arrange
        _ = Factory.CreateClient();

        // Act
        var columns = await Factory.QueryStringsAsync(
            "SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Quotes'");

        // Assert
        columns.Should().Contain(["Id", "Author", "Text", "CreatedAt", "OwnerId"]);
    }

    [Fact]
    public async Task Startup_OnADatabaseThatIsAlreadyMigrated_IsANoOpAndKeepsTheData()
    {
        // Arrange: one app creates data, then a SECOND app boots on the same, already-migrated database
        var created = await Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write)
            .CreateQuoteAsync("Alice", "survives a restart");
        await using var restarted = new QuotesApiFactory(Factory.ConnectionString);

        // Act
        var response = await restarted.CreateAnonymousClient().GetAsync($"/api/quotes/{created.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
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
        var other = NewFactory();   // another app on another, empty database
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

        // Assert: if another test had left a row behind, the identity value would be higher
        first.Id.Should().Be(1);
    }
}
