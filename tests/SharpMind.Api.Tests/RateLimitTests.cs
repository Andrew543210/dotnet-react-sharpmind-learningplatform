using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

public sealed class RateLimitTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task ARejectedSignInSaysWhenTheWindowReopens()
    {
        await using var limited = f.WithWebHostBuilder(b => b.UseSetting("RateLimits:AuthPerFiveMinutes", "2"));
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        for (var i = 0; i < 2; i++) Assert.Equal(HttpStatusCode.Unauthorized, await f.Send(client, "/api/auth/login", new { email = "missing@test.invalid", password = "wrong-but-long-password" }).Status());
        var rejected = await f.Send(client, "/api/auth/login", new { email = "missing@test.invalid", password = "wrong-but-long-password" });
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        // The sign-in window is five minutes long, so a client told "60" would come back while it is still closed.
        Assert.InRange(rejected.Headers.RetryAfter?.Delta?.TotalSeconds ?? 0, 61, 300);
    }

    [Fact]
    public void ABudgetWithoutRequestsStopsTheStart()
    {
        using var closed = f.WithWebHostBuilder(b => b.UseSetting("RateLimits:RequestsPerMinute", "0"));
        Assert.Contains("RateLimits__RequestsPerMinute", Assert.Throws<InvalidOperationException>(() => closed.CreateClient()).Message);
    }

    [Fact]
    public void AddressesOfOneIpv6NetworkShareABudget()
    {
        Assert.Equal(RateLimits.Key(IPAddress.Parse("2001:db8:1:2::1")), RateLimits.Key(IPAddress.Parse("2001:db8:1:2:ffff::9")));
        Assert.NotEqual(RateLimits.Key(IPAddress.Parse("2001:db8:1:2::1")), RateLimits.Key(IPAddress.Parse("2001:db8:1:3::1")));
        Assert.Equal("192.0.2.7", RateLimits.Key(IPAddress.Parse("::ffff:192.0.2.7")));
        Assert.Equal("unknown", RateLimits.Key(null));
    }
}
