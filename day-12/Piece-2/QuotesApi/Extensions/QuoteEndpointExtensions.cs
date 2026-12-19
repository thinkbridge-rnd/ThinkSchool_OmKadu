
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using QuotesApi.Auth;
using QuotesApi.DTOs;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

public static class QuoteEndpointExtensions
{
    public static WebApplication MapQuoteEndpoints(
        this WebApplication app)
    {


        var group = app.MapGroup("/api/quotes");


        //comparing EF v/s Dapper
        group.MapGet("/cqrs/benchmark", async (
        ISender sender,
        CancellationToken ct) =>
    {
        var sw = Stopwatch.StartNew();

        var efResult = await sender.Send(
            new GetQuotesQuery(), ct);

        sw.Stop();

        var efTime = sw.Elapsed.TotalMilliseconds;

        sw.Restart();

        var dapperResult = await sender.Send(
            new GetQuotesDapperQuery(), ct);

        sw.Stop();

        var dapperTime = sw.Elapsed.TotalMilliseconds;

        return Results.Ok(new
        {
            EFCore = new
            {
                Records = efResult.Count,
                TimeMs = efTime
            },
            Dapper = new
            {
                Records = dapperResult.Count,
                TimeMs = dapperTime
            }
        });
    });

        //Dapper Endpoint
        group.MapGet("/cqrs/quotes/dapper", async (
        ISender sender,
        CancellationToken ct) =>
    {
        var result = await sender.Send(
            new GetQuotesDapperQuery(), ct);

        return Results.Ok(result);
    });

        //CQRS Endpoint (Create Quote)
        group.MapPost("/cqrs/quotes", async (
            CreateQuoteCqrsRequest request, //new DTO added, old one has only author and text
            ISender sender,
            CancellationToken ct) =>
        {
            var id = await sender.Send(
                new CreateQuoteCommand(
                    request.AuthorId,
                    request.Text,
                    request.OwnerId), ct);

            return Results.Created($"/api/quotes/{id}", new { id });
        })
       .RequireAuthorization(Policies.CanWriteQuotes);

        //CQRS Endpoint(Get Query)
        group.MapGet("/cqrs/quotes", async (
        ISender sender,
        CancellationToken ct) =>
    {

        var result = await sender.Send(
            new GetQuotesQuery(), ct);

        return Results.Ok(result);

    });



        group.MapGet("/fast-quotes", async (
        IQuoteRepository repository, CancellationToken ct) =>
    {
        var result = await repository.Fast(ct);

        return Results.Ok(result);
    });

        group.MapGet("/slow-quotes", async (
    IQuoteRepository repository, CancellationToken ct) =>
{
    var result = await repository.Slow(ct);

    return Results.Ok(result);
});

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

            return Results.Ok(quotes.Select(QuoteResponse.From));
        });

        // GET: Each author with quote count and latest quote (one CTE query)
        group.MapGet("/authors", async (
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
            Results.Ok(await repository.GetAuthorSummariesAsync(cancellationToken)));

        // POST: Create a quote
        group.MapPost("/", async (
            CreateQuoteRequest request, //middleware to check rules for context
            ClaimsPrincipal user,
            IQuoteFactory quoteFactory,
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

            var creation = quoteFactory.Create(
                request.Author,
                request.Text,
                user.GetUserId());
            if (!creation.IsSuccess)
            {
                return Results.ValidationProblem(
                    creation.Errors.ToDictionary(e => e.Key, e => e.Value));
            }

            var createdQuote = await repository.AddAsync(
                creation.Quote!,
                cancellationToken);

            return Results.Ok(QuoteResponse.From(createdQuote));
        })
        .RequireAuthorization(Policies.CanWriteQuotes);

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
                : Results.Ok(QuoteResponse.From(quote));
        });

        // DELETE: Delete a quote
        group.MapDelete("/{id:int}", async (
            int id,
            ClaimsPrincipal user,
            IAuthorizationService authorizationService,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            // Resource-based authorization: load the quote first, then ask
            // "may THIS user delete THIS quote?" with the policy.
            var quote = await repository.GetByIdAsync(id, cancellationToken);
            if (quote is null)
            {
                return Results.NotFound();
            }

            var authorization = await authorizationService.AuthorizeAsync(
                user,
                quote,
                Policies.CanDeleteQuote);
            if (!authorization.Succeeded)
            {
                // The endpoint-level (resource-based) check produces its own 403 body.
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Only the quote's owner or an admin can delete it.");
            }

            var deleted = await repository.DeleteAsync(
                id,
                cancellationToken);

            return deleted
                ? Results.NoContent()
                : Results.NotFound();
        })
        .RequireAuthorization(); // must be signed in; the per-quote rule runs inside the handler


        return app;
    }
}
