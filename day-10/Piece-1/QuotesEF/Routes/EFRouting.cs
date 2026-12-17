using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using QuotesEF.Data;

namespace QuotesEF.Routes;

public static class EFRouting
{
    public static WebApplication MapTrackingPoints(this WebApplication app)
    {
        var group = app.MapGroup("/"); // can be avoided but kept to remember convention

                group.MapGet("quotes", async (
                    QuotesDbContext db,
                    CancellationToken ct) =>
        {
            var quotes = await db.Quotes
                .Take(10)
                .ToListAsync(ct);

            return Results.Ok(quotes);
});

        group.MapGet("/tracking", async (
            QuotesDbContext db,
            CancellationToken ct) =>
        {
            var quote = await db.Quotes.FirstAsync(ct);

            var before = db.Entry(quote).State.ToString();

            quote.Text = "Modified quote";

            db.ChangeTracker.DetectChanges();

            var after = db.Entry(quote).State.ToString();

            return Results.Ok(new
            {
                Before = before,
                After = after
            });
        });

        app.MapGet("/identity", async (
            QuotesDbContext db,
            CancellationToken ct) =>
        {
            var q1 = await db.Quotes
                .FirstAsync(ct);

            var q2 = await db.Quotes
                .FirstAsync(q => q.Id == q1.Id, ct);

            return Results.Ok(new
            {
                Quote1Id = q1.Id,
                Quote2Id = q2.Id,
                SameObject = ReferenceEquals(q1, q2),
                TrackedEntities = db.ChangeTracker.Entries().Count()
            });
        });

        app.MapGet("/identity-no-tracking", async (
            QuotesDbContext db,
            CancellationToken ct) =>
        {
            var q1 = await db.Quotes
                .AsNoTracking()
                .FirstAsync(ct);

            var q2 = await db.Quotes
                .AsNoTracking()
                .FirstAsync(q => q.Id == q1.Id, ct);

            return Results.Ok(new
            {
                Quote1Id = q1.Id,
                Quote2Id = q2.Id,
                SameObject = ReferenceEquals(q1, q2),
                TrackedEntities = db.ChangeTracker.Entries().Count()
            });
        });

        app.MapGet("/benchmark/tracking", async (
            QuotesDbContext db, CancellationToken ct) =>
        {
            long before = GC.GetTotalAllocatedBytes(true);

            var sw = Stopwatch.StartNew();

            var quotes = await db.Quotes
                .AsTracking()
                .OrderBy(q => q.Id)
                .Take(10000)
                .ToListAsync(ct);

            sw.Stop();

            long after = GC.GetTotalAllocatedBytes(true);

            return Results.Ok(new
            {
                Records = quotes.Count,
                TimeMs = sw.ElapsedMilliseconds,
                AllocatedMB = (after - before) / (1024.0 * 1024),
                TrackedEntities = db.ChangeTracker.Entries().Count()
            });
        });

        app.MapGet("/benchmark/no-tracking", async (
            QuotesDbContext db, CancellationToken ct) =>
        {
            long before = GC.GetTotalAllocatedBytes(true);

            var sw = Stopwatch.StartNew();

            var quotes = await db.Quotes
                .AsNoTracking()
                .OrderBy(q => q.Id)
                .Take(10000)
                .ToListAsync(ct);

            sw.Stop();

            long after = GC.GetTotalAllocatedBytes(true);

            return Results.Ok(new
            {
                Records = quotes.Count,
                TimeMs = sw.ElapsedMilliseconds,
                AllocatedMB = (after - before) / (1024.0 * 1024),
                TrackedEntities = db.ChangeTracker.Entries().Count()
            });
        });




        return app;
    }
}