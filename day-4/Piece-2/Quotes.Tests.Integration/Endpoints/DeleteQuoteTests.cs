using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class DeleteQuoteTests : ApiTestBase
{
    public DeleteQuoteTests(SqlServerFixture sql) : base(sql)
    {
    }
    [Fact]
    public async Task DeleteQuote_ByItsOwner_Returns204AndTheQuoteIsGone()
    {
        // Arrange
        var owner = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var quote = await owner.CreateQuoteAsync();

        // Act
        var response = await owner.DeleteAsync($"/api/quotes/{quote.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Factory.CreateAnonymousClient().GetAsync($"/api/quotes/{quote.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteQuote_ByAnotherUser_Returns403ProblemDetailsAndKeepsTheQuote()
    {
        // Arrange
        var owner = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var intruder = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var quote = await owner.CreateQuoteAsync();

        // Act
        var response = await intruder.DeleteAsync($"/api/quotes/{quote.Id}");

        // Assert
        var problem = await response.ShouldBeProblemAsync(403);
        problem.GetProperty("detail").GetString().Should().Contain("owner or an admin");
        (await Factory.CreateAnonymousClient().GetAsync($"/api/quotes/{quote.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteQuote_ByAnAdminWhoIsNotTheOwner_Returns204()
    {
        // Arrange
        var owner = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var admin = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write, Permission.Admin);
        var quote = await owner.CreateQuoteAsync();

        // Act
        var response = await admin.DeleteAsync($"/api/quotes/{quote.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteQuote_ByTheOwnerWhoLostWritePermission_Returns403()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var quote = await Factory.CreateClientFor(ownerId, Permission.Read, Permission.Write).CreateQuoteAsync();
        var readOnlyOwner = Factory.CreateClientFor(ownerId, Permission.Read);

        // Act
        var response = await readOnlyOwner.DeleteAsync($"/api/quotes/{quote.Id}");

        // Assert
        await response.ShouldBeProblemAsync(403);
    }

    [Fact]
    public async Task DeleteQuote_WhenTheQuoteDoesNotExist_Returns404()
    {
        // Arrange
        var client = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);

        // Act
        var response = await client.DeleteAsync("/api/quotes/99999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteQuote_WithoutAToken_Returns401()
    {
        // Arrange
        var owner = Factory.CreateClientFor(Guid.NewGuid(), Permission.Read, Permission.Write);
        var quote = await owner.CreateQuoteAsync();

        // Act
        var response = await Factory.CreateAnonymousClient().DeleteAsync($"/api/quotes/{quote.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
