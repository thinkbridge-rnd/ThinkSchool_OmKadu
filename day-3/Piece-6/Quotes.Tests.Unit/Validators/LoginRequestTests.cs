using FluentAssertions;
using Quotes.Tests.Unit.Support;
using QuotesApi.DTOs;

namespace Quotes.Tests.Unit.Validators;

public class LoginRequestTests
{
    [Fact]
    public void Validate_WhenEmailAndPasswordArePresent_HasNoErrors()
    {
        // Arrange
        var request = new LoginRequest { Email = "alice@example.com", Password = "anything" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Validate_WhenEmailIsMissingOrMalformed_ReportsEmailError(string email)
    {
        // Arrange
        var request = new LoginRequest { Email = email, Password = "anything" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.SelectMany(e => e.MemberNames).Should().Contain("Email");
    }

    [Fact]
    public void Validate_WhenPasswordIsEmpty_ReportsPasswordError()
    {
        // Arrange
        var request = new LoginRequest { Email = "alice@example.com", Password = "" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.SelectMany(e => e.MemberNames).Should().Contain("Password");
    }

    [Fact]
    public void Validate_WhenPasswordIsVeryShort_StillPasses()
    {
        // Arrange: login must not enforce password policy (only registration does), otherwise
        // accounts created under an older policy could never sign in.
        var request = new LoginRequest { Email = "alice@example.com", Password = "x" };

        // Act
        var errors = Validation.Run(request);

        // Assert
        errors.Should().BeEmpty();
    }
}
