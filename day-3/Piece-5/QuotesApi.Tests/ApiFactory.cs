using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace QuotesApi.Tests;

/// <summary>
/// Boots the REAL app in memory with a throwaway SQLite file and a throwaway signing key.
/// Settings go in via environment variables because Program.cs reads configuration eagerly.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private const string Issuer = "QuotesApi";          // same as appsettings.json
    private const string Audience = "QuotesApiClient";  // same as appsettings.json

    private readonly byte[] _signingKey = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"quotes-tests-{Guid.NewGuid():N}.db");

    public ApiFactory()
    {
        Environment.SetEnvironmentVariable("Jwt__SigningKey", Convert.ToBase64String(_signingKey));
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", $"Data Source={_dbPath}");
        // Local-JWT only: no Entra needed to test our own policies.
        Environment.SetEnvironmentVariable("Entra__TenantId", "");
        Environment.SetEnvironmentVariable("Entra__ClientId", "");
    }

    /// <summary>Mints a valid local token with exactly the claims given, so each test controls the caller's permissions.</summary>
    public string CreateToken(Guid userId, params string[] permissions) =>
        Mint(userId, permissions, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10));

    /// <summary>A correctly signed token whose lifetime ended 5 minutes ago (the API uses ClockSkew = 0).</summary>
    public string CreateExpiredToken(Guid userId, params string[] permissions) =>
        Mint(userId, permissions, DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(-5));

    private string Mint(Guid userId, string[] permissions, DateTime notBefore, DateTime expires)
    {
        var claims = new List<Claim> { new("sub", userId.ToString()) };
        claims.AddRange(permissions.Select(p => new Claim("scope", p)));

        var jwt = new JwtSecurityToken(
            Issuer,
            Audience,
            claims,
            notBefore: notBefore,
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(_signingKey),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(_dbPath); } catch (IOException) { /* best effort */ }
        }
    }
}

/// <summary>
/// ONE app instance shared by every test class. Needed because ApiFactory passes its settings
/// through process-wide environment variables, so two factories running in parallel would clash.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
