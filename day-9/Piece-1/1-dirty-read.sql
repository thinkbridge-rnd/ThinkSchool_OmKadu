-- Run each step in the order shown (S1 = session 1, S2 = session 2)

-- S1
BEGIN TRANSACTION;
UPDATE IsolationDemo SET Balance = 5000 WHERE Id = 1;   -- not committed

-- S2
SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;
SELECT Balance FROM IsolationDemo WHERE Id = 1;         -- 5000 (dirty)

-- S1
ROLLBACK;                                               -- 5000 never existed

-- Fix: S2 with READ COMMITTED -> SELECT blocks until S1 finishes, then returns 1000
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
