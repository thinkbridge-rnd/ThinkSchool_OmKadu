using QuotesApi.Services;

namespace Quotes.Tests.Integration.Support;

/// <summary>A clock the test controls: it only moves when the test calls Advance.</summary>
public sealed class FakeClock(DateTimeOffset start) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = start;

    public void Advance(TimeSpan by) => UtcNow += by;
}
