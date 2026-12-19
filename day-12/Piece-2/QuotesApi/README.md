# When to Reach for Dapper

## 1. Concepts learned

**ORM (Object Relational Mapper):** Maps database records to C# objects and simplifies database operations.

**Dapper:** A lightweight Micro ORM that executes raw SQL and maps the results to C# objects.

**Hot read path:** A frequently executed read operation where performance is important.

**ADO.NET:** The underlying .NET technology used to communicate with databases.

**Parameterized SQL:** Passing values as SQL parameters instead of directly adding them to the SQL string. It helps prevent SQL injection.

## 2. EF Core vs Dapper

| EF Core                              | Dapper                                 |
| ------------------------------------ | -------------------------------------- |
| Full ORM                             | Micro ORM                              |
| Uses LINQ                            | Uses raw SQL                           |
| Supports change tracking             | No change tracking                     |
| Supports migrations                  | No built-in migrations                 |
| Automatic relationship management    | Manual relationship handling           |
| Suitable for general CRUD operations | Suitable for optimized read operations |

## 3. Setup

Installed the Dapper package in the existing QuotesApi project.

```powershell
dotnet add package Dapper
```

Reused the existing CQRS architecture, MediatR registration, QuotesDbContext and QuoteReadModel.

Created two new files inside the Queries folder:

- GetQuotesDapperQuery.cs
- GetQuotesDapperQueryHandler.cs

## 4. EF Core implementation

Used the existing query handler from the previous CQRS task.

```csharp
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
```

EF Core translates the LINQ query into SQL and maps the results to QuoteReadModel.

Representative generated SQL:

```sql
SELECT TOP(100)
    q.Id,
    a.Name,
    q.Text,
    q.CreatedAt
FROM Quotes q
INNER JOIN Authors a
    ON q.AuthorId = a.Id
ORDER BY q.Id;
```

## 5. Created the Dapper query

```csharp
using MediatR;

public record GetQuotesDapperQuery()
    : IRequest<List<QuoteReadModel>>;
```

Used the same read model so that both implementations return the same response structure.

## 6. Created the Dapper query handler

```csharp
using Dapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

public class GetQuotesDapperQueryHandler
    : IRequestHandler<GetQuotesDapperQuery,
        List<QuoteReadModel>>
{
    private readonly QuotesDbContext _context;

    public GetQuotesDapperQueryHandler(
        QuotesDbContext context)
    {
        _context = context;
    }

    public async Task<List<QuoteReadModel>> Handle(
        GetQuotesDapperQuery request,
        CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (@Count)
                q.Id,
                a.Name AS AuthorName,
                q.Text,
                q.CreatedAt
            FROM Quotes q
            INNER JOIN Authors a
                ON q.AuthorId = a.Id
            ORDER BY q.Id;
            """;

        var connection =
            _context.Database.GetDbConnection();

        var command = new CommandDefinition(
            sql,
            new { Count = 100 },
            cancellationToken: ct);

        var quotes = await connection
            .QueryAsync<QuoteReadModel>(command);

        return quotes.ToList();
    }
}
```

Instead of creating a new SqlConnection, reused the existing database connection from QuotesDbContext using GetDbConnection().

The connection lifetime is managed by DbContext, so there is no need to dispose it separately.

## 7. Dapper methods and keywords

| Method                         | Purpose                                           |
| ------------------------------ | ------------------------------------------------- |
| GetDbConnection()              | Retrieves the underlying database connection      |
| QueryAsync\<T>()               | Executes SQL and maps multiple records to objects |
| QueryFirstOrDefaultAsync\<T>() | Retrieves the first record or default             |
| QuerySingleAsync\<T>()         | Retrieves exactly one record                      |
| ExecuteAsync()                 | Executes INSERT, UPDATE or DELETE                 |
| ExecuteScalarAsync\<T>()       | Retrieves a single value                          |
| CommandDefinition              | Defines SQL, parameters and cancellation token    |

## 8. Added the Dapper endpoint

Added the endpoint inside QuoteEndpointExtensions.cs.

```csharp
group.MapGet("/cqrs/quotes/dapper", async (
    ISender sender,
    CancellationToken ct) =>
{
    var result = await sender.Send(
        new GetQuotesDapperQuery(), ct);

    return Results.Ok(result);
});
```

No additional MediatR registration was required because the existing registration scans the application assembly.

## 9. Added a benchmark endpoint

Used Stopwatch to measure the execution time of both implementations.

```csharp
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
```

## 10. Tested using Postman

Tested the following endpoints:

| Method | Endpoint                       |
| ------ | ------------------------------ |
| GET    | /api/quotes/cqrs/quotes        |
| GET    | /api/quotes/cqrs/quotes/dapper |
| GET    | /api/quotes/cqrs/benchmark     |

Both implementations retrieved 100 records.

## 11. Performance results

| Run     |    EF Core |    Dapper |
| ------- | ---------: | --------: |
| Run 1   | 34.2412 ms | 6.8486 ms |
| Run 2   | 35.4243 ms | 5.8647 ms |
| Average | 34.8328 ms | 6.3567 ms |

- Records retrieved: 100
- Average speedup: 5.48x
- Execution time reduction: 81.75%
- Average time saved: 28.48 ms

Both implementations execute similar SQL. Dapper avoids LINQ query translation and has less application-side overhead.

## 12. Application flow

EF Core:

```text
GET Request
    -> MediatR
    -> GetQuotesQueryHandler
    -> LINQ Query
    -> SQL Translation
    -> SQL Server
    -> QuoteReadModel
    -> Response
```

Dapper:

```text
GET Request
    -> MediatR
    -> GetQuotesDapperQueryHandler
    -> GetDbConnection()
    -> Raw SQL
    -> SQL Server
    -> QuoteReadModel
    -> Response
```

## 13. Additional memory-related concepts

**Span\<T>:** Provides access to a region of memory without copying it.

**ReadOnlySpan\<T>:** Read-only version of Span\<T>.

**Memory\<T>:** Represents a region of memory that can be used across asynchronous operations.

**ArrayPool\<T>:** Allows arrays to be reused instead of allocating new arrays repeatedly.

**GC pressure:** Additional work performed by the garbage collector due to frequent memory allocations.

These concepts are useful for performance optimization but were not directly used in this implementation.

## 14. Important considerations

- Dapper does not automatically apply EF Core global query filters.
- Dapper does not track entity changes.
- Always use parameterized SQL.
- Do not manually dispose the connection owned by DbContext.
- If an EF Core transaction is active, pass the underlying transaction to Dapper.
- Dapper does not automatically fix inefficient SQL or missing indexes.

## 15. When to use Dapper vs EF Core

I would use EF Core by default because it provides LINQ, migrations, change tracking and relationship management, making development easier. I would consider Dapper for frequently executed read queries or complex reports where performance measurements show a meaningful improvement. In this experiment, Dapper performed approximately 5.48 times faster than EF Core. With CQRS-lite, I can use Dapper for performance-critical read operations while continuing to use EF Core for write operations and domain validation. I would only switch to Dapper when the performance improvement justifies maintaining raw SQL.

## Conclusion

Learned how to integrate Dapper into an existing EF Core application, reuse the database connection through QuotesDbContext and compare the performance of both implementations without changing the write path.
