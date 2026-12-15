# Day 8 Piece 2: Covering indexes and INCLUDEd columns

A **covering index** holds every column a query needs, so SQL Server answers it from the index alone and skips the
**Key Lookup** back to the table. No new data is added: this piece reuses the `QuotesD8` table and indexes from Piece 1
(run Piece-1 files `01` and `03` first). Connect to `QuotesDb_Day8`.

## Files (run in order)

| File | What it does |
|---|---|
| `01-before-covering.sql` | Removes the covering index if present, lists the indexes, and runs the query that does a Key Lookup. |
| `02-create-covering-index.sql` | Creates `IX_QuotesD8_AuthorId_Covering` on `AuthorId` with `INCLUDE ([Text], CreatedAt)`. |
| `03-after-covering.sql` | Runs the same query again, plus `SELECT *`, which is now covered too. |
| `04-index-size.sql` | Shows the cost: the covering index is larger than the key-only index. |
| `99-cleanup.sql` | Drops only the covering index. |

Turn on the actual execution plan before running 01 and 03, or add `SET STATISTICS XML ON;`. The IO numbers appear in the Messages tab.

## The idea

```sql
-- Before: index holds only AuthorId -> must look up [Text] and CreatedAt in the table for each row
SELECT AuthorId, [Text], CreatedAt FROM dbo.QuotesD8 WHERE AuthorId = 50;

-- Fix: store the missing columns in the index leaf with INCLUDE
CREATE NONCLUSTERED INDEX IX_QuotesD8_AuthorId_Covering
    ON dbo.QuotesD8 (AuthorId)
    INCLUDE ([Text], CreatedAt);
```

- **Key column** (`AuthorId`): what the index is sorted and searched by.
- **INCLUDE columns** (`[Text]`, `CreatedAt`): carried along at the leaf level only. They are not part of the sort order,
  so they cost less than putting them in the key, and they are what makes the index "cover" the query.
- The clustered key `Id` is stored in every non-clustered index automatically, so `SELECT *` is covered as well.

## Results (measured on my run of the query in `Untitled-1`)

| | Logical reads | Elapsed |
|---|---|---|
| Before (key lookup) | 106 | 25 ms |
| After (covering index) | **5** | **7 ms** |

That is about 20x fewer page reads for the same query and the same result rows.

## Proof from the plan

| | Before | After |
|---|---|---|
| Operators | Index Seek (`IX_QuotesD8_AuthorId`) + **Key Lookup** (clustered index) + Nested Loops | **Index Seek** (`IX_QuotesD8_AuthorId_Covering`) only |
| Key Lookup | present | gone |

In the actual plan, click the Index Seek on the new index: its **Output List** shows `AuthorId`, `Text` and `CreatedAt`
all coming from the index itself. In the "before" plan the Key Lookup operator lists `Text` and `CreatedAt` as its output instead.

# Screenshots of Actual Plan
1. <b>Before</b>
![beforeimage](https://raw.githubusercontent.com/thinkbridge-rnd/ThinkSchool_OmKadu/main/day-8/Piece-2/before.png)
2. <b>After</b>
![afterimage](https://raw.githubusercontent.com/thinkbridge-rnd/ThinkSchool_OmKadu/main/day-8/Piece-2/after.png   )
## Trade-offs

- The covering index stores `[Text]` and `CreatedAt` a second time, so it is bigger (see `04-index-size.sql`).
- Every insert, update or delete on those columns must now also update this index.
- Cover your hottest queries, and keep INCLUDE lists short. Do not include every column.
- Once the covering index exists, the key-only `IX_QuotesD8_AuthorId` is redundant. In a real system we will replace it using
  `WITH (DROP_EXISTING = ON)` (shown as a comment in `02`). Both are kept here only so the comparison can be repeated.

