# Day 7 Piece 3: Set operations

Copy of Piece-2 plus `Categories`, `Tags` and `QuoteTags` tables (migration `AddTagsAndCategories`, additive only).
The work is in `set-operations.sql`: EXCEPT, INTERSECT and UNION answering three business questions.

# Added three tables
1. Category(int Id, string Name, List<Tag> Tags).
Ex: Era, Mood, Theme
2. Tag(int Id, string Name, int CategoryId, Category Category).
Ex: classic & modern
3. QuoteTag(int QuoteId, int TagId)

# Q1: authors with quotes but no tags. EXCEPT.
```sql
SELECT a.Name
FROM Authors a
JOIN Quotes q ON q.AuthorId = a.Id
EXCEPT
SELECT a.Name
FROM Authors a
JOIN Quotes q ON q.AuthorId = a.Id
JOIN QuoteTags qt ON qt.QuoteId = q.Id;
```

# Q2: authors in both 'classic' and 'modern'. INTERSECT.
```sql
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
```

# Q3: combined distinct tags from two categories. UNION
```sql
SELECT Name FROM Tags
WHERE CategoryId = (SELECT Id FROM Categories WHERE Name = 'Theme')
UNION
SELECT Name FROM Tags
WHERE CategoryId = (SELECT Id FROM Categories WHERE Name = 'Mood');
```