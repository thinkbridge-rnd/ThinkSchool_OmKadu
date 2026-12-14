-- Day 7 Piece 2: window functions. Run in the SQL Server extension against QuotesDb_Day7.
-- Part 1 seeds sample data (same as Piece 1; skips quotes that already exist, so re-running is safe).
-- Part 2 is the exercise query. Part 3 shows ROW_NUMBER vs RANK vs DENSE_RANK, LEAD, and a running total.

-- ===== Part 1: seed, adding data in authors and quotes table =====
DECLARE @seed TABLE (Author nvarchar(100), [Text] nvarchar(500), CreatedAt datetime2);
INSERT INTO @seed VALUES
 ('Mark Twain',      'The secret of getting ahead is getting started.',            '2026-01-05T09:00:00'),
 ('Mark Twain',      'Kindness is the language the deaf can hear.',                '2026-03-12T10:30:00'),
 ('Mark Twain',      'Courage is resistance to fear, not absence of fear.',        '2026-06-20T08:15:00'),
 ('Mark Twain',      'Whenever you find yourself on the side of the majority.',    '2026-09-01T17:45:00'),
 ('Oscar Wilde',     'Be yourself; everyone else is already taken.',               '2026-02-14T12:00:00'),
 ('Oscar Wilde',     'We are all in the gutter, but some of us are looking at the stars.', '2026-07-07T19:20:00'),
 ('Oscar Wilde',     'Experience is simply the name we give our mistakes.',        '2026-10-10T11:11:00'),
 ('Maya Angelou',    'Nothing will work unless you do.',                           '2026-04-02T07:30:00'),
 ('Maya Angelou',    'We delight in the beauty of the butterfly.',                 '2026-11-23T14:05:00'),
 ('Albert Einstein', 'Imagination is more important than knowledge.',              '2026-05-18T16:40:00'),
 ('Albert Einstein', 'Life is like riding a bicycle. To keep your balance, keep moving.', '2026-08-30T09:59:00'),
 ('Albert Einstein', 'Try not to become a man of success, but of value.',          '2026-12-01T13:25:00'),
 ('Albert Einstein', 'The important thing is not to stop questioning.',            '2026-12-10T08:00:00'),
 ('Confucius',       'It does not matter how slowly you go as long as you do not stop.', '2026-01-20T06:45:00'),
 ('Aristotle',       'We are what we repeatedly do.',                              '2026-02-28T20:10:00'),
 ('Aristotle',       'Quality is not an act, it is a habit.',                      '2026-03-30T18:00:00'),
 ('Lao Tzu',         'A journey of a thousand miles begins with a single step.',   '2026-04-15T05:50:00'),
 ('Marie Curie',     'Nothing in life is to be feared, it is only to be understood.', '2026-05-05T10:00:00'),
 ('Nelson Mandela',  'It always seems impossible until it is done.',               '2026-06-06T15:30:00'),
 ('Nelson Mandela',  'Education is the most powerful weapon.',                     '2026-09-19T12:12:00'),
 ('Seneca',          'Luck is what happens when preparation meets opportunity.',   '2026-07-25T21:00:00'),
 ('Ada Lovelace',    'That brain of mine is something more than merely mortal.',   '2026-10-31T23:15:00');

INSERT INTO Authors (Name)
SELECT DISTINCT s.Author FROM @seed s
WHERE NOT EXISTS (SELECT 1 FROM Authors a WHERE a.Name = s.Author);

INSERT INTO Quotes (AuthorId, [Text], CreatedAt, OwnerId)
SELECT a.Id, s.[Text], s.CreatedAt, NULL
FROM @seed s
JOIN Authors a ON a.Name = s.Author
WHERE NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.AuthorId = a.Id AND q.[Text] = s.[Text]);

-- ===== Part 2 (EXERCISE): per author, each quote with a running count and days since their previous quote =====
SELECT a.Name                                   AS Author,
       q.Id                                     AS QuoteId,
       q.CreatedAt,
       -- running count: SUM(1) over every row from the author's first quote up to this one
       SUM(1) OVER (PARTITION BY q.AuthorId
                    ORDER BY q.CreatedAt, q.Id
                    ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningCount,
       -- gap: this quote's date minus the previous quote's date (LAG), NULL for the first quote
       DATEDIFF(DAY,
                LAG(q.CreatedAt) OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.Id),
                q.CreatedAt)                    AS DaysSincePrevious,
       LEFT(q.[Text], 40)                       AS QuoteStart
FROM Quotes q
JOIN Authors a ON a.Id = q.AuthorId
ORDER BY a.Name, q.CreatedAt, q.Id;

-- ===== Part 3a: ROW_NUMBER vs RANK vs DENSE_RANK (authors by quote count; ties are the point) =====
WITH QuoteCounts AS (
    SELECT AuthorId, COUNT(*) AS QuoteCount FROM Quotes GROUP BY AuthorId
)
SELECT a.Name AS Author,
       c.QuoteCount,
       ROW_NUMBER() OVER (ORDER BY c.QuoteCount DESC, a.Name) AS RowNum,    -- always 1,2,3,4... ties broken arbitrarily
       RANK()       OVER (ORDER BY c.QuoteCount DESC)         AS Rnk,       -- ties share a rank, then a gap (1,1,3)
       DENSE_RANK() OVER (ORDER BY c.QuoteCount DESC)         AS DenseRnk   -- ties share a rank, no gap (1,1,2)
FROM QuoteCounts c
JOIN Authors a ON a.Id = c.AuthorId
ORDER BY RowNum;

-- ===== Part 3b: LEAD: for each quote, when does the author post next? =====
SELECT a.Name AS Author, q.CreatedAt,
       LEAD(q.CreatedAt) OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.Id) AS NextQuoteAt,
       DATEDIFF(DAY, q.CreatedAt,
                LEAD(q.CreatedAt) OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.Id)) AS DaysUntilNext
FROM Quotes q
JOIN Authors a ON a.Id = q.AuthorId
ORDER BY a.Name, q.CreatedAt;

-- ===== Part 3c: running total of ALL quotes by month (aggregate first, then window over the aggregate) =====
WITH Monthly AS (
    SELECT DATEFROMPARTS(YEAR(CreatedAt), MONTH(CreatedAt), 1) AS [Month], COUNT(*) AS QuotesThatMonth
    FROM Quotes
    GROUP BY DATEFROMPARTS(YEAR(CreatedAt), MONTH(CreatedAt), 1)
)
SELECT [Month],
       QuotesThatMonth,
       SUM(QuotesThatMonth) OVER (ORDER BY [Month] ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningTotal
FROM Monthly
ORDER BY [Month];
