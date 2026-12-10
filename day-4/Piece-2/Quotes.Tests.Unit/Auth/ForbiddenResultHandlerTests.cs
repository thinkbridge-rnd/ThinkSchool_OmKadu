using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class ForbiddenResultHandlerTests
{
    private static readonly AuthorizationPolicy Policy =
        new AuthorizationPolicyBuilder().RequireAssertion(_ => true).Build();

    private static DefaultHttpContext NewContext()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        return context;
    }

    [Fact]
    public async Task WhenForbidden_Returns403WithAProblemDetailsBodyAndDoesNotCallNext()
    {
        var context = NewContext();
        var nextCalled = false;

        await new ForbiddenResultHandler().HandleAsync(
            _ => { nextCalled = true; return Task.CompletedTask; },
            context, Policy, PolicyAuthorizationResult.Forbid());

        context.Response.StatusCode.Should().Be(403);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        nextCalled.Should().BeFalse();

        context.Response.Body.Position = 0;
        var body = await JsonDocument.ParseAsync(context.Response.Body);
        body.RootElement.GetProperty("status").GetInt32().Should().Be(403);
        body.RootElement.GetProperty("title").GetString().Should().Be("Forbidden");
    }

    [Fact]
    public async Task WhenAuthorized_LetsTheRequestContinue()
    {
        var context = NewContext();
        var nextCalled = false;

        await new ForbiddenResultHandler().HandleAsync(
            _ => { nextCalled = true; return Task.CompletedTask; },
            context, Policy, PolicyAuthorizationResult.Success());

        nextCalled.Should().BeTrue();
    }
}
