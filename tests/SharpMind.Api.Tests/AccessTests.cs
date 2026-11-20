using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace SharpMind.Api.Tests;

public sealed class AccessTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task OnlyTheListedEndpointsArePublic()
    {
        Assert.NotNull(await f.Services.GetRequiredService<IAuthorizationPolicyProvider>().GetFallbackPolicyAsync());
        var endpoints = f.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        var open = endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"]).Select(m => $"{m} {e.RoutePattern.RawText}"))
            .Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[]
        {
            "ANY /api/{**path}", "GET {*path:nonfile}", "HEAD {*path:nonfile}",
            "GET /api/health/ready", "GET api/auth/csrf", "GET api/auth/me", "GET api/certificates/{id:guid}", "GET api/courses", "GET api/courses/{id:int}", "GET api/courses/rules",
            "POST api/auth/login", "POST api/auth/register"
        }.Order(StringComparer.Ordinal), open);
    }
}
