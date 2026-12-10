using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class TokenValidationTests : ApiTestBase
{
    public TokenValidationTests(SqlServerFixture sql) : base(sql)
    {
    }
    private static readonly object ValidBody = new { author = "Alice", text = "a valid quote text" };

    private static HttpClient WithBearer(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task PostQuote_WithAnExpiredToken_Returns401AndTellsTheClientTheTokenIsInvalid()
    {
        // Arrange: correct signature, every permission, but its lifetime ended 5 minutes ago
        var expired = Factory.CreateExpiredToken(Guid.NewGuid(), Permission.Read, Permission.Write, Permission.Admin);
        var client = WithBearer(Factory.CreateClient(), expired);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", ValidBody);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Contain("invalid_token");
    }

    [Fact]
    public async Task PostQuote_WithAGarbageToken_Returns401()
    {
        // Arrange
        var client = WithBearer(Factory.CreateClient(), "abc.def.ghi");

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", ValidBody);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostQuote_WithATokenSignedByTheWrongKey_Returns401()
    {
        // Arrange: well-formed, unexpired, right issuer/audience, but signed by someone else's key
        var forged = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "QuotesApi", "QuotesApiClient",
            [new Claim("sub", Guid.NewGuid().ToString()), new Claim("scope", Permission.Write)],
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10),
            new SigningCredentials(new SymmetricSecurityKey(new byte[32].Select(_ => (byte)9).ToArray()),
                SecurityAlgorithms.HmacSha256)));
        var client = WithBearer(Factory.CreateClient(), forged);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", ValidBody);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public void EveryMutatingQuoteEndpoint_RequiresAuthorization()
    {
        // Arrange
        _ = Factory.CreateClient(); // make sure the app (and its endpoint table) is built

        // Act
        var mutating = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/quotes", StringComparison.Ordinal) == true)
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                .Any(m => m is "POST" or "PUT" or "PATCH" or "DELETE") == true)
            .ToList();

        // Assert: a non-empty list (so this can't pass vacuously), every item protected
        mutating.Should().HaveCountGreaterThanOrEqualTo(2);
        mutating.Should().OnlyContain(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any());
    }
}
