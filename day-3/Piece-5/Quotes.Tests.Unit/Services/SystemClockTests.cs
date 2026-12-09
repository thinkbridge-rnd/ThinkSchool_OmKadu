using FluentAssertions;
using QuotesApi.Services;

namespace Quotes.Tests.Unit.Services;

public class SystemClockTests
{
    [Fact]
    public void UtcNow_ReturnsTheCurrentTimeInUtc()
    {
        // Arrange
        var sut = new SystemClock_();
        var before = DateTimeOffset.UtcNow;

        // Act
        var now = sut.UtcNow;

        // Assert
        var after = DateTimeOffset.UtcNow;
        now.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        now.Offset.Should().Be(TimeSpan.Zero);
    }
}
