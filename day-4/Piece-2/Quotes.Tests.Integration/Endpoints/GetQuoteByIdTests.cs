using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class GetQuoteByIdTests : ApiTestBase
{
    public GetQuoteByIdTests(SqlServerFixture sql) : base(sql)
    {
    }
    [Fact]
    public async Task GetQuoteById_WhenTheQuoteExists_Returns200AndTheQuote()
    {
        // Arrange
        var created = await Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write)
            .CreateQuoteAsync("Alice", "findable quote text");

        // Act
        var response = await Factory.CreateAnonymousClient().GetAsync($"/api/quotes/{created.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var quote = await response.Content.ReadFromJsonAsync<QuoteDto>();
        quote!.Author.Should().Be("Alice");
        quote.Text.Should().Be("findable quote text");
    }

    [Fact]
    public async Task GetQuoteById_WhenTheQuoteDoesNotExist_Returns404()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.GetAsync("/api/quotes/99999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetQuoteById_WhenTheIdIsNotANumber_Returns404BecauseNoRouteMatches()
    {
        // Arrange (the route is /{id:int})
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.GetAsync("/api/quotes/abc");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
