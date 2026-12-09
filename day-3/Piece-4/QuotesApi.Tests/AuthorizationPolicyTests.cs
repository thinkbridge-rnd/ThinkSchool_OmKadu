using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit.Abstractions;

namespace QuotesApi.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuthorizationPolicyTests
{
    private readonly ApiFactory _factory;
    private readonly ITestOutputHelper _output;

    public AuthorizationPolicyTests(ApiFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // Prints e.g. "POST /api/quotes (read-only user) -> 403 Forbidden" into the test output.
    private void Log(string what, HttpResponseMessage response)
    {
        var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        _output.WriteLine($"{what} -> {(int)response.StatusCode} {response.StatusCode} {body}");
    }

    private HttpClient ClientFor(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return client;
    }

    private static readonly object NewQuote = new { author = "Alice", text = "Policies are working" };

    private async Task<int> CreateQuoteAs(string token)
    {
        var response = await ClientFor(token).PostAsJsonAsync("/api/quotes", NewQuote);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<CreatedQuote>();
        return created!.Id;
    }

    private sealed record CreatedQuote(int Id, string? OwnerId);

    // ---------- Policy 1: claim-based  (can-write-quotes) ----------

    [Fact]
    public async Task CanWriteQuotes_fails_with_403_when_authenticated_but_missing_quotes_write()
    {
        // Valid signature, valid lifetime, valid user... but only the READ permission.
        var readOnly = _factory.CreateToken(Guid.NewGuid(), "quotes.read");

        var response = await ClientFor(readOnly).PostAsJsonAsync("/api/quotes", NewQuote);
        Log("POST /api/quotes as read-only user (policy: can-write-quotes)", response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CanWriteQuotes_succeeds_with_quotes_write()
    {
        var writer = _factory.CreateToken(Guid.NewGuid(), "quotes.read", "quotes.write");

        var response = await ClientFor(writer).PostAsJsonAsync("/api/quotes", NewQuote);
        Log("POST /api/quotes as writer (policy: can-write-quotes)", response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Post_without_a_token_is_401_not_403()
    {
        // 401 = "who are you?" (authentication). 403 = "I know you, but no" (authorization).
        var response = await ClientFor(null).PostAsJsonAsync("/api/quotes", NewQuote);
        Log("POST /api/quotes with no token", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Policy 2: custom requirement  (can-delete-quote -> QuoteOwnerOrAdminRequirement) ----------

    [Fact]
    public async Task CanDeleteQuote_fails_with_403_when_caller_is_not_the_owner()
    {
        var owner = _factory.CreateToken(Guid.NewGuid(), "quotes.read", "quotes.write");
        var someoneElse = _factory.CreateToken(Guid.NewGuid(), "quotes.read", "quotes.write");
        var quoteId = await CreateQuoteAs(owner);

        // Bob has quotes.write (passes the claim part) but fails the ownership requirement.
        var response = await ClientFor(someoneElse).DeleteAsync($"/api/quotes/{quoteId}");
        Log($"DELETE /api/quotes/{quoteId} as non-owner (policy: can-delete-quote)", response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        // and the quote must still exist
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(null).GetAsync($"/api/quotes/{quoteId}")).StatusCode);
    }

    [Fact]
    public async Task CanDeleteQuote_fails_with_403_when_owner_has_lost_the_write_permission()
    {
        var ownerId = Guid.NewGuid();
        var quoteId = await CreateQuoteAs(_factory.CreateToken(ownerId, "quotes.read", "quotes.write"));

        // Same user (so the ownership rule would pass) but the claim-part of the policy fails.
        var readOnlyOwner = _factory.CreateToken(ownerId, "quotes.read");
        var response = await ClientFor(readOnlyOwner).DeleteAsync($"/api/quotes/{quoteId}");
        Log($"DELETE /api/quotes/{quoteId} as owner without quotes.write", response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CanDeleteQuote_succeeds_for_the_owner()
    {
        var ownerId = Guid.NewGuid();
        var token = _factory.CreateToken(ownerId, "quotes.read", "quotes.write");
        var quoteId = await CreateQuoteAs(token);

        var response = await ClientFor(token).DeleteAsync($"/api/quotes/{quoteId}");
        Log($"DELETE /api/quotes/{quoteId} as owner", response);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task CanDeleteQuote_succeeds_for_an_admin_who_is_not_the_owner()
    {
        var quoteId = await CreateQuoteAs(_factory.CreateToken(Guid.NewGuid(), "quotes.read", "quotes.write"));
        var admin = _factory.CreateToken(Guid.NewGuid(), "quotes.read", "quotes.write", "quotes.admin");

        var response = await ClientFor(admin).DeleteAsync($"/api/quotes/{quoteId}");
        Log($"DELETE /api/quotes/{quoteId} as admin (not owner)", response);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
