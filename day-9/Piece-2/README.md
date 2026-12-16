# Deadlock

Cause: S1 locks row 1 then row 2; S2 locks row 2 then row 1 -> each waits on the other.

Fix: both sessions update rows in the same order (Id 1, then Id 2).
Why it works: with one lock order a session can only wait, never form a cycle.

# Victim Message
```shell
Msg 1205, Level 13, State 51, Line 16
Transaction (Process ID 61) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
```

# Victim Message Image
![Victim Message Image](https://raw.githubusercontent.com/thinkbridge-rnd/ThinkSchool_OmKadu/main/day-9/Piece-2/vicimg.png)
