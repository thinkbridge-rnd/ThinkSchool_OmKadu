-- AFTER: the same three queries on the indexed table. Compare logical reads and plan operators with step 02.
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- A: expect Clustered Index Seek
SELECT * FROM QuotesD8 WHERE Id = 50000;

-- B: expect Index Seek on IX_QuotesD8_AuthorId + Key Lookup (SELECT * needs the other columns)
SELECT * FROM QuotesD8 WHERE AuthorId = 50;

-- C: expect Index Seek on IX_QuotesD8_CreatedAt + Key Lookup
SELECT * FROM QuotesD8 WHERE CreatedAt >= DATEADD(DAY, -7, GETDATE());
