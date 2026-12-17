using QuotesApi.Services;

namespace QuotesApi.Tests.ClockTesting;

public class QuoteFactoryTests
{
    [Fact]
    public void Create_ShouldUseTimeFromInjectedClock()
    {
        var fixedTime = new DateTimeOffset(
            2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

        var clock = new Clock(fixedTime);
        var factory = new QuotesApi.Services.QuoteFactory(clock);

        var quote = factory.Create("Om.K", "Clock testing string");

        Assert.Equal(fixedTime.UtcDateTime, quote.CreatedAt);
        Assert.Equal("Om.K", quote.Author);
        Assert.Equal("Clock testing string", quote.Text);
    }
}