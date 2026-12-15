SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- AFTER: exactly the same query. Expect a single Index Seek and no Key Lookup.
SELECT AuthorId, [Text], CreatedAt
FROM   dbo.QuotesD8
WHERE  AuthorId = 50;

-- SELECT * is now covered too: the table only has Id (clustered key), AuthorId, Text and CreatedAt.
SELECT *
FROM   dbo.QuotesD8
WHERE  AuthorId = 50;
