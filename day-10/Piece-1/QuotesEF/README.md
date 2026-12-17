# EF Core Change Tracker and AsNoTracking

## Steps performed

### 1. Created a .NET web application

Created a new ASP.NET Core web application and installed the required EF Core SQL Server package.

### 2. Configured DbContext

Created `QuotesDbContext` inside the Data folder and registered it in `Program.cs` using dependency injection.

```csharp
builder.Services.AddDbContext<QuotesDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
```

Configured the connection string to connect the application to SQL Server.

### 3. Mapped the entity to the database

Created the Quote model and configured EF Core to map the C# class to the SQL table and its properties to the corresponding columns.

Ran the application using `dotnet run`.

### 4. Inserted 10,000 records

Used a CTE and CROSS JOIN to generate 10,000 sample quotes.

```sql
WITH Tally AS (
    SELECT TOP (10000)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM master.sys.all_objects AS a
    CROSS JOIN master.sys.all_objects AS b
)
INSERT INTO Quotes (Author, [Text], CreatedAt)
SELECT 'Author ' + CAST(n AS VARCHAR(10)),
       'Quote text number ' + CAST(n AS VARCHAR(10)),
       GETUTCDATE()
FROM Tally;
```

### 5. Added endpoints

Added routes in `Program.cs` to test the following:

- `/quotes` - Retrieve quotes from the database.
- `/tracking` - Check entity state before and after modification.
- `/identity` - Check identity resolution with tracking.
- `/identity-no-tracking` - Check identity resolution without tracking.
- `/benchmark/tracking` - Read 10,000 records with tracking.
- `/benchmark/no-tracking` - Read 10,000 records without tracking.

### 6. Tested change tracking and identity resolution

Observed that the entity state changes from `Unchanged` to `Modified` after modifying a tracked entity and detecting changes.

Used `ReferenceEquals()` to check whether two queries returning the same record refer to the same object.

With tracking, it returns true. Without tracking, it returns false.

### 7. Measured performance

Used `Stopwatch` to measure execution time and `GC.GetTotalAllocatedBytes()` to measure memory allocations.

| Metric | Tracking | AsNoTracking |
|---|---:|---:|
| Records | 10000 | 10000 |
| Execution time | 108 ms | 33 ms |
| Memory allocated | 11.87 MiB | 6.48 MiB |
| Tracked entities | 10000 | 0 |

AsNoTracking reduced execution time by approximately 69% and memory allocations by 45% in this experiment.

### 8. Refactored Program.cs

To make `Program.cs` readable and modular, created a `Routes` folder and added an `EFRouting.cs` file.

Moved all the endpoints from `Program.cs` to `EFRouting.cs` using an extension method with `WebApplication`.

Called the extension method from `Program.cs` to register all the routes.

## Conclusion

AsNoTracking is useful for read-only operations because it avoids change-tracking overhead.

I would not use AsNoTracking when retrieving an entity that needs to be modified and saved using SaveChangesAsync().
