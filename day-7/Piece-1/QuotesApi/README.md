# Day 7 Piece 1: Joins and CTEs

Copy of the Day-5 Piece-6 Quotes API, with authors moved into their own table.

- `Authors` table (unique, case-insensitive `Name`); `Quotes.AuthorId` is a foreign key to it.
- Migration `AddAuthorsTable` backfills Authors from the old `Quotes.Author` strings, so no data is lost.
- `GET /api/quotes`, `/api/quotes/{id}` use an INNER JOIN (`Include(q => q.Author)`); JSON shape is unchanged.
- `GET /api/quotes/authors`: each author with quote count and most recent quote, in one statement using two CTEs
  (`QuoteCounts`, `RankedQuotes` with `ROW_NUMBER()`) and LEFT JOINs. See `AuthorSummarySql` in `Repositories/QuoteRepository.cs`.
