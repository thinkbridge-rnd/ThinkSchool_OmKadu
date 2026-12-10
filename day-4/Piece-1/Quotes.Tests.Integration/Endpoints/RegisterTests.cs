using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class RegisterTests : ApiTestBase
{
    public RegisterTests(SqlServerFixture sql) : base(sql)
    {
    }
    [Fact]
    public async Task Register_WithValidBody_Returns201WithIdAndNormalizedEmail()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { email = "  Alice@Example.COM ", password = ApiHelpers.Password });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("email").GetString().Should().Be("alice@example.com");
        Guid.TryParse(body.GetProperty("id").GetString(), out _).Should().BeTrue();
        response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task Register_WhenTheEmailAlreadyExistsInADifferentCase_Returns409()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        (await client.PostAsJsonAsync("/api/auth/register",
            new { email = "alice@example.com", password = ApiHelpers.Password })).EnsureSuccessStatusCode();

        // Act
        var duplicate = await client.PostAsJsonAsync("/api/auth/register",
            new { email = "ALICE@example.com", password = ApiHelpers.Password });

        // Assert
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_WithInvalidEmailAndShortPassword_Returns400ProblemDetailsForBothFields()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { email = "not-an-email", password = "abc" });

        // Assert
        var errors = (await response.ShouldBeProblemAsync(400)).ValidationErrors();
        errors.Keys.Should().Contain(["Email", "Password"]);
    }

    [Fact]
    public async Task Register_WhenPasswordIsOver72BytesButUnder72Characters_Returns400ProblemDetails()
    {
        // Arrange: 40 x "é" = 40 characters but 80 UTF-8 bytes; BCrypt would silently ignore the tail
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { email = "alice@example.com", password = new string('é', 40) });

        // Assert
        var errors = (await response.ShouldBeProblemAsync(400)).ValidationErrors();
        errors.Should().ContainKey("password");
    }
}
