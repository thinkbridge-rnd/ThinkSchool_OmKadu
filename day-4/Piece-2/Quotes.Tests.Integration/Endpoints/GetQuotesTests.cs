using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class GetQuotesTests : ApiTestBase
{
    public GetQuotesTests(SqlServerFixture sql) : base(sql)
    {
    }
    [Fact]
    public async Task GetQuotes_WhenDatabaseIsEmpty_Returns200AndEmptyList()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.GetAsync("/api/quotes");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<QuoteDto>>()).Should().BeEmpty();
    }

    [Fact]
    public async Task GetQuotes_WhenNoTokenIsSent_IsPublicAndSucceeds()
    {
        // Arrange
        var writer = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        await writer.CreateQuoteAsync("Alice", "a public quote");
        var anonymous = Factory.CreateAnonymousClient();

        // Act
        var response = await anonymous.GetAsync("/api/quotes");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<QuoteDto>>()).Should().ContainSingle();
    }

    [Fact]
    public async Task GetQuotes_WithPageAndSize_ReturnsOnlyThatSliceInIdOrder()
    {
        // Arrange: five quotes, ids 1..5
        var writer = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        for (var i = 1; i <= 5; i++)
        {
            await writer.CreateQuoteAsync($"Author {i}", $"quote number {i}");
        }

        // Act
        var response = await Factory.CreateAnonymousClient().GetAsync("/api/quotes?page=2&size=2");

        // Assert
        var quotes = await response.Content.ReadFromJsonAsync<List<QuoteDto>>();
        quotes!.Select(q => q.Text).Should().Equal("quote number 3", "quote number 4");
    }

    [Fact]
    public async Task GetQuotes_WithoutPaging_DefaultsToTheFirstTenQuotes()
    {
        // Arrange
        var writer = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        for (var i = 1; i <= 12; i++)
        {
            await writer.CreateQuoteAsync("Alice", $"quote number {i}");
        }

        // Act
        var response = await Factory.CreateAnonymousClient().GetAsync("/api/quotes");

        // Assert
        (await response.Content.ReadFromJsonAsync<List<QuoteDto>>()).Should().HaveCount(10);
    }

    [Theory]
    [InlineData(0, 10)]    // page below 1
    [InlineData(-1, 10)]
    [InlineData(1, 0)]     // size below 1
    [InlineData(1, 101)]   // size above 100
    public async Task GetQuotes_WithInvalidPaging_Returns400ProblemDetails(int page, int size)
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.GetAsync($"/api/quotes?page={page}&size={size}");

        // Assert
        var problem = await response.ShouldBeProblemAsync(400);
        problem.ValidationErrors().Should().ContainKey("page/size");
    }
}
