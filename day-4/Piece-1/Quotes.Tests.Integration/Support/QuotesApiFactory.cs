using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Data;
using QuotesApi.Services;

namespace Quotes.Tests.Integration.Support;

/// <summary>
/// Boots the REAL app in memory. Exactly two things are replaced:
///   1. the database  -> a private database on the shared SQL Server test container
///   2. IClock        -> a FakeClock the test can read and advance
/// Everything else (routing, middleware, auth schemes, policies, services, and the app's own
/// migrations-on-startup) is the real thing. One factory per test = one fresh database per test.
/// </summary>
public sealed class QuotesApiFactory : WebApplicationFactory<Program>
{
    private const string Issuer = "QuotesApi";          // same as appsettings.json
    private const string Audience = "QuotesApiClient";  // same as appsettings.json

    private readonly byte[] _signingKey = RandomNumberGenerator.GetBytes(32);

    /// <summary>
    /// Starts at the real "now" (whole seconds, never in the future). JWT lifetime validation inside
    /// the framework still uses the real system clock, so a fake clock far from real time would make
    /// every freshly issued access token look not-yet-valid or already expired.
    /// </summary>
    public FakeClock Clock { get; } = new(
        new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero));

    public QuotesApiFactory(string connectionString) => ConnectionString = connectionString;

    /// <summary>Points at this factory's own database (it is created by the app's migrations on first start).</summary>
    public string ConnectionString { get; }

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
            // object that still holds the original connection-string configuration.
            foreach (var descriptor in services
                         .Where(d => d.ServiceType.IsGenericType
                                     && d.ServiceType.GenericTypeArguments.Contains(typeof(QuotesDbContext)))
                         .ToList())
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<QuotesDbContext>(options => options.UseSqlServer(ConnectionString));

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

    /// <summary>Runs a SQL query that returns ONE text column and returns its values (for schema checks).</summary>
    public async Task<List<string>> QueryStringsAsync(string sql)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();
        return await db.Database.SqlQueryRaw<string>(sql).ToListAsync();
    }

}
