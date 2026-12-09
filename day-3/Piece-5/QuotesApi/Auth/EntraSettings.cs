namespace QuotesApi.Auth;

/// <summary>
/// Entra ID (Azure AD) settings. All values are public identifiers, not secrets:
/// the API only VERIFIES tokens against Entra's public signing keys, it never
/// holds a client secret.
/// </summary>
public sealed record EntraSettings(
    string TenantId,
    string ClientId,
    IReadOnlyList<string> ValidAudiences,
    string RequiredScope)
{
    public const string Scheme = "EntraBearer";

    // v2.0 endpoint: tokens issued with accessTokenAcceptedVersion = 2
    public string Authority => $"https://login.microsoftonline.com/{TenantId}/v2.0";

    // Entra can stamp either of these as `iss`, depending on the token version
    // configured on the app registration (v1 -> sts.windows.net, v2 -> login.microsoftonline.com).
    public IReadOnlyList<string> ValidIssuers =>
    [
        Authority,
        $"https://sts.windows.net/{TenantId}/"
    ];

    /// <summary>Returns null when Entra is not configured, so the API still runs with local JWT only.</summary>
    public static EntraSettings? FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("Entra");
        var tenantId = section["TenantId"];
        var clientId = section["ClientId"];

        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId))
        {
            return null;
        }

        // The "audience" is whatever the token's `aud` claim holds:
        //  - v2 tokens:  the client id GUID
        //  - v1 tokens:  the Application ID URI (api://{clientId} by default)
        var audiences = new List<string> { clientId, $"api://{clientId}" };
        var configured = section["Audience"];
        if (!string.IsNullOrWhiteSpace(configured) && !audiences.Contains(configured))
        {
            audiences.Add(configured);
        }

        var requiredScope = section["RequiredScope"];
        if (string.IsNullOrWhiteSpace(requiredScope))
        {
            requiredScope = "access_as_user";
        }

        return new EntraSettings(tenantId, clientId, audiences, requiredScope);
    }
}
