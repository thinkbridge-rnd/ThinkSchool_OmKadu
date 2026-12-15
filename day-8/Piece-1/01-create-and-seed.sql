-- Day 8 Piece 1: clustered vs non-clustered indexes.:
--   QuotesD8       -> will get the indexes in step 03
--   QuotesD8_Heap  -> stays index-free, used as the "before" baseline

DROP TABLE IF EXISTS QuotesD8;
DROP TABLE IF EXISTS QuotesD8_Heap;

-- DDL
CREATE TABLE QuotesD8 (
    Id        INT            NOT NULL,
    AuthorId  INT            NOT NULL,
    [Text]    NVARCHAR(200)  NOT NULL,
    CreatedAt DATETIME2      NOT NULL
);

--DML
-- Generate 100,000 rows in one set-based statement (no loop).
-- Id 1..100000, AuthorId random 1..1000, CreatedAt random within the last 365 days.
INSERT INTO QuotesD8 (Id, AuthorId, [Text], CreatedAt)
SELECT TOP (100000)
       ROW_NUMBER() OVER (ORDER BY (SELECT NULL)),
       ABS(CHECKSUM(NEWID()) % 1000) + 1,
       'Sample quote',
       DATEADD(DAY, -(ABS(CHECKSUM(NEWID()) % 365)), GETDATE())
FROM sys.all_objects AS a
CROSS JOIN sys.all_objects AS b;

--Making heap for before outputs
-- Identical copy that will never get an index.
SELECT * INTO QuotesD8_Heap FROM QuotesD8;

--Checking if DML worked
-- Sanity check: both should say 100000.
SELECT (SELECT COUNT(*) FROM QuotesD8)      AS QuotesD8_Rows,
       (SELECT COUNT(*) FROM QuotesD8_Heap) AS QuotesD8_Heap_Rows;
