using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class CreateQuoteTests : ApiTestBase
{
    public CreateQuoteTests(SqlServerFixture sql) : base(sql)
    {
    }
    [Fact]
    public async Task PostQuote_WithValidBodyAndWritePermission_Returns200AndStampsOwnerAndClockTime()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var client = Factory.CreateClientFor(userId, Permission.Read, Permission.Write);
        Factory.Clock.Advance(TimeSpan.FromHours(2));   // the fake clock decides CreatedAt

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new { author = "  Alice  ", text = "  hello world quote  " });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var quote = await response.Content.ReadFromJsonAsync<QuoteDto>();
        quote!.Author.Should().Be("Alice");                       // trimmed
        quote.Text.Should().Be("hello world quote");
        quote.OwnerId.Should().Be(userId.ToString());             // taken from the token's sub
        quote.CreatedAt.Should().Be(Factory.Clock.UtcNow.UtcDateTime);
    }

    [Fact]
    public async Task PostQuote_WhenCreated_CanBeReadBackFromTheApi()
    {
        // Arrange
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var created = await client.CreateQuoteAsync("Alice", "persisted quote text");

        // Act
        var fetched = await Factory.CreateAnonymousClient().GetFromJsonAsync<QuoteDto>($"/api/quotes/{created.Id}");

        // Assert
        fetched.Should().BeEquivalentTo(created);
    }

    [Fact]
    public async Task PostQuote_WithoutAToken_Returns401()
    {
        // Arrange
        var client = Factory.CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new { author = "Alice", text = "no token here" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostQuote_WithAValidTokenButNoWritePermission_Returns403ProblemDetails()
    {
        // Arrange
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new { author = "Alice", text = "read only caller" });

        // Assert
        var problem = await response.ShouldBeProblemAsync(403);
        problem.GetProperty("title").GetString().Should().Be("Forbidden");
    }

    [Fact]
    public async Task PostQuote_WithTooShortFields_Returns400ProblemDetailsNamingBothFields()
    {
        // Arrange
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new { author = "A", text = "x" });

        // Assert
        var errors = (await response.ShouldBeProblemAsync(400)).ValidationErrors();
        errors.Keys.Should().Contain(["Author", "Text"]);
    }

    [Fact]
    public async Task PostQuote_WithWhitespaceOnlyText_Returns400AndStoresNothing()
    {
        // Arrange
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new { author = "Alice", text = "          " });

        // Assert
        var errors = (await response.ShouldBeProblemAsync(400)).ValidationErrors();
        errors["Text"].Should().ContainSingle().Which.Should().Be("Quote text is required.");
        (await Factory.CreateAnonymousClient().GetFromJsonAsync<List<QuoteDto>>("/api/quotes")).Should().BeEmpty();
    }

    [Fact]
    public async Task PostQuote_WithMalformedJson_Returns400()
    {
        // Arrange
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var broken = new StringContent("{ \"author\": \"Alice\", ", Encoding.UTF8, "application/json");

        // Act
        var response = await client.PostAsync("/api/quotes", broken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
