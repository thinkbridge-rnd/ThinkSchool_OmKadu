# Profile a Slow Endpoint

## 1. Created a slow endpoint

Added an endpoint in **QuoteEndpointExtensions.cs** -> calls **Slow** in **QuoteRepository** that fetches 100 authors and then fetches quotes for each author separately inside a foreach loop.

```csharp
var authors = await _context.Authors
    .AsNoTracking()
    .OrderBy(a => a.Name)
    .Take(100)
    .ToListAsync(cancellationToken);

var result = new List<AuthorWithQuotes>();

foreach (var author in authors)
{
    var quotes = await _context.Quotes
        .AsNoTracking()
        .Where(q => q.AuthorId == author.Id)
        .ToListAsync(cancellationToken);

    result.Add(new AuthorWithQuotes(
        author.Name,
        quotes.Select(q => new QuoteResponse(
            q.Id, author.Name, q.Text,
            q.CreatedAt, q.OwnerId)).ToList()));
}
```

This creates an N+1 query problem as 101 SQL queries are executed for a completed request.

## 2. Added sample data

Inserted 200 authors and 100 quotes for each author to increase the dataset.

```sql
DECLARE @NewAuthors TABLE (Id INT);
DECLARE @OwnerId INT = 1;

;WITH Tally AS (
    SELECT TOP (200)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects
)
INSERT INTO Authors (Name)
OUTPUT inserted.Id INTO @NewAuthors(Id)
SELECT CONCAT('LoadTest Author ', n)
FROM Tally;

;WITH Tally AS (
    SELECT TOP (100)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects
)
INSERT INTO Quotes (AuthorId, CreatedAt, [Text], OwnerId)
SELECT a.Id,
       GETUTCDATE(),
       CONCAT('Sample quote ', t.n, ' by author ', a.Id),
       @OwnerId
FROM @NewAuthors a
CROSS JOIN Tally t;
```

Verified the total records.

```sql
SELECT COUNT(*) FROM Authors;
SELECT COUNT(*) FROM Quotes;
```

- Total authors: 214
- Total quotes: 20027

## 3. Checked indexes

```sql
EXEC sp_helpindex 'dbo.Quotes';
```

Existing indexes:

- PK_Quotes - Clustered index on Id.
- IX_Quotes_AuthorId - Non-clustered index on AuthorId.

SQL used to remove the AuthorId index for testing without an index:

```sql
DROP INDEX IF EXISTS IX_Quotes_AuthorId
ON dbo.Quotes;
```

## 4. Load testing using k6

Installed k6 and created a `load-test.js` file.

Configured 5 virtual users for 30 seconds and checked whether each request returned status code 200.

```powershell
k6 run load-test.js
```

## 5. Baseline results

| Metric | Result |
|---|---:|
| Virtual users | 5 |
| Test duration | 30 seconds |
| Total requests | 166 |
| Average response time | 953.62 ms |
| Minimum response time | 409.44 ms |
| P50 | 563.71 ms |
| P95 | 1.43 s |
| P99 | 8.40 s |
| Maximum response time | 9.03 s |
| Requests per second | 4.41 |
| Successful requests | 166 |
| Failed requests | 0 |
| Data received | 96 MB |

## 6. Offending SQL

The following SQL represents the query executed repeatedly for each author.

```sql
SELECT Id, AuthorId, CreatedAt, [Text], OwnerId
FROM dbo.Quotes
WHERE AuthorId = @authorId;
```

Instead of fetching all the required quotes together, a separate query is executed for every author.

## 7. Execution plan

SQL used to check logical reads, execution time and the execution plan:

```sql
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
SET STATISTICS XML ON;

SELECT Id, AuthorId, CreatedAt, [Text], OwnerId
FROM dbo.Quotes
WHERE AuthorId = 50;

SET STATISTICS XML OFF;
```
![plan](https://raw.githubusercontent.com/thinkbridge-rnd/ThinkSchool_OmKadu/main/day-11/Piece-1/QuotesApi/Plan.png)

Without the AuthorId index, SQL Server may perform a Clustered Index Scan instead of an Index Seek.

## 8. Two biggest problems

- N+1 query problem: 101 database queries are executed for a completed HTTP request, causing unnecessary database round trips.
- Missing index on AuthorId: Without a suitable index, SQL Server may repeatedly scan the Quotes table to find matching records.

## Conclusion

Learned how to profile a slow endpoint using k6, measure p50 and p99 response times and identify database performance problems. The baseline results will be used to compare performance after optimizing the endpoint.
