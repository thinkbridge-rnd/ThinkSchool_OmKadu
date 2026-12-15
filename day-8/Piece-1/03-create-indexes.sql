-- Creating one clustered and two non-clustered indexes on QuotesD8.

-- Clustered: the table itself is now stored in Id order. Only one allowed per table.
CREATE UNIQUE CLUSTERED INDEX IX_QuotesD8_Id
    ON QuotesD8 (Id);

-- Non-clustered: a separate sorted structure on AuthorId that points back to the row.
CREATE NONCLUSTERED INDEX IX_QuotesD8_AuthorId
    ON QuotesD8 (AuthorId);

-- Non-clustered on CreatedAt for date-range queries.
CREATE NONCLUSTERED INDEX IX_QuotesD8_CreatedAt
    ON QuotesD8 (CreatedAt);

-- Confirm the three indexes exist.
SELECT name, type_desc FROM sys.indexes WHERE object_id = OBJECT_ID('QuotesD8') ORDER BY index_id;
