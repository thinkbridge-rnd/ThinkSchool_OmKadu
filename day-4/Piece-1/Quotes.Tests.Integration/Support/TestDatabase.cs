using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Support;

/// <summary>
/// A migrated, empty database of its own for a test that works with the service layer directly
/// (no web app). Dropped on dispose. NewContext() hands out a fresh DbContext each time, like one
/// DbContext per HTTP request in production.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly SqlServerFixture _sql;
    private readonly string _name;
    private readonly string _connectionString;

    private TestDatabase(SqlServerFixture sql, string name, string connectionString)
    {
        _sql = sql;
        _name = name;
        _connectionString = connectionString;
    }

    public static async Task<TestDatabase> CreateAsync(SqlServerFixture sql)
    {
        var (name, connectionString) = sql.NewDatabase();
        var database = new TestDatabase(sql, name, connectionString);
        await using var context = database.NewContext();
        await context.Database.MigrateAsync();   // the same migrations production runs
        return database;
    }

    public QuotesDbContext NewContext() =>
        new(new DbContextOptionsBuilder<QuotesDbContext>().UseSqlServer(_connectionString).Options);

    public ValueTask DisposeAsync() => new(_sql.DropDatabaseAsync(_name));
}
