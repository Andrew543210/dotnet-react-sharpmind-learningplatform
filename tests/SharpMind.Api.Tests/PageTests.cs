using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class PageTests(ApiFixture f) : IClassFixture<ApiFixture>, IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"sharpmind-web-{Guid.NewGuid():N}")).FullName;

    public void Dispose() => Directory.Delete(root, true);

    private async Task<HttpClient> Site() => (await Host()).CreateClient();

    private async Task<WebApplicationFactory<Program>> Host(params (string Name, string Value)[] settings)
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
        return f.WithWebHostBuilder(b =>
        {
            b.UseWebRoot(root);
            foreach (var (name, value) in settings) b.UseSetting(name, value);
        });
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
        Assert.False(page.Headers.Contains("X-Robots-Tag"));
        Assert.Contains("<title>C# &lt;b&gt; &amp; &quot;async&quot; · SharpMind</title>", html);
        Assert.Contains("<meta name=\"description\" content=\"Опис &lt;/script&gt; курсу\" />", html);
        Assert.Contains("<meta property=\"og:image\" content=\"http://localhost/share.png\" />", html);
        Assert.DoesNotContain("Built page", html);
        var data = html.Split("<script type=\"application/ld+json\">")[1].Split("</script>")[0];
        using var course = JsonDocument.Parse(data);
        Assert.Equal(("Course", "Опис </script> курсу"), (course.RootElement.GetProperty("@type").GetString(), course.RootElement.GetProperty("description").GetString()));
    }

    [Fact]
    public async Task PagesThatAreNotForEverybodyStayOutOfSearch()
    {
        var draft = await f.AddCourse(new Course { Slug = "draft-page", Title = "Чернетка", MentorId = f.MentorId });
        using var client = await Site();
        foreach (var address in new[] { "/my-learning", $"/certificates/{Guid.NewGuid()}", $"/courses/{draft}", "/courses/999999", "/api/courses" })
        {
            var answer = await client.GetAsync(address);
            Assert.Equal("noindex", Assert.Single(answer.Headers.GetValues("X-Robots-Tag")));
            Assert.DoesNotContain("Чернетка", await answer.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task TheSitemapListsThePublicPages()
    {
        var draft = await f.AddCourse(new Course { Slug = "draft-map", Title = "Чернетка", MentorId = f.MentorId });
        using var client = await Site();

        Assert.Contains("Sitemap: http://localhost/sitemap.xml", await client.GetStringAsync("/robots.txt"));
        var map = await client.GetStringAsync("/sitemap.xml");

        foreach (var address in new[] { "/", "/about", $"/courses/{f.CourseId}" }) Assert.Contains($"<loc>http://localhost{address}</loc>", map);
        Assert.DoesNotContain($"/courses/{draft}<", map);
    }

    [Fact]
    public async Task AMissingFileIsNotFoundForAVisitorToo()
    {
        using var client = await Site();
        foreach (var address in new[] { "/assets/app-of-an-old-release.js", "/apple-touch-icon.png" })
            Assert.Equal(HttpStatusCode.NotFound, await client.GetAsync(address).Status());
    }

    [Theory]
    [InlineData("172.28.0.2", "https")]
    [InlineData("172.28.0.3", "http")]
    public async Task OnlyTheTrustedProxySaysHowAVisitorIsConnected(string sender, string scheme)
    {
        await using var site = await Host(("ReverseProxy:Address", "172.28.0.2"));
        var answer = await site.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(sender);
            context.Request.Method = HttpMethods.Get;
            context.Request.Scheme = "http";
            context.Request.Host = new HostString("localhost");
            context.Request.Path = "/about";
            context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        });
        Assert.Equal($"<{scheme}://localhost/about>; rel=\"canonical\"", answer.Response.Headers.Link.ToString());
    }

    [Fact]
    public async Task OutsideDevelopmentTheSiteInsistsOnHttps()
    {
        await using var site = await Host(("environment", "Production"), ("DataProtection:KeyPath", Path.Combine(root, "keys")), ("HTTPS_PORT", "443"));
        using var plain = site.CreateClient(new() { BaseAddress = new Uri("http://learn.example.com"), AllowAutoRedirect = false });
        using var secure = site.CreateClient(new() { BaseAddress = new Uri("https://learn.example.com"), AllowAutoRedirect = false });

        Assert.Equal("https://learn.example.com/about", (await plain.GetAsync("/about")).Headers.Location?.ToString());
        Assert.Equal(HttpStatusCode.OK, await plain.GetAsync("/api/health/ready").Status());
        var token = await secure.GetAsync("/api/auth/csrf");
        Assert.Equal("max-age=31536000", Assert.Single(token.Headers.GetValues("Strict-Transport-Security")));
        var signedIn = await f.SignIn(secure, "student");
        var cookies = token.Headers.GetValues("Set-Cookie").Concat(signedIn.Headers.GetValues("Set-Cookie")).ToList();
        foreach (var name in new[] { "__Host-SharpMind.Csrf=", "__Host-SharpMind.Session=" })
        {
            var cookie = Assert.Single(cookies, c => c.StartsWith(name, StringComparison.Ordinal));
            foreach (var part in new[] { "; path=/;", "; secure", "; httponly" }) Assert.Contains(part, cookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        }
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
