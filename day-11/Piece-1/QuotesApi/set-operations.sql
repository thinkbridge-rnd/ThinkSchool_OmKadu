-- Day 7 Piece 3: set operations. Run set-operations-seed.sql first (once) to load the data.
-- Tables: Authors(Id, Name)  Quotes(Id, AuthorId, Text)  Tags(Id, Name, CategoryId)
--         Categories(Id, Name)  QuoteTags(QuoteId, TagId)

-- Q1. Authors who have quotes but no tags.        Operator: EXCEPT (in the first list, not in the second)
SELECT a.Name
FROM Authors a
JOIN Quotes q ON q.AuthorId = a.Id
EXCEPT
SELECT a.Name
FROM Authors a
JOIN Quotes q ON q.AuthorId = a.Id
JOIN QuoteTags qt ON qt.QuoteId = q.Id;

-- Q2. Authors in both the 'classic' and 'modern' sets.   Operator: INTERSECT (in the first list AND the second)
SELECT a.Name
FROM Authors a
JOIN Quotes q ON q.AuthorId = a.Id
JOIN QuoteTags qt ON qt.QuoteId = q.Id
JOIN Tags t ON t.Id = qt.TagId
WHERE t.Name = 'classic'
INTERSECT
SELECT a.Name
FROM Authors a
JOIN Quotes q ON q.AuthorId = a.Id
JOIN QuoteTags qt ON qt.QuoteId = q.Id
JOIN Tags t ON t.Id = qt.TagId
WHERE t.Name = 'modern';

-- Q3. Combined distinct tag list across two categories (Theme and Mood).   Operator: UNION (stack + remove duplicates)
SELECT Name
FROM Tags
WHERE CategoryId = (SELECT Id FROM Categories WHERE Name = 'Theme')
UNION
SELECT Name
FROM Tags
WHERE CategoryId = (SELECT Id FROM Categories WHERE Name = 'Mood');
