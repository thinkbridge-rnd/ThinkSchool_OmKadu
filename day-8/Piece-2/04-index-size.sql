-- The cost of covering: the INCLUDE columns are stored a second time, so the index is bigger.
SELECT i.name AS IndexName,
       i.type_desc,
       SUM(ps.used_page_count) AS PagesUsed,
       SUM(ps.used_page_count) * 8 / 1024.0 AS SizeMB
FROM   sys.indexes i
JOIN   sys.dm_db_partition_stats ps ON ps.object_id = i.object_id AND ps.index_id = i.index_id
WHERE  i.object_id = OBJECT_ID('dbo.QuotesD8')
GROUP BY i.name, i.type_desc
ORDER BY PagesUsed DESC;
