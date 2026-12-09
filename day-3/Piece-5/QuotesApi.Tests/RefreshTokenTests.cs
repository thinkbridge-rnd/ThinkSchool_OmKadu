using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Xunit.Abstractions;

namespace QuotesApi.Tests;

/// <summary>Real register/login/refresh calls: this exercises the actual rotation and reuse-detection code.</summary>
[Collection(ApiCollection.Name)]
public sealed class RefreshTokenTests
{
    private const string Password = "Passw0rd!Passw0rd";

    private readonly ApiFactory _factory;
    private readonly ITestOutputHelper _output;

    public RefreshTokenTests(ApiFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    private sealed record Tokens(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken);

    private async Task<Tokens> RegisterAndLogin(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password }))
            .EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        login.EnsureSuccessStatusCode();
        return (await login.Content.ReadFromJsonAsync<Tokens>())!;
    }

    private async Task<HttpResponseMessage> Refresh(HttpClient client, string refreshToken, string label)
    {
        var response = await client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = refreshToken });
        _output.WriteLine($"refresh ({label}) -> {(int)response.StatusCode} {response.StatusCode}");
        return response;
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_issues_a_working_access_token()
    {
        var client = _factory.CreateClient();
        var first = await RegisterAndLogin(client);

        var response = await Refresh(client, first.RefreshToken, "first use");
        var second = (await response.Content.ReadFromJsonAsync<Tokens>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken); // rotated, not reused

        // The new access token really works against a protected endpoint.
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", second.AccessToken);
        var create = await client.PostAsJsonAsync("/api/quotes", new { author = "Rot", text = "rotated token works" });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_is_401_and_revokes_the_whole_chain()
    {
        var client = _factory.CreateClient();
        var first = await RegisterAndLogin(client);

        // Legitimate rotation: first -> second.
        var second = (await (await Refresh(client, first.RefreshToken, "legit rotation"))
            .Content.ReadFromJsonAsync<Tokens>())!;

        // Attacker (or buggy client) replays the OLD token: detected.
        var replay = await Refresh(client, first.RefreshToken, "replay of old token");
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // Consequence: even the newest, never-misused token is now dead - the whole family is revoked.
        var newest = await Refresh(client, second.RefreshToken, "newest token after reuse detected");
        Assert.Equal(HttpStatusCode.Unauthorized, newest.StatusCode);
    }

    [Fact]
    public async Task Logged_out_refresh_token_is_401()
    {
        var client = _factory.CreateClient();
        var tokens = await RegisterAndLogin(client);

        var logout = await client.PostAsJsonAsync("/api/auth/logout", new { refresh_token = tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var response = await Refresh(client, tokens.RefreshToken, "after logout");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_refresh_token_is_401()
    {
        var response = await Refresh(_factory.CreateClient(), "this-token-was-never-issued", "unknown token");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
