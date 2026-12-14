# Day 7 Piece 2: Window functions

Copy of Day-7 Piece-1 (same Authors/Quotes schema, same `QuotesDb_Day7` database).
The work is in `../window-functions.sql`: ROW_NUMBER, RANK, DENSE_RANK, LAG, LEAD and running totals (`SUM() OVER`).

# Window Function Query
```sql
SELECT a.Name AS Author, q.Id AS QuoteId, q.CreatedAt,
       COUNT(*) OVER (PARTITION BY q.AuthorId
                    ORDER BY q.CreatedAt, q.Id
                    ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningCount,
       DATEDIFF(DAY,
                LAG(q.CreatedAt) OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.Id),
                q.CreatedAt) AS GapInDays
FROM Quotes q
JOIN Authors a ON a.Id = q.AuthorId
ORDER BY a.Name, q.CreatedAt, q.Id;
```

# Working
1. FROM Quotes q JOIN Authors a puts each quote next to its author's name.
2. ORDER BY a.Name, q.CreatedAt, q.Id only sorts the final output. It doesn't affect the window calculations.
3. RunningCount counts, for each quote, how many of that author's quotes exist up to and including this one.
4. GapInDays is DATEDIFF(DAY, previous quote's date, this quote's date), and LAG supplies the previous date. The first quote per author has no previous row, so it gets NULL.

# New Learning
ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
- UNBOUNDED PRECEDING means from the first row of the partition.
- CURRENT ROW means up to the row being calculated.