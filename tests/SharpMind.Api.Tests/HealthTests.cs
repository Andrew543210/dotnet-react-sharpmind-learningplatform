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

    [Theory]
    [InlineData("http://+:8080", null, "http://localhost:8080/api/health/ready")]
    [InlineData("https://+:8443;http://*:5080", null, "http://localhost:5080/api/health/ready")]
    [InlineData("http://+", null, "http://localhost:80/api/health/ready")]
    [InlineData("http://[::]:8080/", null, "http://localhost:8080/api/health/ready")]
    [InlineData(null, "9000", "http://localhost:9000/api/health/ready")]
    [InlineData(null, null, "http://localhost:8080/api/health/ready")]
    public void TheContainerProbeCallsThePortTheServerListensOn(string? urls, string? ports, string expected) =>
        Assert.Equal(new Uri(expected), Health.ProbeAddress(urls, ports));

    [Theory]
    [InlineData(null, null)]
    [InlineData("*", null)]
    [InlineData("learn.example.com; www.example.com", "learn.example.com")]
    [InlineData("*;*.example.com", "health.example.com")]
    public async Task TheContainerProbeUsesANameTheServerAccepts(string? allowed, string? expected)
    {
        Assert.Equal(expected, Health.ProbeHost(allowed));
        if (allowed is null) return;
        await using var site = f.WithWebHostBuilder(b => b.UseSetting("AllowedHosts", allowed));
        using var client = site.CreateClient();
        client.DefaultRequestHeaders.Host = expected;
        Assert.Equal(HttpStatusCode.OK, await client.GetAsync("/api/health/ready").Status());
    }
}
