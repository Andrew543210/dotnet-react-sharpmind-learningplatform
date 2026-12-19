using Microsoft.AspNetCore.Http.HttpResults;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

public static class PageEndpoints
{
    private static readonly string[] Reading = [HttpMethods.Get, HttpMethods.Head];

    // Every address outside the API that is not a file opens the client, which knows its own pages.
    public static void MapPages(this WebApplication app) =>
        app.MapFallback("/{*path:nonfile}", Page).WithMetadata(new HttpMethodMetadata(Reading)).AllowAnonymous().ExcludeFromDescription();

    // The page must be checked on every visit, so a release reaches people at once.
    private static async Task<Results<ContentHttpResult, NotFound>> Page(HttpContext context, PageTemplate template)
    {
        if (await template.Read(context.RequestAborted) is not { } html) return TypedResults.NotFound();
        context.Response.Headers.CacheControl = "no-cache";
        return TypedResults.Content(html, "text/html; charset=utf-8");
    }
}
