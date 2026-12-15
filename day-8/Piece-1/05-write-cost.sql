-- The tax on writes: inserting the same 10,000 new rows into the heap and into the indexed table.
-- The indexed table must also update 3 indexes for every row, so it does more work.
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

INSERT INTO QuotesD8_Heap (Id, AuthorId, [Text], CreatedAt)
SELECT Id + 100000, AuthorId, [Text], CreatedAt FROM QuotesD8 WHERE Id <= 10000;

INSERT INTO QuotesD8 (Id, AuthorId, [Text], CreatedAt)
SELECT Id + 100000, AuthorId, [Text], CreatedAt FROM QuotesD8 WHERE Id <= 10000;

-- Optional: undo so the file can be re-run (rows 100001..110000 are the new ones).
DELETE FROM QuotesD8_Heap WHERE Id > 100000;
DELETE FROM QuotesD8      WHERE Id > 100000;
