using Microsoft.Extensions.DependencyInjection;
using FluentAssertions;
using QuotesApi.Models;
using QuotesApi.Repositories;
using Quotes.Tests.Integration.Support;

namespace Quotes.Tests.Integration.Endpoints;

[Collection(SqlServerCollection.Name)]
public class ErrorHandlingTests : ApiTestBase
{
    public ErrorHandlingTests(SqlServerFixture sql) : base(sql)
    {
    }
    private sealed class ExplodingQuoteRepository : IQuoteRepository
    {
        private static InvalidOperationException Boom() =>
            new("connection string was Password=hunter2");

        public Task<List<Quote>> GetAllAsync(int page, int size, CancellationToken cancellationToken) => throw Boom();
        public Task<Quote?> GetByIdAsync(int id, CancellationToken cancellationToken) => throw Boom();
        public Task<Quote> AddAsync(Quote quote, CancellationToken cancellationToken) => throw Boom();
        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) => throw Boom();
    }

    [Fact]
    public async Task GetQuote_WhenTheRepositoryThrows_Returns500ProblemDetailsWithoutLeakingTheError()
    {
        // Arrange: same real app, but the repository blows up with a message full of secrets
        using var failing = Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IQuoteRepository)).ToList())
            {
                services.Remove(descriptor);
            }

            services.AddScoped<IQuoteRepository, ExplodingQuoteRepository>();
        }));
        var client = failing.CreateClient();

        // Act
        var response = await client.GetAsync("/api/quotes/1");

        // Assert
        var problem = await response.ShouldBeProblemAsync(500);
        problem.GetProperty("title").GetString().Should().Be("An unexpected error occurred.");
        var raw = problem.GetRawText();
        raw.Should().NotContain("hunter2");
        raw.Should().NotContain("InvalidOperationException");
        raw.Should().NotContain("   at ");   // no stack trace
    }
}
