namespace QuotesApi.Auth;

public sealed record JwtSettings(
    string Issuer,
    string Audience,
    byte[] SigningKey,
    int AccessTokenSeconds)
{
    public static JwtSettings FromConfiguration(IConfiguration configuration)
    {
        var issuer = configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException(
                "Configuration value 'Jwt:Issuer' is required.");
        var audience = configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException(
                "Configuration value 'Jwt:Audience' is required.");
        var encodedSigningKey = configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException(
                "Configuration value 'Jwt:SigningKey' is required. Set it in User Secrets or an environment variable.");

        byte[] signingKey;
        try
        {
            signingKey = Convert.FromBase64String(encodedSigningKey);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "Configuration value 'Jwt:SigningKey' must be a Base64-encoded 256-bit key.",
                exception);
        }

        if (signingKey.Length != 32)
        {
            throw new InvalidOperationException(
                "Configuration value 'Jwt:SigningKey' must decode to exactly 32 bytes (256 bits).");
        }

        var accessTokenSeconds =
            configuration.GetValue<int?>("Jwt:AccessTokenSeconds") ?? 900;
        if (accessTokenSeconds <= 0)
        {
            throw new InvalidOperationException(
                "Configuration value 'Jwt:AccessTokenSeconds' must be greater than zero.");
        }

        return new JwtSettings(issuer, audience, signingKey, accessTokenSeconds);
    }
}
