
using System.ComponentModel.DataAnnotations;
using QuotesApi.DTOs;
using QuotesApi.Models;
using QuotesApi.Repositories;

namespace QuotesApi.Extensions;

public static class QuoteEndpointExtensions
{
    public static WebApplication MapQuoteEndpoints(
        this WebApplication app)
    {
        var group = app.MapGroup("/api/quotes");

        // GET: Retrieve quotes with pagination
        group.MapGet("/", async (
            int? page,
            int? size,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var currentPage = page ?? 1;
            var pageSize = size ?? 10;

            if (currentPage < 1 || pageSize < 1 || pageSize > 100)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["page/size"] = new[]
                        {
                            "Page must be at least 1 and size must be between 1 and 100."
                        }
                    });
            }

            var quotes = await repository.GetAllAsync(
                currentPage,
                pageSize,
                cancellationToken);

            return Results.Ok(quotes);
        });

        // POST: Create a quote
        group.MapPost("/", async (
            CreateQuoteRequest request, //DTO middleware to check rules for context
            IQuoteRepository repository,// interface for routes
            CancellationToken cancellationToken) =>
        {
            var errors = new Dictionary<string, string[]>();

            var validationResults = new List<ValidationResult>();

            var isValid = Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                validationResults,
                validateAllProperties: true);

            if (!isValid)
            {
                foreach (var result in validationResults)
                {
                    var key = result.MemberNames.FirstOrDefault() ?? "request";
                    errors[key] = result.ErrorMessage is null
                        ? new[] { "Invalid value." }
                        : new[] { result.ErrorMessage };
                }

                return Results.ValidationProblem(errors);
            }

            var quote = new Quote
            {
                Author = request.Author.Trim(),
                Text = request.Text.Trim()
            };

            var createdQuote = await repository.AddAsync(
                quote,
                cancellationToken);

            return Results.Created(
                $"/api/quotes/{createdQuote.Id}",
                createdQuote);
        });

        // GET: Retrieve a quote by ID
        group.MapGet("/{id:int}", async (
            int id,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var quote = await repository.GetByIdAsync(
                id,
                cancellationToken);

            return quote is null
                ? Results.NotFound()
                : Results.Ok(quote);
        });

        // DELETE: Delete a quote
        group.MapDelete("/{id:int}", async (
            int id,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var deleted = await repository.DeleteAsync(
                id,
                cancellationToken);

            return deleted
                ? Results.NoContent()
                : Results.NotFound();
        });

        return app;
    }
}
