-- AFTER: the same three queries on the indexed table. Compare logical reads and plan operators with step 02.
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- A: expect Clustered Index Seek
SELECT * FROM QuotesD8 WHERE Id = 50000;

-- B: expect Index Seek on IX_QuotesD8_AuthorId + Key Lookup (SELECT * needs the other columns)
SELECT * FROM QuotesD8 WHERE AuthorId = 50;

-- C: expect Index Seek on IX_QuotesD8_CreatedAt + Key Lookup
SELECT * FROM QuotesD8 WHERE CreatedAt >= DATEADD(DAY, -7, GETDATE());

-- Bonus: ask only for columns the index already holds (AuthorId, plus the clustered key Id).
-- No Key Lookup is needed, so it reads fewer pages than query B.
SELECT Id, AuthorId FROM QuotesD8 WHERE AuthorId = 50;

-- Bonus 2: same date filter but only the columns the date index holds (CreatedAt + clustered key Id).
-- Index Seek with no Key Lookup, far fewer reads than query C. This is a covering query.
SELECT Id, CreatedAt FROM QuotesD8 WHERE CreatedAt >= DATEADD(DAY, -7, GETDATE());
