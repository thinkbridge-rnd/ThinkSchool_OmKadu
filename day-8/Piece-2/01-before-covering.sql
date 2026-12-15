-- Start clean: remove the covering index if a previous run created it.
DROP INDEX IF EXISTS IX_QuotesD8_AuthorId_Covering ON dbo.QuotesD8;

-- Check what exists. Expect IX_QuotesD8_Id (clustered) and IX_QuotesD8_AuthorId (key column only).
SELECT name, type_desc FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.QuotesD8') ORDER BY index_id;

SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- BEFORE: the index on AuthorId finds the rows, but it does not hold [Text] or CreatedAt,
-- so SQL Server does a Key Lookup into the clustered index for every matching row.
SELECT AuthorId, [Text], CreatedAt
FROM   dbo.QuotesD8
WHERE  AuthorId = 50;
