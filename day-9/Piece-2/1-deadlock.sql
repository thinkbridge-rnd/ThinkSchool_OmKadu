USE Isolation;
DBCC TRACEON (1222, -1);   -- graph goes to the SQL Server error log

-- S1
BEGIN TRANSACTION;
UPDATE IsolationDemo SET Balance = Balance - 100 WHERE Id = 1;   -- locks row 1

-- S2
BEGIN TRANSACTION;
UPDATE IsolationDemo SET Balance = Balance - 200 WHERE Id = 2;   -- locks row 2

-- S1
UPDATE IsolationDemo SET Balance = Balance + 100 WHERE Id = 2;   -- waits for S2

-- S2
UPDATE IsolationDemo SET Balance = Balance + 200 WHERE Id = 1;   -- waits for S1 -> deadlock

-- One session is killed with:
-- Msg 1205: Transaction was deadlocked on lock resources with another process and has been chosen as the deadlock victim.

-- Read the graph
EXEC sp_readerrorlog 0, 1, 'deadlock-list';

-- Cleanup
IF @@TRANCOUNT > 0 ROLLBACK;
