using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace QuotesApi.Tests;

[Collection(ApiCollection.Name)]
public sealed class TokenLifetimeAndCoverageTests
{
    private readonly ApiFactory _factory;
    private readonly ITestOutputHelper _output;

    public TokenLifetimeAndCoverageTests(ApiFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // ---------- Expired access token -> 401 ----------

    [Fact]
    public async Task Expired_access_token_is_401_even_with_every_permission()
    {
        // Signed correctly, carries every permission, but its lifetime is over.
        var expired = _factory.CreateExpiredToken(
            Guid.NewGuid(), "quotes.read", "quotes.write", "quotes.admin");

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired);
        var response = await client.PostAsJsonAsync("/api/quotes", new { author = "A", text = "should not be stored" });

        _output.WriteLine($"POST /api/quotes with expired token -> {(int)response.StatusCode} {response.StatusCode}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        // The reason is advertised to the client, so it knows to refresh.
        Assert.Contains("invalid_token", string.Join(' ', response.Headers.WwwAuthenticate.Select(h => h.ToString())));
    }

    [Fact]
    public async Task Garbage_token_is_401()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "abc.def.ghi");

        var response = await client.DeleteAsync("/api/quotes/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Safety net: no mutating quote endpoint may be left unprotected ----------

    [Fact]
    public void Every_mutating_quote_endpoint_requires_authorization()
    {
        _ = _factory.CreateClient(); // make sure the app (and its endpoint table) is built
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/quotes", StringComparison.Ordinal) == true)
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                .Any(m => m is "POST" or "PUT" or "PATCH" or "DELETE") == true)
            .ToList();

        // Guard against a vacuous pass if routing changes: we know POST and DELETE exist today.
        Assert.True(endpoints.Count >= 2, $"expected at least POST and DELETE, found {endpoints.Count}");

        foreach (var endpoint in endpoints)
        {
            var methods = string.Join(",", endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods);
            _output.WriteLine($"{methods} {endpoint.RoutePattern.RawText} -> protected: " +
                              endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any());

            Assert.True(
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(),
                $"{methods} {endpoint.RoutePattern.RawText} has no authorization metadata");
        }
    }
}
