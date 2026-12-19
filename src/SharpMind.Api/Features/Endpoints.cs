using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

// Endpoints that read take the cancellation token of the request and stop when the client goes away. Those that write do not
// take it, so a change that has started is finished even if the person closes the tab.
public static class Endpoints
{
    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapAuth();
        api.MapCourses();
        api.MapLearning();
        api.MapCertificates();
        api.MapStaff();
        api.MapMedia();
        api.MapSupport();
        api.MapAdmin();
        api.MapGet("/health/ready", Health.Ready).AllowAnonymous().ExcludeFromDescription();
        // Unknown API addresses answer as API errors; only page addresses open the React app.
        api.MapFallback("/{**path}", () => Results.Problem(statusCode: 404, title: "Адресу API не знайдено.")).AllowAnonymous();
    }

    public static TBuilder RequireRole<TBuilder>(this TBuilder builder, params string[] roles) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireRole(roles));
}
