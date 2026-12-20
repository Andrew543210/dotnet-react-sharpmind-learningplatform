using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class PageTests(ApiFixture f) : IClassFixture<ApiFixture>, IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"sharpmind-web-{Guid.NewGuid():N}")).FullName;

    public void Dispose() => Directory.Delete(root, true);

    private async Task<HttpClient> Site()
    {
        Directory.CreateDirectory(Path.Combine(root, "assets"));
        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), """
            <html>
              <head>
                <meta name="description" content="Built page" />
                <title>Built page</title>
              </head>
              <body></body>
            </html>
            """);
        await File.WriteAllTextAsync(Path.Combine(root, "assets", "app-1a2b.js"), "console.log(1)");
        return f.WithWebHostBuilder(b => b.UseWebRoot(root)).CreateClient();
    }

    [Fact]
    public async Task ThePageIsRevalidatedWhileHashedAssetsAreCachedForever()
    {
        using var client = await Site();
        foreach (var page in new[] { "/", "/my-learning" })
            Assert.True((await client.GetAsync(page)).Headers.CacheControl?.NoCache);
        Assert.Equal("public, max-age=31536000, immutable", (await client.GetAsync("/assets/app-1a2b.js")).Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task ACourseIsDescribedToSearchEnginesAndLinkPreviews()
    {
        var id = await f.AddCourse(new Course { Slug = "described", Title = "C# <b> & \"async\"", Description = "Опис </script> курсу", MentorId = f.MentorId, IsPublished = true });
        using var client = await Site();

        var page = await client.GetAsync($"/courses/{id}");
        var html = await page.Content.ReadAsStringAsync();

        Assert.Equal($"<http://localhost/courses/{id}>; rel=\"canonical\"", Assert.Single(page.Headers.GetValues("Link")));
        Assert.Contains("<title>C# &lt;b&gt; &amp; &quot;async&quot; · SharpMind</title>", html);
        Assert.Contains("<meta name=\"description\" content=\"Опис &lt;/script&gt; курсу\" />", html);
        Assert.Contains("<meta property=\"og:image\" content=\"http://localhost/share.png\" />", html);
        Assert.DoesNotContain("Built page", html);
        var data = html.Split("<script type=\"application/ld+json\">")[1].Split("</script>")[0];
        using var course = JsonDocument.Parse(data);
        Assert.Equal(("Course", "Опис </script> курсу"), (course.RootElement.GetProperty("@type").GetString(), course.RootElement.GetProperty("description").GetString()));
    }

    [Fact]
    public async Task EveryAnswerCarriesTheBrowserPolicy()
    {
        using var client = await Site();
        foreach (var address in new[] { "/", "/api/courses" })
        {
            var headers = (await client.GetAsync(address)).Headers;
            var policy = string.Join("; ", headers.GetValues("Content-Security-Policy"));
            Assert.Contains("default-src 'self'", policy);
            Assert.Contains("frame-ancestors 'none'", policy);
            Assert.DoesNotContain("unsafe-inline", policy);
            Assert.Equal("nosniff", Assert.Single(headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("same-origin", Assert.Single(headers.GetValues("Cross-Origin-Opener-Policy")));
        }
        Assert.True((await client.GetAsync("/api/courses")).Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task AssetsAreCompressedAndAnswersOfTheApiAreNot()
    {
        using var client = await Site();
        client.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        Assert.Equal(["br"], (await client.GetAsync("/assets/app-1a2b.js")).Content.Headers.ContentEncoding);
        Assert.Empty((await client.GetAsync("/api/courses")).Content.Headers.ContentEncoding);
    }
}
