using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using SharpMind.Api.Infrastructure;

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

    [Fact]
    public async Task ThePageIsRevalidatedWhileHashedAssetsAreCachedForever()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"sharpmind-web-{Guid.NewGuid():N}")).FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "assets"));
            await File.WriteAllTextAsync(Path.Combine(root, "index.html"), "<!doctype html><title>SharpMind</title>");
            await File.WriteAllTextAsync(Path.Combine(root, "assets", "app-1a2b.js"), "console.log(1)");
            await using var site = f.WithWebHostBuilder(b => b.UseWebRoot(root));
            using var client = site.CreateClient();
            foreach (var page in new[] { "/", "/my-learning" })
                Assert.True((await client.GetAsync(page)).Headers.CacheControl?.NoCache);
            Assert.Equal("public, max-age=31536000, immutable", (await client.GetAsync("/assets/app-1a2b.js")).Headers.CacheControl?.ToString());
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("http://+:8080", null, "http://localhost:8080/api/health/ready")]
    [InlineData("https://+:8443;http://*:5080", null, "http://localhost:5080/api/health/ready")]
    [InlineData(null, "9000", "http://localhost:9000/api/health/ready")]
    [InlineData(null, null, "http://localhost:8080/api/health/ready")]
    public void TheContainerProbeCallsThePortTheServerListensOn(string? urls, string? ports, string expected) =>
        Assert.Equal(new Uri(expected), Health.ProbeAddress(urls, ports));
}
