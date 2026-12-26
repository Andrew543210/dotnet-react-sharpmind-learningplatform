using System.Xml.Linq;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

public static class PageEndpoints
{
    private const string Schema = "https://schema.org";
    private const string Type = "@type";
    private static readonly string[] Reading = [HttpMethods.Get, HttpMethods.Head];
    private static readonly string[] FixedPages = ["/", "/about"];

    public static void MapPages(this WebApplication app)
    {
        var pages = app.MapGroup("").AllowAnonymous().ExcludeFromDescription();
        pages.MapMethods("/", Reading, Catalog);
        pages.MapMethods("/about", Reading, About);
        pages.MapMethods("/courses/{id:int}", Reading, CoursePage);
        pages.MapGet("/robots.txt", Robots);
        pages.MapGet("/sitemap.xml", Sitemap);
        // Every other page belongs to one person or needs an account.
        pages.MapFallback("/{*path:nonfile}", Hidden).WithMetadata(new HttpMethodMetadata(Reading));
        // Without it a missing file would match no endpoint, and the rule for those asks a visitor to sign in.
        pages.MapFallback("/{*path:file}", NotFound () => TypedResults.NotFound());
    }

    private static Task<Results<ContentHttpResult, NotFound>> Catalog(HttpContext context, PageTemplate template) => Show(context, template, new(
        "SharpMind — знання, які стають навичками",
        "Безкоштовні ІТ-курси українською: уроки, тести, практичні роботи з відгуком ментора та сертифікат, який можна перевірити.",
        Address(context, "/"),
        new() { ["@context"] = Schema, [Type] = "WebSite", ["name"] = "SharpMind", ["url"] = Address(context, "/"), ["inLanguage"] = "uk" }));

    private static Task<Results<ContentHttpResult, NotFound>> About(HttpContext context, PageTemplate template) => Show(context, template, new(
        "Як працює SharpMind",
        "Шлях від заявки до сертифіката: уроки, модульні тести, практика з оцінкою ментора, фінальний іспит і правила повторних спроб.",
        Address(context, "/about")));

    private static async Task<Results<ContentHttpResult, NotFound>> CoursePage(int id, HttpContext context, PageTemplate template, AppDbContext db)
    {
        var course = await db.Courses.Where(Course.IsPublic).Where(c => c.Id == id)
            .Select(c => new { c.Title, c.Description, c.Level, c.Minutes }).SingleOrDefaultAsync(context.RequestAborted);
        if (course is null) return await Hidden(context, template);
        var address = Address(context, $"/courses/{id}");
        return await Show(context, template, new($"{course.Title} · SharpMind", course.Description, address, new()
        {
            ["@context"] = Schema,
            [Type] = "Course",
            ["name"] = course.Title,
            ["description"] = course.Description,
            ["url"] = address,
            ["inLanguage"] = "uk",
            ["educationalLevel"] = course.Level,
            ["provider"] = new Dictionary<string, object> { [Type] = "Organization", ["name"] = "SharpMind", ["url"] = Address(context, "/") },
            ["offers"] = new Dictionary<string, object> { [Type] = "Offer", ["category"] = "Free" },
            ["hasCourseInstance"] = new Dictionary<string, object>
            {
                [Type] = "CourseInstance",
                ["courseMode"] = "Online",
                ["courseWorkload"] = $"PT{course.Minutes}M"
            }
        }));
    }

    private static async Task<Results<ContentHttpResult, NotFound>> Hidden(HttpContext context, PageTemplate template)
    {
        context.Response.Headers["X-Robots-Tag"] = "noindex";
        return await template.Read(context.RequestAborted) is { } html ? Page(context, html) : TypedResults.NotFound();
    }

    // The canonical address and the ban on indexing are headers, not tags: the client changes pages without loading them
    // again, and a tag left from the first page would describe a wrong one.
    private static async Task<Results<ContentHttpResult, NotFound>> Show(HttpContext context, PageTemplate template, PageDescription page)
    {
        if (await template.Read(context.RequestAborted) is not { } html) return TypedResults.NotFound();
        context.Response.Headers.Link = $"<{page.Address.AbsoluteUri}>; rel=\"canonical\"";
        return Page(context, PageTemplate.Describe(html, page));
    }

    // The page must be checked on every visit, so a release reaches people at once.
    private static ContentHttpResult Page(HttpContext context, string html)
    {
        context.Response.Headers.CacheControl = "no-cache";
        return TypedResults.Content(html, "text/html; charset=utf-8");
    }

    private static ContentHttpResult Robots(HttpRequest request) =>
        TypedResults.Text($"User-agent: *\nAllow: /\n\nSitemap: {Address(request.HttpContext, "/sitemap.xml")}\n");

    private static async Task<ContentHttpResult> Sitemap(HttpContext context, AppDbContext db)
    {
        XNamespace map = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var courses = await db.Courses.Where(Course.IsPublic).OrderBy(c => c.Id).Select(c => c.Id).ToListAsync(context.RequestAborted);
        var pages = FixedPages.Concat(courses.Select(id => $"/courses/{id}"));
        var document = new XElement(map + "urlset", pages.Select(page => new XElement(map + "url", new XElement(map + "loc", Address(context, page)))));
        return TypedResults.Content(document.ToString(), "application/xml");
    }

    private static Uri Address(HttpContext context, string path) => new($"{context.Request.Scheme}://{context.Request.Host}{path}");
}
