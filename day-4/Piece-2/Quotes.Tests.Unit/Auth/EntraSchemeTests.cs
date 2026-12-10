using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Extensions;

namespace Quotes.Tests.Unit.Auth;

/// <summary>
/// The Entra scheme can't be exercised end-to-end (it needs a real Entra tenant to download signing keys),
/// so these tests wire up the real registration code and drive the two pieces of logic we wrote ourselves:
/// the scope check / permission mapping, and the router that picks local-JWT vs Entra.
/// </summary>
public class EntraSchemeTests
{
    private const string Tenant = "tenant-1";
    private static readonly string LocalKey = Convert.ToBase64String(new byte[32]);

    private static ServiceProvider Build(bool withEntra)
    {
        var values = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "QuotesApi",
            ["Jwt:Audience"] = "QuotesApiClient",
            ["Jwt:SigningKey"] = LocalKey
        };
        if (withEntra)
        {
            values["Entra:TenantId"] = Tenant;
            values["Entra:ClientId"] = "client-1";
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApiAuthentication(configuration);
        return services.BuildServiceProvider();
    }

    private static async Task<TokenValidatedContext> Validate(ServiceProvider provider, params Claim[] claims)
    {
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(EntraSettings.Scheme);
        var scheme = new AuthenticationScheme(EntraSettings.Scheme, null, typeof(JwtBearerHandler));
        var context = new TokenValidatedContext(new DefaultHttpContext(), scheme, options)
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
        };

        await options.Events.TokenValidated(context);
        return context;
    }

    private static string[] Permissions(TokenValidatedContext context) =>
        context.Principal!.FindAll(QuotesApi.Auth.Permissions.ClaimType).Select(c => c.Value).ToArray();

    [Fact]
    public async Task WithTheRequiredScope_GrantsReadAndWriteButNotAdmin()
    {
        var context = await Validate(Build(true), new Claim("scp", "access_as_user"));

        context.Result.Should().BeNull("a null result means validation continues and succeeds");
        Permissions(context).Should().BeEquivalentTo("quotes.read", "quotes.write");
    }

    [Fact]
    public async Task WithTheScopeAmongSeveral_StillGrantsAccess()
    {
        var context = await Validate(Build(true), new Claim("scp", "openid access_as_user profile"));

        context.Result.Should().BeNull();
        Permissions(context).Should().Contain("quotes.write");
    }

    [Fact]
    public async Task WithTheScopeUnderTheLongClaimName_GrantsAccess()
    {
        var context = await Validate(
            Build(true),
            new Claim("http://schemas.microsoft.com/identity/claims/scope", "access_as_user"));

        context.Result.Should().BeNull();
    }

    [Fact]
    public async Task WithTheQuotesAdminRole_AlsoGrantsAdmin()
    {
        var context = await Validate(
            Build(true), new Claim("scp", "access_as_user"), new Claim("roles", "Quotes.Admin"));

        Permissions(context).Should().BeEquivalentTo("quotes.read", "quotes.write", "quotes.admin");
    }

    [Theory]
    [InlineData("other_scope")]
    [InlineData("access_as_user_extra")]   // a prefix/substring match must not be enough
    [InlineData("ACCESS_AS_USER")]         // scopes are case-sensitive
    public async Task WithoutTheRequiredScope_FailsAndGrantsNothing(string scope)
    {
        var context = await Validate(Build(true), new Claim("scp", scope));

        context.Result!.Failure!.Message.Should().Contain("access_as_user");
        Permissions(context).Should().BeEmpty();
    }

    [Fact]
    public async Task WithNoScopeClaimAtAll_Fails()
    {
        var context = await Validate(Build(true));

        context.Result!.Failure.Should().NotBeNull();
        Permissions(context).Should().BeEmpty();
    }

    // ---- the router ------------------------------------------------------------------

    private static string RouteFor(ServiceProvider provider, string? authorizationHeader)
    {
        var options = provider.GetRequiredService<IOptionsMonitor<PolicySchemeOptions>>()
            .Get(AuthenticationExtensions.SmartScheme);
        var context = new DefaultHttpContext();
        if (authorizationHeader is not null)
        {
            context.Request.Headers.Authorization = authorizationHeader;
        }

        return options.ForwardDefaultSelector!(context)!;
    }

    private static string TokenIssuedBy(string issuer) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(new byte[32]), SecurityAlgorithms.HmacSha256)
        });

    [Theory]
    [InlineData($"https://login.microsoftonline.com/{Tenant}/v2.0")]
    [InlineData($"https://sts.windows.net/{Tenant}/")]
    public void Router_SendsATokenFromTheConfiguredEntraTenantToTheEntraScheme(string issuer)
    {
        RouteFor(Build(true), "Bearer " + TokenIssuedBy(issuer))
            .Should().Be(EntraSettings.Scheme);
    }

    [Fact]
    public void Router_SendsTheBearerPrefixCaseInsensitively()
    {
        RouteFor(Build(true), "bearer " + TokenIssuedBy($"https://sts.windows.net/{Tenant}/"))
            .Should().Be(EntraSettings.Scheme);
    }

    [Fact]
    public void Router_SendsATokenFromAnyOtherIssuerToTheLocalScheme()
    {
        RouteFor(Build(true), "Bearer " + TokenIssuedBy("QuotesApi"))
            .Should().Be(JwtBearerDefaults.AuthenticationScheme);
    }

    [Fact]
    public void Router_SendsATokenFromAnotherTenantToTheLocalScheme_WhereItFailsValidation()
    {
        RouteFor(Build(true), "Bearer " + TokenIssuedBy("https://sts.windows.net/someone-else/"))
            .Should().Be(JwtBearerDefaults.AuthenticationScheme);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer not-a-jwt")]
    [InlineData("Basic dXNlcjpwYXNz")]
    public void Router_SendsMissingOrUnreadableCredentialsToTheLocalScheme(string? header)
    {
        RouteFor(Build(true), header).Should().Be(JwtBearerDefaults.AuthenticationScheme);
    }

    [Fact]
    public void Router_WhenEntraIsNotConfigured_AlwaysUsesTheLocalScheme()
    {
        RouteFor(Build(false), "Bearer " + TokenIssuedBy($"https://sts.windows.net/{Tenant}/"))
            .Should().Be(JwtBearerDefaults.AuthenticationScheme);
    }

    [Fact]
    public async Task WhenEntraIsNotConfigured_TheEntraSchemeIsNotRegistered()
    {
        var schemes = Build(false).GetRequiredService<IAuthenticationSchemeProvider>();

        (await schemes.GetSchemeAsync(EntraSettings.Scheme)).Should().BeNull();
    }
}
