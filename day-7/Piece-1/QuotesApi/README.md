# Day 7 Piece 1: Joins and CTEs

Copy of the Day-5 Piece-6 Quotes API, with authors moved into their own table.

- `Authors` table (unique, case-insensitive `Name`); `Quotes.AuthorId` is a foreign key to it.
- Migration `AddAuthorsTable` backfills Authors from the old `Quotes.Author` strings, so no data is lost.
- `GET /api/quotes`, `/api/quotes/{id}` use an INNER JOIN (`Include(q => q.Author)`); JSON shape is unchanged.
- `GET /api/quotes/authors`: each author with quote count and most recent quote, in one statement using two CTEs
  (`QuoteCounts`, `RankedQuotes` with `ROW_NUMBER()`) and LEFT JOINs. See `AuthorSummarySql` in `Repositories/QuoteRepository.cs`.

JOINS & CTE's Query
```sql
WITH QuoteCounts AS (
            SELECT AuthorId, COUNT(*) AS QuoteCount
            FROM Quotes
            GROUP BY AuthorId
        ),
        RankedQuotes AS (
            SELECT Id, AuthorId, [Text], CreatedAt,
                   ROW_NUMBER() OVER (PARTITION BY AuthorId ORDER BY CreatedAt DESC, Id DESC) AS rn
            FROM Quotes
        )
        SELECT a.Id AS AuthorId,
               a.Name AS Author,
               COALESCE(c.QuoteCount, 0) AS QuoteCount,
               r.Id AS LatestQuoteId,
               r.[Text] AS LatestQuoteText,
               r.CreatedAt AS LatestQuoteAt
        FROM Authors a
        LEFT JOIN QuoteCounts c ON c.AuthorId = a.Id
        LEFT JOIN RankedQuotes r ON r.AuthorId = a.Id AND r.rn = 1
        ORDER BY QuoteCount DESC, Author
```