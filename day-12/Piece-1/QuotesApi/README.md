# Read Models and CQRS-lite

## 1. Concepts learned

**CQRS (Command Query Responsibility Segregation):** A design pattern that separates read and write operations.

**Command:** Represents an operation that modifies data, such as creating or deleting a quote.

**Query:** Represents an operation that retrieves data without modifying it.

**Command Handler:** Handles validation, business logic and database modifications.

**Query Handler:** Retrieves data and returns it in the required format.

**MediatR:** A .NET library that sends commands and queries to their respective handlers.

**CQRS-lite:** Separating read and write paths while using the same database, without event sourcing or separate databases.

**Normalized model:** Stores related data in separate tables to avoid duplication. For example, storing AuthorId in Quotes instead of storing the author name repeatedly.

**Denormalized read model:** Combines required data from multiple tables into a model suitable for the frontend.

## 2. Setup MediatR

Installed the MediatR package.

```powershell
dotnet add package MediatR
```

Registered MediatR in Program.cs.

```csharp
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(
        typeof(Program).Assembly));
```

This registers the command and query handlers using dependency injection.

## 3. Folder structure

Created separate folders and classes for commands and queries.

```text
CQRS/
└────── Commands/
│       ├── CreateQuoteCommand.cs
│       └── CreateQuoteCommandHandler.cs
└────── Queries/
        ├── GetQuotesQuery.cs
        ├── GetQuotesQueryHandler.cs
        └── QuoteReadModel.cs
```

## 4. Created the command

Created a command containing the data required to insert a quote.

```csharp
public record CreateQuoteCommand(
    int AuthorId,
    string Text,
    string OwnerId
) : IRequest<int>;
```

IRequest<int> specifies that the handler returns an integer, which is the newly created quote ID.

## 5. Created the command handler

```csharp
public class CreateQuoteCommandHandler
    : IRequestHandler<CreateQuoteCommand, int>
{
    private readonly QuotesDbContext _context;

    public CreateQuoteCommandHandler(
        QuotesDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(
        CreateQuoteCommand request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Text) ||
            request.Text.Length > 1000)
        {
            throw new ArgumentException("Invalid quote text");
        }

        var authorExists = await _context.Authors
            .AnyAsync(a => a.Id == request.AuthorId, ct);

        if (!authorExists)
            throw new ArgumentException("Author not found");

        var quote = new Quote
        {
            AuthorId = request.AuthorId,
            Text = request.Text,
            CreatedAt = DateTime.UtcNow,
            OwnerId = request.OwnerId
        };

        _context.Quotes.Add(quote);

        await _context.SaveChangesAsync(ct);

        return quote.Id;
    }
}
```

The handler validates the quote text, checks whether the author exists, inserts the quote and returns its ID.

## 6. Created the read model

```csharp
public record QuoteReadModel(
    int Id,
    string AuthorName,
    string Text,
    DateTime CreatedAt
);
```

The read model contains the author name instead of AuthorId. It only contains the fields required for displaying quotes.

## 7. Created the query

```csharp
public record GetQuotesQuery()
    : IRequest<List<QuoteReadModel>>;
```

The query returns a list of QuoteReadModel objects.

## 8. Created the query handler

```csharp
public class GetQuotesQueryHandler
    : IRequestHandler<GetQuotesQuery, List<QuoteReadModel>>
{
    private readonly QuotesDbContext _context;

    public GetQuotesQueryHandler(
        QuotesDbContext context)
    {
        _context = context;
    }

    public async Task<List<QuoteReadModel>> Handle(
        GetQuotesQuery request,
        CancellationToken ct)
    {
        return await _context.Quotes
            .AsNoTracking()
            .Join(
                _context.Authors,
                q => q.AuthorId,
                a => a.Id,
                (q, a) => new { Quote = q, Author = a })
            .OrderBy(x => x.Quote.Id)
            .Take(100)
            .Select(x => new QuoteReadModel(
                x.Quote.Id,
                x.Author.Name,
                x.Quote.Text,
                x.Quote.CreatedAt))
            .ToListAsync(ct);
    }
}
```

Used LINQ Join to combine the Quotes and Authors tables.

Used Select to project only the required columns into the read model. This also avoids the N+1 query problem.

Applied OrderBy and Take before constructing the read model so that EF Core can translate the operations into SQL.

## 9. Created a separate request DTO

Created a separate DTO to avoid modifying the existing CreateQuoteRequest.

```csharp
public record CreateQuoteCqrsRequest(
    int AuthorId,
    string Text,
    string OwnerId
);
```

Used string for OwnerId to match the existing Quote entity.

## 10. Added endpoints

Added the endpoints inside the existing quote endpoint extensions.

POST endpoint:

```csharp
group.MapPost("/cqrs/quotes", async (
    CreateQuoteCqrsRequest request,
    ISender sender,
    CancellationToken ct) =>
{
    var id = await sender.Send(
        new CreateQuoteCommand(
            request.AuthorId,
            request.Text,
            request.OwnerId), ct);

    return Results.Created($"/api/quotes/{id}", new { id });
});
```

GET endpoint:

```csharp
group.MapGet("/cqrs/quotes", async (
    ISender sender,
    CancellationToken ct) =>
{
    var result = await sender.Send(
        new GetQuotesQuery(), ct);

    return Results.Ok(result);
});
```

ISender sends the request to its corresponding handler. The endpoints do not directly contain database or business logic.

## 11. Application flow

Write operation:

```text
POST Request
    -> CreateQuoteCqrsRequest
    -> CreateQuoteCommand
    -> MediatR
    -> CreateQuoteCommandHandler
    -> Validation
    -> EF Core
    -> SQL Server
    -> 201 Created
```

Read operation:

```text
GET Request
    -> GetQuotesQuery
    -> MediatR
    -> GetQuotesQueryHandler
    -> LINQ Join and Projection
    -> SQL Server
    -> QuoteReadModel
    -> 200 OK
```

## 12. Tested using Postman

| Method | Endpoint | Result |
|---|---|---|
| POST | /api/quotes/cqrs/quotes | 201 Created |
| GET | /api/quotes/cqrs/quotes | 200 OK |

POST request body:

```json
{
    "authorId": 1,
    "text": "Keep learning",
    "ownerId": "1"
}
```

Verified the generated SQL using EF Core logs.

The POST operation executed two SQL queries:

- SELECT with EXISTS to check whether the author exists.
- INSERT with OUTPUT INSERTED.Id to insert the quote and return its ID.

## 13. Additional terms

- IRequest - Defines a command or query and its return type.
- IRequestHandler - Defines the handler responsible for processing a request.
- ISender - Sends requests to their registered handlers.
- Mediator Pattern - Allows components to communicate through a mediator instead of directly depending on each other.
- Event Sourcing - Stores changes as a sequence of events. Not used in this task.
- Separation of Concerns - Separates different responsibilities into different components.
- Projection - Retrieves only the required fields from the database.

## Conclusion

Learned how to implement CQRS-lite using MediatR, separate command and query handlers, and use different models for read and write operations while keeping the same database.

Separating commands and queries made write-side validation independent of read-side optimization, making both operations easier to maintain and test.
