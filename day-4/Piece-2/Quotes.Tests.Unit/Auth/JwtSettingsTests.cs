using FluentAssertions;
using Microsoft.Extensions.Configuration;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class JwtSettingsTests
{
    private static readonly string ValidKey = Convert.ToBase64String(new byte[32]);

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    private static (string, string?)[] Valid() =>
    [
        ("Jwt:Issuer", "issuer"),
        ("Jwt:Audience", "audience"),
        ("Jwt:SigningKey", ValidKey)
    ];

    [Fact]
    public void FromConfiguration_WithValidValues_ReturnsThemAndDefaultsLifetimeTo900Seconds()
    {
        var settings = JwtSettings.FromConfiguration(Config(Valid()));

        settings.Issuer.Should().Be("issuer");
        settings.Audience.Should().Be("audience");
        settings.SigningKey.Should().HaveCount(32);
        settings.AccessTokenSeconds.Should().Be(900);
    }

    [Fact]
    public void FromConfiguration_WithConfiguredLifetime_UsesIt()
    {
        var settings = JwtSettings.FromConfiguration(
            Config(Valid().Append(("Jwt:AccessTokenSeconds", "60")).ToArray()));

        settings.AccessTokenSeconds.Should().Be(60);
    }

    [Theory]
    [InlineData("Jwt:Issuer")]
    [InlineData("Jwt:Audience")]
    [InlineData("Jwt:SigningKey")]
    public void FromConfiguration_WhenARequiredValueIsMissing_ThrowsNamingTheKey(string missingKey)
    {
        var values = Valid().Where(v => v.Item1 != missingKey).ToArray();

        var act = () => JwtSettings.FromConfiguration(Config(values));

        act.Should().Throw<InvalidOperationException>().WithMessage($"*{missingKey}*");
    }

    [Fact]
    public void FromConfiguration_WhenTheKeyIsNotBase64_Throws()
    {
        var values = Valid().Where(v => v.Item1 != "Jwt:SigningKey")
            .Append(("Jwt:SigningKey", "not base64!!")).ToArray();

        var act = () => JwtSettings.FromConfiguration(Config(values));

        act.Should().Throw<InvalidOperationException>().WithMessage("*Base64*");
    }

    [Fact]
    public void FromConfiguration_WhenTheKeyIsNot256Bits_Throws()
    {
        var values = Valid().Where(v => v.Item1 != "Jwt:SigningKey")
            .Append(("Jwt:SigningKey", Convert.ToBase64String(new byte[16]))).ToArray();

        var act = () => JwtSettings.FromConfiguration(Config(values));

        act.Should().Throw<InvalidOperationException>().WithMessage("*32 bytes*");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    public void FromConfiguration_WhenLifetimeIsNotPositive_Throws(string seconds)
    {
        var act = () => JwtSettings.FromConfiguration(
            Config(Valid().Append(("Jwt:AccessTokenSeconds", seconds)).ToArray()));

        act.Should().Throw<InvalidOperationException>().WithMessage("*AccessTokenSeconds*");
    }
}
