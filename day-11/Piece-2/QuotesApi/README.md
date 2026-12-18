# Drop P99 by 10x

## 1. Fixed the N+1 query problem

Previously, one query was executed to fetch 100 authors and a separate query was executed for each author's quotes.

Moved the database query outside the foreach loop and fetched all required quotes together using Contains().

```csharp
var authorIds = authors.Select(a => a.Id).ToList();

var quotes = await _context.Quotes
    .AsNoTracking()
    .Where(q => authorIds.Contains(q.AuthorId))
    .ToListAsync(cancellationToken);

var quotesByAuthor = quotes.ToLookup(q => q.AuthorId);
```

Used ToLookup() to group quotes by AuthorId and retrieve each author's quotes while preparing the response.

This reduces the expected number of SQL queries from 101 to 2 per request.

## 2. Added an index

Created a non-clustered index on AuthorId to improve quote retrieval.

```sql
CREATE NONCLUSTERED INDEX IX_Quotes_AuthorId
ON dbo.Quotes(AuthorId);
```
or **Covering Index**
```sql
CREATE NONCLUSTERED INDEX IX_Quotes_AuthorId
    ON dbo.Quotes(AuthorId)
    INCLUDE(CreatedAt, [Text], OwnerId) WITH (DROP_EXISTING = ON);
```

## 3. Execution plan

Before optimization, individual queries were executed for each author.

```sql
SELECT *
FROM Quotes
WHERE AuthorId = 50;
```

After optimization, quotes are fetched together using a batched query.

Representative SQL:

```sql
SELECT *
FROM Quotes
WHERE AuthorId IN (50, 51, 52, 53);
```

The expected improvement is fewer database round trips and less repeated scanning of the Quotes table.

![planafter](https://raw.githubusercontent.com/thinkbridge-rnd/ThinkSchool_OmKadu/main/day-11/Piece-2/QuotesApi/PlanAfter.png)
## 4. Load testing

Used the same k6 configuration:

- Virtual users: 5
- Duration: 30 seconds
- Authors: 214
- Quotes: 20027

```powershell
k6 run load-test.js
```

## 5. Results

| Metric | Before | After |
|---|---:|---:|
| P50 | 563.71 ms | 212.77 ms |
| P99 | 8400 ms | 740.22 ms |
| Throughput | 4.41 req/s | 19.44 req/s |
| Expected SQL queries | 101 | 2 |

- P99 improvement: 11.35x
- P99 reduction: 91.19%
- Throughput improvement: 4.41x

## Conclusion

Fixed the N+1 query problem by fetching quotes together instead of executing queries inside a loop. Used ToLookup() to group the results and added an index on AuthorId.

Achieved the target of reducing P99 latency by at least 10x.