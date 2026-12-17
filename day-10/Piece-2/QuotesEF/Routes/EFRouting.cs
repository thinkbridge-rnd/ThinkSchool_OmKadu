using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using QuotesEF.Data;
using QuotesEF.DTO;

namespace QuotesEF.Routes;

public static class EFRouting
{
    public static WebApplication MapTrackingPoints(this WebApplication app)
    {
        var group = app.MapGroup("/"); // can be avoided but kept to remember convention

        group.MapGet("/full-entity", async (
        QuotesDbContext db, CancellationToken ct) =>
    {
        var query = db.Quotes
            .AsNoTracking()
            .OrderBy(q => q.Id)
            .Take(10); //not executed yet

        Console.WriteLine(query.ToQueryString());

        var quotes = await query.ToListAsync(ct); //now executed

        return Results.Ok(quotes);
    });

        app.MapGet("/projection", async (
        QuotesDbContext db, CancellationToken ct) =>
    {
        var query = db.Quotes
            .OrderBy(q => q.Id)
            .Take(10)
            .Select(q => new QuoteDto
            {
                Id = q.Id,
                Text = q.Text
            });

        Console.WriteLine(query.ToQueryString());

        var quotes = await query.ToListAsync(ct);

        return Results.Ok(quotes);
    });

        app.MapGet("/client-eval", async (
        QuotesDbContext db, CancellationToken ct) =>
    {
        var quotes = await db.Quotes //first brought data from server/db to client
            .AsNoTracking()
            .ToListAsync(ct);

        var result = quotes
            .Where(q => q.Author == "Author 50") // then client filtered all the data
            .ToList();

        return Results.Ok(new
        {
            FetchedRecords = quotes.Count,  
            MatchedRecords = result.Count,
            Data = result
        });
    });


        app.MapGet("/server-eval", async (
            QuotesDbContext db, CancellationToken ct) =>
        {
            var result = await db.Quotes
                .AsNoTracking()
                .Where(q => q.Author == "Author 50") //first filter at server/db 
                .ToListAsync(ct);                    // then sent to client

            return Results.Ok(new
            {
                FetchedRecords = result.Count,
                Data = result
            });
        });

        // group.MapGet("quotes", async (
        //             QuotesDbContext db,
        //             CancellationToken ct) =>
        // {
        //     var quotes = await db.Quotes
        //         .Take(10)
        //         .ToListAsync(ct);

        //     return Results.Ok(quotes);
        // });

        // group.MapGet("/tracking", async (
        //     QuotesDbContext db,
        //     CancellationToken ct) =>
        // {
        //     var quote = await db.Quotes.FirstAsync(ct);

        //     var before = db.Entry(quote).State.ToString();

        //     quote.Text = "Modified quote";

        //     db.ChangeTracker.DetectChanges();

        //     var after = db.Entry(quote).State.ToString();

        //     return Results.Ok(new
        //     {
        //         Before = before,
        //         After = after
        //     });
        // });

        // app.MapGet("/identity", async (
        //     QuotesDbContext db,
        //     CancellationToken ct) =>
        // {
        //     var q1 = await db.Quotes
        //         .FirstAsync(ct);

        //     var q2 = await db.Quotes
        //         .FirstAsync(q => q.Id == q1.Id, ct);

        //     return Results.Ok(new
        //     {
        //         Quote1Id = q1.Id,
        //         Quote2Id = q2.Id,
        //         SameObject = ReferenceEquals(q1, q2),
        //         TrackedEntities = db.ChangeTracker.Entries().Count()
        //     });
        // });

        // app.MapGet("/identity-no-tracking", async (
        //     QuotesDbContext db,
        //     CancellationToken ct) =>
        // {
        //     var q1 = await db.Quotes
        //         .AsNoTracking()
        //         .FirstAsync(ct);

        //     var q2 = await db.Quotes
        //         .AsNoTracking()
        //         .FirstAsync(q => q.Id == q1.Id, ct);

        //     return Results.Ok(new
        //     {
        //         Quote1Id = q1.Id,
        //         Quote2Id = q2.Id,
        //         SameObject = ReferenceEquals(q1, q2),
        //         TrackedEntities = db.ChangeTracker.Entries().Count()
        //     });
        // });

        // app.MapGet("/benchmark/tracking", async (
        //     QuotesDbContext db, CancellationToken ct) =>
        // {
        //     long before = GC.GetTotalAllocatedBytes(true);

        //     var sw = Stopwatch.StartNew();

        //     var quotes = await db.Quotes
        //         .AsTracking()
        //         .OrderBy(q => q.Id)
        //         .Take(10000)
        //         .ToListAsync(ct);

        //     sw.Stop();

        //     long after = GC.GetTotalAllocatedBytes(true);

        //     return Results.Ok(new
        //     {
        //         Records = quotes.Count,
        //         TimeMs = sw.ElapsedMilliseconds,
        //         AllocatedMB = (after - before) / (1024.0 * 1024),
        //         TrackedEntities = db.ChangeTracker.Entries().Count()
        //     });
        // });

        // app.MapGet("/benchmark/no-tracking", async (
        //     QuotesDbContext db, CancellationToken ct) =>
        // {
        //     long before = GC.GetTotalAllocatedBytes(true);

        //     var sw = Stopwatch.StartNew();

        //     var quotes = await db.Quotes
        //         .AsNoTracking()
        //         .OrderBy(q => q.Id)
        //         .Take(10000)
        //         .ToListAsync(ct);

        //     sw.Stop();

        //     long after = GC.GetTotalAllocatedBytes(true);

        //     return Results.Ok(new
        //     {
        //         Records = quotes.Count,
        //         TimeMs = sw.ElapsedMilliseconds,
        //         AllocatedMB = (after - before) / (1024.0 * 1024),
        //         TrackedEntities = db.ChangeTracker.Entries().Count()
        //     });
        // });




        return app;
    }
}