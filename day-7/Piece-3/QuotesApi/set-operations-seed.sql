-- Part 1 seeds quotes, categories, tags and quote-tags (safe to re-run).
-- The three queries are in set-operations.sql.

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

-- ===== Part 1b: categories, tags, and which quotes carry which tag =====
INSERT INTO Categories(Name)
SELECT v.Name FROM (VALUES ('Era'), ('Theme'), ('Mood')) v(Name)
WHERE NOT EXISTS (SELECT 1 FROM Categories c WHERE c.Name = v.Name);

DECLARE @tags TABLE (Categories nvarchar(50), Tag nvarchar(50));
INSERT INTO @tags VALUES
 ('Era','classic'), ('Era','modern'),
 ('Theme','wisdom'), ('Theme','courage'), ('Theme','perseverance'),
 ('Mood','wisdom'),  ('Mood','hopeful');   -- 'wisdom' exists in two categories on purpose

INSERT INTO Tags (Name, CategoryId)
SELECT t.Tag, c.Id FROM @tags t JOIN Categories c ON c.Name = t.Categories
WHERE NOT EXISTS (SELECT 1 FROM Tags x WHERE x.CategoryId = c.Id AND x.Name = t.Tag);

-- (quote text starts with..., category, tag). Seneca, Ada Lovelace and Marie Curie are left untagged on purpose.
DECLARE @map TABLE (TextStart nvarchar(60), Categories nvarchar(50), Tag nvarchar(50));
INSERT INTO @map VALUES
 ('The secret of getting ahead',   'Era','classic'),  ('The secret of getting ahead',   'Theme','perseverance'),
 ('Kindness is the language',      'Era','classic'),  ('Kindness is the language',      'Mood','hopeful'),
 ('Courage is resistance',         'Era','classic'),  ('Courage is resistance',         'Theme','courage'),
 ('Whenever you find yourself',    'Era','modern'),   ('Whenever you find yourself',    'Theme','wisdom'),
 ('Be yourself; everyone',         'Era','classic'),  ('Be yourself; everyone',         'Mood','wisdom'),
 ('Nothing will work unless',      'Era','modern'),   ('Nothing will work unless',      'Theme','perseverance'),
 ('We delight in the beauty',      'Era','modern'),   ('We delight in the beauty',      'Mood','hopeful'),
 ('Imagination is more important', 'Era','classic'),  ('Imagination is more important', 'Theme','wisdom'),
 ('The important thing is not',    'Era','modern'),   ('The important thing is not',    'Theme','wisdom'),
 ('It does not matter how slowly', 'Era','classic'),  ('It does not matter how slowly', 'Theme','perseverance'),
 ('We are what we repeatedly',     'Era','classic'),  ('Quality is not an act',         'Era','classic'),
 ('A journey of a thousand miles', 'Era','classic'),  ('A journey of a thousand miles', 'Theme','perseverance'),
 ('It always seems impossible',    'Era','modern'),   ('It always seems impossible',    'Theme','courage'),
 ('Education is the most powerful','Era','modern'),   ('Education is the most powerful','Mood','hopeful');

INSERT INTO QuoteTags (QuoteId, TagId)
SELECT DISTINCT q.Id, t.Id
FROM @map m
JOIN Quotes q     ON q.[Text] LIKE m.TextStart + '%'
JOIN Categories c ON c.Name = m.Categories
JOIN Tags t       ON t.CategoryId = c.Id AND t.Name = m.Tag
WHERE NOT EXISTS (SELECT 1 FROM QuoteTags x WHERE x.QuoteId = q.Id AND x.TagId = t.Id);

