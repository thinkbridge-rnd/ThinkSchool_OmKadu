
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

// Create database automatically if it doesn't exist
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<QuotesDbContext>();

    db.Database.EnsureCreated(); //5 create tables if not
    // EnsureCreated does not add tables to an existing SQLite database.
    // SQLite has no "ADD COLUMN IF NOT EXISTS", so check the schema first.
    var hasOwnerId = db.Database
        .SqlQueryRaw<int>(
            """
            SELECT COUNT(*) AS "Value" FROM pragma_table_info('Quotes') WHERE name = 'OwnerId'
            """)
        .AsEnumerable()
        .First() > 0;
    if (!hasOwnerId)
    {
        db.Database.ExecuteSqlRaw("""ALTER TABLE "Quotes" ADD COLUMN "OwnerId" TEXT NULL;""");
    }
    db.Database.ExecuteSqlRaw(
        """
        CREATE TABLE IF NOT EXISTS "Users" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY,
            "Email" TEXT COLLATE NOCASE NOT NULL,
            "PasswordHash" TEXT NOT NULL
        );
        """);
    db.Database.ExecuteSqlRaw(
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email"
        ON "Users" ("Email");
        """);
    db.Database.ExecuteSqlRaw(
        """
        CREATE TABLE IF NOT EXISTS "RefreshTokens" (
            "Token" TEXT NOT NULL CONSTRAINT "PK_RefreshTokens" PRIMARY KEY,
            "UserId" TEXT NOT NULL,
            "ExpiresAt" INTEGER NOT NULL,
            "RevokedAt" TEXT NULL,
            "ReplacedByToken" TEXT NULL,
            "FamilyId" TEXT NOT NULL,
            CONSTRAINT "FK_RefreshTokens_Users_UserId"
                FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
        );
        """);
    db.Database.ExecuteSqlRaw(
        """
        CREATE INDEX IF NOT EXISTS "IX_RefreshTokens_UserId"
        ON "RefreshTokens" ("UserId");
        """);
    db.Database.ExecuteSqlRaw(
        """
        CREATE INDEX IF NOT EXISTS "IX_RefreshTokens_FamilyId"
        ON "RefreshTokens" ("FamilyId");
        """);
}

app.UseAuthentication(); //both are inbuilt middleware extension methods
app.UseAuthorization();

// Register API endpoints
app.MapQuoteEndpoints(); //6 reg. endpoints
app.MapAuthEndpoints();

app.Run();//7 start server

// Makes the auto-generated Program class visible to the test project (WebApplicationFactory<Program>).
public partial class Program;
