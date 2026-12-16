USE Isolation;

-- S1 and S2 both lock Id = 1 first, then Id = 2

-- S1
BEGIN TRANSACTION;
UPDATE IsolationDemo SET Balance = Balance - 100 WHERE Id = 1;
UPDATE IsolationDemo SET Balance = Balance + 100 WHERE Id = 2;
COMMIT;

-- S2
BEGIN TRANSACTION;
UPDATE IsolationDemo SET Balance = Balance + 200 WHERE Id = 1;   -- just waits for S1, no cycle, can say blocking
UPDATE IsolationDemo SET Balance = Balance - 200 WHERE Id = 2;
COMMIT;
