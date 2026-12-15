-- Key column = what we search on (AuthorId).
-- INCLUDE columns = extra data stored at the leaf of the index, so the query never has to go back to the table.
-- (The clustered key Id is stored in every non-clustered index automatically.)
CREATE NONCLUSTERED INDEX IX_QuotesD8_AuthorId_Covering
    ON dbo.QuotesD8 (AuthorId)
    INCLUDE ([Text], CreatedAt);

-- In a real system you would REPLACE the old AuthorId index instead of keeping both (it is now redundant):
--   CREATE NONCLUSTERED INDEX IX_QuotesD8_AuthorId ON dbo.QuotesD8 (AuthorId)
--       INCLUDE ([Text], CreatedAt) WITH (DROP_EXISTING = ON);
-- Both are kept here only so the before/after comparison can be repeated.
