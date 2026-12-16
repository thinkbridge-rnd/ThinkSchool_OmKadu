# Isolation levels vs read anomalies

| Anomaly              | Lowest level that prevents it |
|----------------------|-------------------------------|
| Dirty read           | READ COMMITTED                |
| Non-repeatable read  | REPEATABLE READ               |
| Phantom read         | SERIALIZABLE                  |
