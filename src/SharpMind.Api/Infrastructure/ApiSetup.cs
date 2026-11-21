using SharpMind.Api.Features;

namespace SharpMind.Api.Infrastructure;

public static class ApiSetup
{
    // Failures leave the endpoints as exceptions, a request that cannot be read included, and one handler answers them all.
    public static IServiceCollection AddProblemResponses(this IServiceCollection services)
    {
        services.AddExceptionHandler<FailureHandler>();
        services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
        return services.AddProblemDetails();
    }
}
