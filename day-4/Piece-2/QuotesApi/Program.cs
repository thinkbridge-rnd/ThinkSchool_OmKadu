
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Extensions;
using QuotesApi.Middleware;

var builder = WebApplication.CreateBuilder(args); //1 init. the app

// Local JWT + (optional) Entra ID, routed by a policy scheme
builder.Services.AddApiAuthentication(builder.Configuration);

// Register database and repository services
builder.Services.AddInfrastructure(builder.Configuration); //2 reg. SQLite and repo

var app = builder.Build(); //3 create app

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

// Makes the auto-generated Program class visible to the test project (WebApplicationFactory<Program>).
public partial class Program;
