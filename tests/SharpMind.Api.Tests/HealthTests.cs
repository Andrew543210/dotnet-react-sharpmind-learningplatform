using System.Net;

namespace SharpMind.Api.Tests;

public sealed class HealthTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task ADatabaseWithoutMigrationsIsNotReady()
    {
        using var client = f.CreateClient();
        Assert.Equal(HttpStatusCode.OK, await client.GetAsync("/api/health/ready").Status());
        var empty = await f.EmptyDatabase();
        await using var unmigrated = f.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Database", empty));
        var response = await unmigrated.CreateClient().GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("--migrate", (await response.Json()).Text("title"));
    }
}
