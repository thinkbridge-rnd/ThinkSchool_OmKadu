using Microsoft.Data.SqlClient;

namespace Quotes.Tests.Integration.Support;

/// <summary>
/// xUnit creates a NEW instance of the test class for every test, so this constructor gives each
/// test its own app, its own clock and its own SQL Server DATABASE (inside the shared container).
/// The app creates that database itself by running its migrations on startup.
/// Concrete test classes must carry [Collection(SqlServerCollection.Name)] and pass the fixture up.
/// </summary>
public abstract class ApiTestBase : IAsyncLifetime
{
    private readonly SqlServerFixture _sql;
    private readonly List<(QuotesApiFactory Factory, string Database)> _created = [];

    protected ApiTestBase(SqlServerFixture sql)
    {
        _sql = sql;
        Factory = NewFactory();
    }

    protected QuotesApiFactory Factory { get; }

    /// <summary>Another independent app on ANOTHER fresh database (for tests that compare two worlds).</summary>
    protected QuotesApiFactory NewFactory()
    {
        var (name, connectionString) = _sql.NewDatabase();
        var factory = new QuotesApiFactory(connectionString);
        _created.Add((factory, name));
        return factory;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var (factory, _) in _created)
        {
            await factory.DisposeAsync();
        }

        SqlConnection.ClearAllPools();
        foreach (var (_, database) in _created)
        {
            await _sql.DropDatabaseAsync(database);
        }
    }
}
