# Day 8 Piece 1: Clustered vs non-clustered indexes

Indexes make reads faster and writes slower. This piece shows both, on a generated table of 100,000 rows,
using `SET STATISTICS IO ON` and the actual execution plan.

## Files (run in order, connected to `QuotesDb_Day8`)

| File | What it does |
|---|---|
| `01-create-and-seed.sql` | Creates `QuotesD8` and generates 100,000 rows. Makes an identical index-free copy, `QuotesD8_Heap`, for the "before" baseline. Safe to re-run. |
| `02-before-indexes.sql` | Three trial queries on the heap (no indexes). |
| `03-create-indexes.sql` | One clustered and two non-clustered indexes on `QuotesD8`. |
| `04-after-indexes.sql` | The same three queries on the indexed table, plus two "covering" bonus queries. |
| `05-write-cost.sql` | Inserts 10,000 rows into the heap and into the indexed table to show the cost of writes. |
| `99-cleanup.sql` | Drops the practice tables. |

Before running 02 and 04, turn on **Include Actual Execution Plan** in the query toolbar.
The data is random, so the numbers can differ slightly from the ones below.

## The indexes

| Index | Type | Column | Why |
|---|---|---|---|
| `IX_QuotesD8_Id` | Unique clustered | `Id` | Stores the table itself in `Id` order. Only one per table. |
| `IX_QuotesD8_AuthorId` | Non-clustered | `AuthorId` | Separate sorted structure pointing back to the rows. |
| `IX_QuotesD8_CreatedAt` | Non-clustered | `CreatedAt` | Same, for date ranges. |

## Results (logical reads, from `SET STATISTICS IO`)

| Query | Before (heap) | After (indexed) | Plan after |
|---|---|---|---|
| A: `WHERE Id = 50000` (1 row) | 658, Table Scan | **3** | Clustered Index Seek |
| B: `WHERE AuthorId = 50` (106 rows) | 658, Table Scan | 534 | Index Seek + Key Lookup |
| C: `WHERE CreatedAt >= last 7 days` (1,914 rows) | 658, Table Scan | 662 | Clustered Index Scan |
| Bonus: `SELECT Id, AuthorId ... AuthorId = 50` | n/a | **2** | Index Seek (covering) |
| Bonus 2: `SELECT Id, CreatedAt ... last 7 days` | n/a | **12** | Index Seek (covering) |

## What the numbers show

- **A is the big win.** A clustered index lets SQL Server jump straight to one row: 658 reads down to 3.
- **B only improves a little.** The non-clustered index finds the 106 rows fast, but `SELECT *` needs the other
  columns, so each row costs a **Key Lookup** back to the clustered index. About 100 lookups cost almost as much as a scan.
- **C did not use its index at all.** About 2% of the table matches, and SQL Server decided that 1,914 key lookups
  would cost more than just scanning, so it scanned. This is the "tipping point". An index only helps when the
  query is selective enough, or when it covers the query.
- **Covering fixes B and C.** Selecting only columns that the index already holds removes the Key Lookup:
  2 reads for the AuthorId query and 12 for the date query.

## Cost of writes (`05-write-cost.sql`, 10,000 inserted rows)

| Table | Logical reads | Elapsed |
|---|---|---|
| `QuotesD8_Heap` (no indexes) | about 10,000 | about 39 ms |
| `QuotesD8` (1 clustered + 2 non-clustered) | about 130,000 (including a work table) | about 169 ms |

Every insert must also update all three indexes, so the indexed table does roughly 13x the reads and takes about
4x as long. That is the tax paid for faster reads, so add indexes for queries you actually run, not for every column.

## Summary

1. A clustered index orders the table itself, so there is one per table. It is best for the key we look up by.
2. A non-clustered index is a separate structure with a pointer back to the row. A Key Lookup is the price when
   the query needs columns the index does not hold.
3. The optimizer ignores an index when the query returns too many rows.
4. Covering queries (select only indexed columns) avoid the lookup.
5. Every extra index slows inserts, updates and deletes.
