using Microsoft.AspNetCore.Mvc;
using QuotesApi.Models;
using QuotesApi.Repositories;

namespace QuotesApi.Endpoints;

public static class CollectionEndpoints
{
    public static void MapCollectionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/collections");

        // Create a collection
        group.MapPost("/", async (
            CreateCollectionRequest request,
            ICollectionRepository repository) =>
        {
            try
            {
                var collection = new Collection(
                    request.Name,
                    request.OwnerId
                );

                await repository.AddAsync(collection); //returns success

                return Results.Created( //return 201
                    $"/api/collections/{collection.Id}",
                    new
                    {
                        collection.Id,
                        collection.Name,
                        collection.OwnerId
                    }
                );
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new
                {
                    message = ex.Message
                });
            }
        });
        // Add a quote to a collection
        group.MapPost("/{collectionId:int}/items", async (
            int collectionId,
            AddCollectionItemRequest request,
            ICollectionRepository repository,
            IQuoteRepository quoteRepository) =>
        {
            var collection = await repository.GetByIdAsync(collectionId);

            if (collection is null)
            {
                return Results.NotFound(new
                {
                    message = "Collection not found."
                });
            }

            var quote = await quoteRepository.GetByIdAsync(request.QuoteId, CancellationToken.None);

            if (quote is null)
            {
                return Results.NotFound(new
                {
                    message = "Quote not found."
                });
            }

            try
            {
                collection.AddItem(request.QuoteId);

                await repository.UpdateAsync(collection);

                return Results.Ok(new
                {
                    message = "Quote added to collection successfully.",
                    collection.Id,
                    request.QuoteId
                });
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Collection invariant violated",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest
                );
            }
        });
        // Remove a quote from a collection
        group.MapDelete("/{collectionId:int}/items/{quoteId:int}", async (
            int collectionId,
            int quoteId,
            ICollectionRepository repository) =>
        {
            var collection = await repository.GetByIdAsync(collectionId);

            if (collection is null)
            {
                return Results.NotFound(new
                {
                    message = "Collection not found."
                });
            }

            try
            {
                collection.RemoveItem(quoteId);

                await repository.UpdateAsync(collection);

                return Results.NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return Results.NotFound(new
                {
                    message = ex.Message
                });
            }
        });
        // Get collection by ID
        group.MapGet("/{collectionId:int}", async (
            int collectionId,
            ICollectionRepository repository) =>
        {
            var collection = await repository.GetByIdAsync(collectionId);

            if (collection is null)
            {
                return Results.NotFound(new
                {
                    message = "Collection not found."
                });
            }

            return Results.Ok(new
            {
                collection.Id,
                collection.Name,
                collection.OwnerId,
                Items = collection.Items.Select(item => new
                {
                    item.QuoteId,
                    item.AddedAt
                })
            });
        });

        //delete a collection    
        group.MapDelete("/{collectionId:int}", async (
    int collectionId,
    ICollectionRepository repository) =>
{
    var collection = await repository.GetByIdAsync(collectionId);

    if (collection is null)
    {
        return Results.NotFound(new
        {
            message = "Collection not found."
        });
    }

    await repository.DeleteAsync(collection);

    return Results.NoContent();
});
    }
}