namespace Quotes.Tests.Integration.Support;

/// <summary>
/// xUnit creates a NEW instance of the test class for every test, so this constructor gives each
/// test its own app, its own in-memory database and its own clock. Nothing is shared.
/// </summary>
public abstract class ApiTestBase : IDisposable
{
    protected QuotesApiFactory Factory { get; } = new();

    public void Dispose() => Factory.Dispose();
}
