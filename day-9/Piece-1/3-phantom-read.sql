-- S1
SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;
BEGIN TRANSACTION;
SELECT * FROM IsolationDemo WHERE Balance >= 2000;      -- 2 rows

-- S2
INSERT INTO IsolationDemo VALUES (4, 'Rohan', 4000);    -- auto-commits

-- S1
SELECT * FROM IsolationDemo WHERE Balance >= 2000;      -- 3 rows (phantom: Rohan)
COMMIT;

-- Fix: repeat with S1 on SERIALIZABLE -> S2's INSERT blocks until S1 commits
-- S1: SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

-- Reset
DELETE IsolationDemo WHERE Id = 4;
