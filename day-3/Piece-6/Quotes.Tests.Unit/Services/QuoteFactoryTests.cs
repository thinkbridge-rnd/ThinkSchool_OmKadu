using FluentAssertions;
using Quotes.Tests.Unit.Support;
using QuotesApi.Services;

namespace Quotes.Tests.Unit.Services;

public class QuoteFactoryTests
{
    private static readonly DateTimeOffset Start = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithValidInput_ReturnsQuoteStampedWithClockTime()
    {
        // Arrange
        var clock = new FakeClock(Start);
        var sut = new QuoteFactory(clock);

        // Act
        var result = sut.Create("Om K", "Clock testing string");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Quote!.Author.Should().Be("Om K");
        result.Quote.Text.Should().Be("Clock testing string");
        result.Quote.CreatedAt.Should().Be(Start.UtcDateTime);
    }

    [Fact]
    public void Create_WhenClockAdvancesBetweenCalls_UsesTheLatestTime()
    {
        // Arrange
        var clock = new FakeClock(Start);
        var sut = new QuoteFactory(clock);
        var first = sut.Create("Alice", "first quote text");

        // Act
        clock.Advance(TimeSpan.FromHours(3));
        var second = sut.Create("Alice", "second quote text");

        // Assert
        first.Quote!.CreatedAt.Should().Be(Start.UtcDateTime);
        second.Quote!.CreatedAt.Should().Be(Start.AddHours(3).UtcDateTime);
    }

    [Fact]
    public void Create_WhenInputHasSurroundingWhitespace_TrimsAuthorAndText()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("  Alice  ", "\t padded quote text \n");

        // Assert
        result.Quote!.Author.Should().Be("Alice");
        result.Quote.Text.Should().Be("padded quote text");
    }

    [Fact]
    public void Create_WhenOwnerIdIsGiven_SetsOwner()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("Alice", "owned quote text", ownerId: "user-42");

        // Assert
        result.Quote!.OwnerId.Should().Be("user-42");
    }

    [Fact]
    public void Create_WhenOwnerIdIsOmitted_LeavesOwnerNull()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("Alice", "ownerless quote text");

        // Assert
        result.Quote!.OwnerId.Should().BeNull();
    }

    [Theory]
    [InlineData(2)]    // exactly the minimum
    [InlineData(100)]  // exactly the maximum
    public void Create_WhenAuthorLengthIsAtTheLimits_Succeeds(int authorLength)
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create(new string('a', authorLength), "a valid quote text");

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(5)]    // exactly the minimum
    [InlineData(500)]  // exactly the maximum
    public void Create_WhenTextLengthIsAtTheLimits_Succeeds(int textLength)
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("Alice", new string('t', textLength));

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void Create_WhenAuthorIsMissingOrBlank_FailsWithAuthorRequired(string? author)
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create(author, "a valid quote text");

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Quote.Should().BeNull();
        result.Errors.Should().ContainKey("Author")
            .WhoseValue.Should().ContainSingle().Which.Should().Contain("required");
    }

    [Theory]
    [InlineData("a", "at least 2")]                  // too short
    [InlineData(" a ", "at least 2")]                // too short once trimmed
    public void Create_WhenAuthorIsTooShort_FailsWithMinimumMessage(string author, string expectedMessagePart)
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create(author, "a valid quote text");

        // Assert
        result.Errors["Author"].Should().ContainSingle().Which.Should().Contain(expectedMessagePart);
    }

    [Fact]
    public void Create_WhenAuthorIsTooLong_FailsWithMaximumMessage()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create(new string('a', 101), "a valid quote text");

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors["Author"].Should().ContainSingle().Which.Should().Contain("at most 100");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("      ")]
    public void Create_WhenTextIsMissingOrBlank_FailsWithTextRequired(string? text)
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("Alice", text);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainKey("Text")
            .WhoseValue.Should().ContainSingle().Which.Should().Contain("required");
    }

    [Fact]
    public void Create_WhenTextIsTooShort_FailsWithMinimumMessage()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("Alice", "abcd");

        // Assert
        result.Errors["Text"].Should().ContainSingle().Which.Should().Contain("at least 5");
    }

    [Fact]
    public void Create_WhenTextIsTooLong_FailsWithMaximumMessage()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("Alice", new string('t', 501));

        // Assert
        result.Errors["Text"].Should().ContainSingle().Which.Should().Contain("at most 500");
    }

    [Fact]
    public void Create_WhenBothAuthorAndTextAreInvalid_ReportsBothErrors()
    {
        // Arrange
        var sut = new QuoteFactory(new FakeClock(Start));

        // Act
        var result = sut.Create("", "x");

        // Assert
        result.Errors.Keys.Should().BeEquivalentTo("Author", "Text");
    }
}
