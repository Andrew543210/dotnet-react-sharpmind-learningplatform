using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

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

    [Fact]
    public void OutsideDevelopmentTheServerRefusesToStartWithoutAMediaFolder()
    {
        var keys = Path.Combine(Path.GetTempPath(), $"sharpmind-keys-{Guid.NewGuid():N}");
        try
        {
            using var staging = f.WithWebHostBuilder(b => b.UseEnvironment("Staging").UseSetting("DataProtection:KeyPath", keys).UseSetting("Media:RootPath", ""));
            var error = Assert.Throws<OptionsValidationException>(() => staging.CreateClient());
            Assert.Contains("Media__RootPath", error.Message);
        }
        finally { if (Directory.Exists(keys)) Directory.Delete(keys, true); }
    }
}
