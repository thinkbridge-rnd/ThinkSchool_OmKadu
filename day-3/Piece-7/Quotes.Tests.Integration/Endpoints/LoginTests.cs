using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class LoginTests : ApiTestBase
{
    public LoginTests(SqlServerFixture sql) : base(sql)
    {
    }
    [Fact]
    public async Task Login_WithValidCredentials_Returns200WithBothTokens()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var (_, tokens) = await client.RegisterAndLoginAsync();

        // Assert
        tokens.AccessToken.Should().NotBeNullOrWhiteSpace();
        tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();
        tokens.ExpiresIn.Should().Be(900);
    }

    [Fact]
    public async Task Login_ThenUsingTheAccessToken_CanCreateAQuoteOwnedByThatUser()
    {
        // Arrange: the whole real flow, no minted tokens
        var client = Factory.CreateAnonymousClient();
        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { email = "flow@example.com", password = ApiHelpers.Password });
        var userId = (await register.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "flow@example.com", password = ApiHelpers.Password });
        var tokens = (await login.Content.ReadFromJsonAsync<TokenDto>())!;
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        // Act
        var quote = await client.CreateQuoteAsync();

        // Assert
        quote.OwnerId.Should().Be(userId);
    }

    [Fact]
    public async Task Login_WithTheWrongPassword_Returns401()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();
        (await client.PostAsJsonAsync("/api/auth/register",
            new { email = "alice@example.com", password = ApiHelpers.Password })).EnsureSuccessStatusCode();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "alice@example.com", password = "wrong-password" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithAnUnknownEmail_Returns401()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "nobody@example.com", password = ApiHelpers.Password });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithAnInvalidBody_Returns400ProblemDetails()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "not-an-email", password = "" });

        // Assert
        var errors = (await response.ShouldBeProblemAsync(400)).ValidationErrors();
        errors.Keys.Should().Contain(["Email", "Password"]);
    }
}
