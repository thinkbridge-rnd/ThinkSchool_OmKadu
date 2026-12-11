using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;

namespace QuotesApi.Extensions;

public static class AuthenticationExtensions
{
    // The scheme that endpoints actually "see" as the default. It validates nothing itself;
    // it only decides which real scheme handles the request.
    public const string SmartScheme = "Smart";

    public static IServiceCollection AddApiAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtSettings = JwtSettings.FromConfiguration(configuration);
        var entra = EntraSettings.FromConfiguration(configuration);
        services.AddSingleton(jwtSettings);

        var auth = services.AddAuthentication(options =>
        {
            options.DefaultScheme = SmartScheme;
            options.DefaultChallengeScheme = SmartScheme;
        });

        // 1) Scheme for our own tokens (HS256, symmetric key) - unchanged from before.
        auth.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            // Keep raw claim names ("sub", "scope") instead of the legacy long URIs,
            // so policies and GetUserId() see the same names on both schemes.
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtSettings.Audience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(jwtSettings.SigningKey),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.Zero
            };
        });

        // 2) Scheme for Entra tokens (RS256, asymmetric). Only registered when configured.
        if (entra is not null)
        {
            auth.AddJwtBearer(EntraSettings.Scheme, options =>
            {
                // Authority => the handler downloads {Authority}/.well-known/openid-configuration
                // and the JWKS (public keys), caches them and rotates them automatically.
                options.Authority = entra.Authority;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = entra.ValidIssuers,
                    ValidateAudience = true,
                    ValidAudiences = entra.ValidAudiences,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ClockSkew = TimeSpan.FromMinutes(1) // Entra and our clock are not perfectly in sync
                };

                // Signature/issuer/audience say "this token is for our API". They do NOT say
                // "the user consented to this specific permission". That is the `scp` claim.
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        // Depending on claim mapping, `scp` may appear under either name.
                        var scopeClaim = context.Principal?.FindFirst("scp")
                            ?? context.Principal?.FindFirst(
                                "http://schemas.microsoft.com/identity/claims/scope");

                        var scopes = scopeClaim?.Value
                            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                            ?? [];

                        if (!scopes.Contains(entra.RequiredScope, StringComparer.Ordinal))
                        {
                            context.Fail($"Missing required scope '{entra.RequiredScope}'.");
                            return Task.CompletedTask;
                        }

                        // Translate Entra's vocabulary into OUR permissions, so policies never
                        // depend on the identity provider. The consented delegated scope
                        // grants read+write; the Entra app role "Quotes.Admin" grants admin.
                        if (context.Principal?.Identity is ClaimsIdentity identity)
                        {
                            identity.AddClaim(new Claim(Permissions.ClaimType, Permissions.QuotesRead));
                            identity.AddClaim(new Claim(Permissions.ClaimType, Permissions.QuotesWrite));

                            if (identity.HasClaim("roles", "Quotes.Admin"))
                            {
                                identity.AddClaim(new Claim(Permissions.ClaimType, Permissions.QuotesAdmin));
                            }
                        }

                        return Task.CompletedTask;
                    }
                };
            });
        }

        // 3) The router.
        auth.AddPolicyScheme(SmartScheme, SmartScheme, options => //scheme that choses either JWT or Entra
        {
            options.ForwardDefaultSelector = context =>
            {
                var header = context.Request.Headers.Authorization.ToString();
                if (entra is not null //got the entra ID
                    && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    var token = header["Bearer ".Length..].Trim();
                    var handler = new JsonWebTokenHandler();

                    // CanReadToken + ReadJsonWebToken only DECODE; nothing is trusted here.
                    if (handler.CanReadToken(token)
                        && entra.ValidIssuers.Contains(handler.ReadJsonWebToken(token).Issuer))
                    {
                        return EntraSettings.Scheme;
                    }
                }

                // Default: local JWT. Anything unknown/garbage fails validation there -> 401.
                return JwtBearerDefaults.AuthenticationScheme;
            };
        });

        services.AddApiAuthorization();
        return services;
    }
}
