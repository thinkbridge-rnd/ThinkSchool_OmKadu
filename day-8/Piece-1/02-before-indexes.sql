-- BEFORE: the three trial queries on the heap (no indexes). Note logical reads and the plan operator.
-- In VS Code turn on "Include Actual Execution Plan" in the query toolbar before running.
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- A: one row by key
SELECT * FROM QuotesD8_Heap WHERE Id = 50000;

-- B: all quotes of one author (about 100 rows)
SELECT * FROM QuotesD8_Heap WHERE AuthorId = 50;

-- C: last 7 days (about 2% of the table)
SELECT * FROM QuotesD8_Heap WHERE CreatedAt >= DATEADD(DAY, -7, GETDATE());
