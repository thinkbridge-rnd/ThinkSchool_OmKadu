-- Removes only the covering index created in this piece. Piece-1 tables and indexes are left alone.
DROP INDEX IF EXISTS IX_QuotesD8_AuthorId_Covering ON dbo.QuotesD8;
