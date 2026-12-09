using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;

namespace Quotes.Tests.Integration.Support;

public sealed record QuoteDto(int Id, string Author, string Text, DateTime CreatedAt, string? OwnerId);

public sealed record TokenDto(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);

public static class Permission
{
    public const string Read = "quotes.read";
    public const string Write = "quotes.write";
    public const string Admin = "quotes.admin";
}

public static class ApiHelpers
{
    public const string Password = "Passw0rd!Passw0rd";

    /// <summary>POSTs a valid quote and returns it (fails the test if the API refuses).</summary>
    public static async Task<QuoteDto> CreateQuoteAsync(
        this HttpClient client, string author = "Alice", string text = "A perfectly valid quote")
    {
        var response = await client.PostAsJsonAsync("/api/quotes", new { author, text });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
    }

    /// <summary>Registers a fresh user through the real endpoint and logs in; returns the id and tokens.</summary>
    public static async Task<(string Email, TokenDto Tokens)> RegisterAndLoginAsync(this HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password }))
            .EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        login.EnsureSuccessStatusCode();
        return (email, (await login.Content.ReadFromJsonAsync<TokenDto>())!);
    }

    /// <summary>Asserts the response is an RFC 7807 problem document with the given status.</summary>
    public static async Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response, int status)
    {
        ((int)response.StatusCode).Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetInt32().Should().Be(status);
        return body;
    }

    /// <summary>The "errors" dictionary of a validation problem, as field -> messages.</summary>
    public static Dictionary<string, string[]> ValidationErrors(this JsonElement problem) =>
        problem.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
}
