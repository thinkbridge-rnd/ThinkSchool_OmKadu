-- S1
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
BEGIN TRANSACTION;
SELECT Balance FROM IsolationDemo WHERE Id = 1;         -- 1000

-- S2
UPDATE IsolationDemo SET Balance = 2000 WHERE Id = 1;   -- auto-commits

-- S1
SELECT Balance FROM IsolationDemo WHERE Id = 1;         -- 2000 (same query, different result)
COMMIT;

-- Fix: repeat with S1 on REPEATABLE READ -> S2's UPDATE blocks until S1 commits
-- S1: SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;

-- Reset
UPDATE IsolationDemo SET Balance = 1000 WHERE Id = 1;
