
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Extensions;
using QuotesApi.Middleware;
using Serilog;
using Serilog.Context;

// Minimal console logger that only lives until the real one (below) is configured, so that
// startup failures such as a missing JWT key are still logged.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args); //1 init. the app

    // Replace the default logger with Serilog. Levels, sinks and the output template all come from
    // the "Serilog" section of appsettings*.json; Enrich.FromLogContext() is what lets the TraceId
    // pushed by the middleware below appear on every log line of a request.
    builder.Host.UseSerilog((context, services, loggerConfiguration) => loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    // Local JWT + (optional) Entra ID, routed by a policy scheme
    builder.Services.AddApiAuthentication(builder.Configuration);

    // Register database and repository services
    builder.Services.AddInfrastructure(builder.Configuration); //2 reg. SQL Server and repo

    var app = builder.Build(); //3 create app

    // Must be FIRST: puts the request's TraceId on every log line written while the request runs,
    // including the request summary line and anything logged by the exception middleware.
    app.Use(async (context, next) =>
    {
        using (LogContext.PushProperty("TraceId", context.TraceIdentifier))
        {
            await next();
        }
    });

    // One summary line per request ("HTTP POST /api/quotes responded 200 in 14 ms") instead of
    // the several noisy Microsoft.AspNetCore lines, which are silenced to Warning in appsettings.
    app.UseSerilogRequestLogging();

    // Handle unexpected exceptions
    app.UseMiddleware<ExceptionHandlingMiddleware>(); //4 reg exception handling midd.

    // Bring the database to the latest schema (creates the database itself if it does not exist yet).
    // Fine for development and tests; for a multi-instance production deploy, run migrations as a
    // separate deployment step instead so two instances never migrate at the same time.
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider
            .GetRequiredService<QuotesDbContext>();

        db.Database.Migrate(); //5 apply EF migrations
    }

    app.UseAuthentication(); //both are inbuilt middleware extension methods
    app.UseAuthorization();

    // Register API endpoints
    app.MapQuoteEndpoints(); //6 reg. endpoints
    app.MapAuthEndpoints();

    app.Run();//7 start server
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "The application terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// Makes the auto-generated Program class visible to the test project (WebApplicationFactory<Program>).
public partial class Program;
