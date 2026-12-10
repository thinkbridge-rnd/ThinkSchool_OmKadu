using FluentAssertions;
using Microsoft.Extensions.Configuration;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class EntraSettingsTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("tenant", "")]
    [InlineData("", "client")]
    [InlineData("  ", "client")]
    public void FromConfiguration_WhenTenantOrClientIsMissing_ReturnsNullSoLocalJwtStillWorks(
        string? tenant, string? client)
    {
        var settings = EntraSettings.FromConfiguration(
            Config(("Entra:TenantId", tenant), ("Entra:ClientId", client)));

        settings.Should().BeNull();
    }

    [Fact]
    public void FromConfiguration_WithOnlyTenantAndClient_UsesDefaultsForAudienceAndScope()
    {
        var settings = EntraSettings.FromConfiguration(
            Config(("Entra:TenantId", "t1"), ("Entra:ClientId", "c1")))!;

        settings.ValidAudiences.Should().Equal("c1", "api://c1");
        settings.RequiredScope.Should().Be("access_as_user");
    }

    [Fact]
    public void FromConfiguration_WithExtraAudienceAndScope_AddsAndUsesThem()
    {
        var settings = EntraSettings.FromConfiguration(Config(
            ("Entra:TenantId", "t1"), ("Entra:ClientId", "c1"),
            ("Entra:Audience", "api://custom"), ("Entra:RequiredScope", "quotes.use")))!;

        settings.ValidAudiences.Should().Equal("c1", "api://c1", "api://custom");
        settings.RequiredScope.Should().Be("quotes.use");
    }

    [Fact]
    public void FromConfiguration_WhenConfiguredAudienceDuplicatesADefault_DoesNotAddItTwice()
    {
        var settings = EntraSettings.FromConfiguration(Config(
            ("Entra:TenantId", "t1"), ("Entra:ClientId", "c1"), ("Entra:Audience", "api://c1")))!;

        settings.ValidAudiences.Should().Equal("c1", "api://c1");
    }

    [Fact]
    public void AuthorityAndIssuers_AreBuiltFromTheTenant_AcceptingV1AndV2Tokens()
    {
        var settings = EntraSettings.FromConfiguration(
            Config(("Entra:TenantId", "t1"), ("Entra:ClientId", "c1")))!;

        settings.Authority.Should().Be("https://login.microsoftonline.com/t1/v2.0");
        settings.ValidIssuers.Should().Equal(
            "https://login.microsoftonline.com/t1/v2.0",
            "https://sts.windows.net/t1/");
    }
}
