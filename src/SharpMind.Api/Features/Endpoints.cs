namespace SharpMind.Api.Features;

public static class Endpoints
{
    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        // Unknown addresses answer as API errors too.
        api.MapFallback("/{**path}", () => Results.Problem(statusCode: 404, title: "Адресу API не знайдено."));
    }
}
