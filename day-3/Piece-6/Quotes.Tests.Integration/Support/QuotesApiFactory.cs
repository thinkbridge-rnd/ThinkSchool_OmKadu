using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Data;
using QuotesApi.Services;

namespace Quotes.Tests.Integration.Support;

/// <summary>
/// Boots the REAL app in memory. Exactly two things are replaced:
///   1. the database  -> a private in-memory SQLite database owned by this factory
///   2. IClock        -> a FakeClock the test can read and advance
/// Everything else (routing, middleware, auth schemes, policies, services) is the real thing.
/// One factory per test = one fresh, empty database per test.
/// </summary>
public sealed class QuotesApiFactory : WebApplicationFactory<Program>
{
    private const string Issuer = "QuotesApi";          // same as appsettings.json
    private const string Audience = "QuotesApiClient";  // same as appsettings.json

    private readonly byte[] _signingKey = RandomNumberGenerator.GetBytes(32);

    // An in-memory SQLite database lives exactly as long as its connection stays open.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    /// <summary>
    /// Starts at the real "now" (whole seconds, never in the future). JWT lifetime validation inside
    /// the framework still uses the real system clock, so a fake clock far from real time would make
    /// every freshly issued access token look not-yet-valid or already expired.
    /// </summary>
    public FakeClock Clock { get; } = new(
        new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero));

    public QuotesApiFactory() => _connection.Open();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" (not "Development") so developer user-secrets never leak into a test run.
        builder.UseEnvironment("Testing");

        // UseSetting is scoped to THIS factory (unlike environment variables), so factories can
        // run in parallel without overwriting each other's signing key.
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(_signingKey));
        builder.UseSetting("Entra:TenantId", "");
        builder.UseSetting("Entra:ClientId", "");

        builder.ConfigureServices(services =>
        {
            // Remove EVERY registration that carries the QuotesDbContext type argument:
            // DbContextOptions<QuotesDbContext> AND (EF Core 9+) the separate options-configuration
            // object that still holds the original UseSqlite(file) call.
            foreach (var descriptor in services
                         .Where(d => d.ServiceType.IsGenericType
                                     && d.ServiceType.GenericTypeArguments.Contains(typeof(QuotesDbContext)))
                         .ToList())
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<QuotesDbContext>(options => options.UseSqlite(_connection));

            foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IClock)).ToList())
            {
                services.Remove(descriptor);
            }

            services.AddSingleton<IClock>(Clock);
        });
    }

    // ---------- helpers every test uses ----------

    /// <summary>A client with no credentials.</summary>
    public HttpClient CreateAnonymousClient() => CreateClient();

    /// <summary>A client carrying a valid local token with exactly the permissions given.</summary>
    public HttpClient CreateClientFor(Guid userId, params string[] permissions)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(userId, permissions));
        return client;
    }

    /// <summary>Mints a valid local token with exactly the claims given, so a test controls the caller's permissions.</summary>
    public string CreateToken(Guid userId, params string[] permissions) =>
        Mint(userId, permissions, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10));

    /// <summary>A correctly signed token whose lifetime ended 5 minutes ago.</summary>
    public string CreateExpiredToken(Guid userId, params string[] permissions) =>
        Mint(userId, permissions, DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(-5));

    private string Mint(Guid userId, string[] permissions, DateTime notBefore, DateTime expires)
    {
        var claims = new List<Claim> { new("sub", userId.ToString()) };
        claims.AddRange(permissions.Select(p => new Claim("scope", p)));

        var jwt = new JwtSecurityToken(
            Issuer, Audience, claims, notBefore, expires,
            new SigningCredentials(new SymmetricSecurityKey(_signingKey), SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    /// <summary>
    /// Pre-creates the OLD quotes table (no OwnerId column) plus one legacy row, as an old database
    /// would look. Must be called BEFORE the first client/service is requested, because the app
    /// upgrades the schema while it starts.
    /// </summary>
    public void UseLegacyQuotesSchema()
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE "Quotes" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Quotes" PRIMARY KEY AUTOINCREMENT,
                "Author" TEXT NOT NULL,
                "Text" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL
            );
            INSERT INTO "Quotes" ("Author", "Text", "CreatedAt") VALUES ('Legacy', 'old quote text', '2026-01-01 00:00:00');
            """;
        command.ExecuteNonQuery();
    }

    /// <summary>Reads column names of a table straight from SQLite's own catalog.</summary>
    public async Task<List<string>> ColumnsOfAsync(string table)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();
        return await db.Database
            .SqlQueryRaw<string>($"SELECT name AS \"Value\" FROM pragma_table_info('{table}')")
            .ToListAsync();
    }

    /// <summary>Lists names of all tables or indexes of the given sqlite_master type.</summary>
    public async Task<List<string>> SchemaObjectsAsync(string type)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();
        return await db.Database
            .SqlQueryRaw<string>($"SELECT name AS \"Value\" FROM sqlite_master WHERE type = '{type}'")
            .ToListAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose(); // the in-memory database vanishes here
        }
    }
}
