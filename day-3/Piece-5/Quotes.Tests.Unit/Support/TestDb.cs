using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;

namespace Quotes.Tests.Unit.Support;

/// <summary>
/// A real SQLite database that lives only in memory for one test. It is real SQL (so the
/// production queries, including ExecuteUpdate, are exercised) but needs no file and is thrown
/// away on Dispose. The connection must stay open or the in-memory database disappears.
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestDb()
    {
        _connection.Open();
        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    /// <summary>A fresh context on the same database, like one DbContext per HTTP request.</summary>
    public QuotesDbContext NewContext() =>
        new(new DbContextOptionsBuilder<QuotesDbContext>().UseSqlite(_connection).Options);

    public void Dispose() => _connection.Dispose();
}
