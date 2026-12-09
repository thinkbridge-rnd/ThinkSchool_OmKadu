using FluentAssertions;
using Quotes.Tests.Unit.Support;
using QuotesApi.DTOs;

namespace Quotes.Tests.Unit.Validators;

public class RegisterRequestTests
{
    [Fact]
    public void Validate_WhenEmailAndPasswordAreValid_HasNoErrors()
    {
        // Arrange
        var request = new RegisterRequest { Email = "alice@example.com", Password = "Passw0rd!" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    [InlineData("@missing-local.com")]
    public void Validate_WhenEmailIsMissingOrMalformed_ReportsEmailError(string email)
    {
        // Arrange
        var request = new RegisterRequest { Email = email, Password = "Passw0rd!" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.SelectMany(e => e.MemberNames).Should().Contain("Email");
    }

    [Theory]
    [InlineData(254, true)]   // exactly the maximum
    [InlineData(255, false)]  // one over
    public void Validate_WhenEmailLengthIsAtTheLimit_AppliesMaxLength(int totalLength, bool expectedValid)
    {
        // Arrange: "aaaa...@b.co" padded to the requested total length
        var email = new string('a', totalLength - "@b.co".Length) + "@b.co";
        var request = new RegisterRequest { Email = email, Password = "Passw0rd!" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        (errors.Count == 0).Should().Be(expectedValid);
    }

    [Theory]
    [InlineData(5, true)]    // exactly the minimum
    [InlineData(72, true)]   // exactly the maximum
    [InlineData(4, false)]   // one below
    [InlineData(73, false)]  // one above
    public void Validate_WhenPasswordLengthIsAtTheLimits_AppliesMinAndMax(int passwordLength, bool expectedValid)
    {
        // Arrange
        var request = new RegisterRequest { Email = "alice@example.com", Password = new string('p', passwordLength) };

        // Act
        var errors = Validation.Run(request);

        // Assert
        (errors.Count == 0).Should().Be(expectedValid);
        if (!expectedValid)
        {
            errors.SelectMany(e => e.MemberNames).Should().Contain("Password");
        }
    }

    [Fact]
    public void Validate_WhenPasswordIsMissing_ReportsPasswordError()
    {
        // Arrange
        var request = new RegisterRequest { Email = "alice@example.com", Password = null! };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.SelectMany(e => e.MemberNames).Should().Contain("Password");
    }
}
