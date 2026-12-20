using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace SharpMind.Api.Infrastructure;

// What a page says about itself. Data is its schema.org description, for search engines.
public sealed record PageDescription(string Title, string Description, Uri Address, Dictionary<string, object>? Data = null);

// The built page of the client with its description written into the head, where search engines and link previews read it
// without running the client.
public sealed partial class PageTemplate(IWebHostEnvironment environment)
{
    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic) };

    // Null when the client is not built, as in development, where Vite serves it.
    public async Task<string?> Read(CancellationToken cancellationToken)
    {
        var file = environment.WebRootFileProvider.GetFileInfo("index.html");
        if (!file.Exists) return null;
        using var reader = new StreamReader(file.CreateReadStream());
        return await reader.ReadToEndAsync(cancellationToken);
    }

    public static string Describe(string html, PageDescription page) =>
        OwnTags().Replace(html, "").Replace("</head>", string.Concat(Tags(page).Select(tag => $"  {tag}\n  ")) + "</head>", StringComparison.Ordinal);

    private static IEnumerable<string> Tags(PageDescription page)
    {
        yield return $"<title>{Html.Encode(page.Title)}</title>";
        yield return Meta("name", "description", page.Description);
        yield return OpenGraph("type", "website");
        yield return OpenGraph("site_name", "SharpMind");
        yield return OpenGraph("locale", "uk_UA");
        yield return OpenGraph("title", page.Title);
        yield return OpenGraph("description", page.Description);
        yield return OpenGraph("url", page.Address.AbsoluteUri);
        yield return OpenGraph("image", new Uri(page.Address, "/share.png").AbsoluteUri);
        yield return OpenGraph("image:width", "1200");
        yield return OpenGraph("image:height", "630");
        yield return Meta("name", "twitter:card", "summary_large_image");
        if (page.Data is not null) yield return $"<script type=\"application/ld+json\">{JsonSerializer.Serialize(page.Data, Json)}</script>";
    }

    private static string OpenGraph(string name, string content) => Meta("property", $"og:{name}", content);

    private static string Meta(string kind, string name, string content) => $"<meta {kind}=\"{name}\" content=\"{Html.Encode(content)}\" />";

    // The title and the description the page was built with.
    [GeneratedRegex("""\s*(<title>.*?</title>|<meta\s+name="description"[^>]*>)""", RegexOptions.Singleline)]
    private static partial Regex OwnTags();
}
