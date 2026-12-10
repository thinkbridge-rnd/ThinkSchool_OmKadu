using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using QuotesApi.Auth;
using QuotesApi.Extensions;
using QuotesApi.Models;

namespace Quotes.Tests.Unit.Auth;

public class QuoteOwnerOrAdminHandlerTests
{
    private static ClaimsPrincipal User(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "test"));

    private static async Task<bool> IsAllowed(ClaimsPrincipal user, string? ownerId)
    {
        var requirement = new QuoteOwnerOrAdminRequirement();
        var quote = new Quote { Id = 1, OwnerId = ownerId };
        var context = new AuthorizationHandlerContext([requirement], user, quote);

        await new QuoteOwnerOrAdminHandler().HandleAsync(context);

        return context.HasSucceeded;
    }

    [Fact]
    public async Task TheOwner_IsAllowed() =>
        (await IsAllowed(User(new Claim("sub", "user-1")), "user-1")).Should().BeTrue();

    [Fact]
    public async Task TheOwner_IsMatchedIgnoringCase_BecauseEntraGuidsAreCaseVariable() =>
        (await IsAllowed(User(new Claim("oid", "ABC-DEF")), "abc-def")).Should().BeTrue();

    [Fact]
    public async Task AnotherUser_IsDenied() =>
        (await IsAllowed(User(new Claim("sub", "user-2")), "user-1")).Should().BeFalse();

    [Fact]
    public async Task AnAdmin_IsAllowedEvenWhenNotTheOwner() =>
        (await IsAllowed(
            User(new Claim("sub", "user-2"), new Claim(Permissions.ClaimType, Permissions.QuotesAdmin)),
            "user-1")).Should().BeTrue();

    [Fact]
    public async Task AQuoteWithNoOwner_CanOnlyBeDeletedByAnAdmin()
    {
        var regular = User(new Claim("sub", "user-1"));
        var admin = User(new Claim("sub", "user-1"), new Claim(Permissions.ClaimType, Permissions.QuotesAdmin));

        (await IsAllowed(regular, null)).Should().BeFalse();
        (await IsAllowed(admin, null)).Should().BeTrue();
    }

    [Fact]
    public async Task ACallerWithNoUserId_IsDenied() =>
        (await IsAllowed(User(), "user-1")).Should().BeFalse();
}

public class ClaimsPrincipalExtensionsTests
{
    private static ClaimsPrincipal User(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "test"));

    [Fact]
    public void GetUserId_PrefersTheEntraObjectIdOverTheLocalSubject() =>
        User(new Claim("sub", "local"), new Claim("oid", "entra")).GetUserId().Should().Be("entra");

    [Fact]
    public void GetUserId_FallsBackToSubject() =>
        User(new Claim("sub", "local")).GetUserId().Should().Be("local");

    [Fact]
    public void GetUserId_WithNeitherClaim_ReturnsNull() =>
        User().GetUserId().Should().BeNull();
}
