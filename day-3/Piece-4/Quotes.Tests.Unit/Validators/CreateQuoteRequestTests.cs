using FluentAssertions;
using Quotes.Tests.Unit.Support;
using QuotesApi.DTOs;

namespace Quotes.Tests.Unit.Validators;

public class CreateQuoteRequestTests
{
    [Theory]
    [InlineData(2)]    // exactly the minimum
    [InlineData(50)]
    [InlineData(100)]  // exactly the maximum
    public void Validate_WhenAuthorLengthIsWithinLimits_HasNoErrors(int authorLength)
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = new string('a', authorLength), Text = "A valid quote" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WhenAuthorIsBlank_ReportsAuthorRequired(string author)
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = author, Text = "A valid quote" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Be("Author is required.");
    }

    [Theory]
    [InlineData(1)]    // one below the minimum
    [InlineData(101)]  // one above the maximum
    public void Validate_WhenAuthorLengthIsOutsideLimits_ReportsAuthorError(int authorLength)
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = new string('a', authorLength), Text = "A valid quote" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().ContainSingle()
            .Which.MemberNames.Should().Contain("Author");
    }

    [Theory]
    [InlineData(5)]    // exactly the minimum
    [InlineData(250)]
    [InlineData(500)]  // exactly the maximum
    public void Validate_WhenTextLengthIsWithinLimits_HasNoErrors(int textLength)
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = "Alice", Text = new string('t', textLength) };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("      ")]
    public void Validate_WhenTextIsBlank_ReportsTextRequired(string text)
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = "Alice", Text = text };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Be("Quote text is required.");
    }

    [Theory]
    [InlineData(4)]    // one below the minimum
    [InlineData(501)]  // one above the maximum
    public void Validate_WhenTextLengthIsOutsideLimits_ReportsTextError(int textLength)
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = "Alice", Text = new string('t', textLength) };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().ContainSingle()
            .Which.MemberNames.Should().Contain("Text");
    }

    [Fact]
    public void Validate_WhenBothFieldsAreInvalid_ReportsBothMembers()
    {
        // Arrange
        var request = new CreateQuoteRequest { Author = "", Text = "" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.SelectMany(e => e.MemberNames).Should().BeEquivalentTo("Author", "Text");
    }
}
