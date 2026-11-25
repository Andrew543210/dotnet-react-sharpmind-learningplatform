using System.Net;
using System.Threading.RateLimiting;

namespace SharpMind.Api.Infrastructure;

public sealed class RateLimitOptions
{
    public int RequestsPerMinute { get; set; } = 300;
    // Each account is also locked after five wrong passwords, so this budget only has to stop mass guessing from one place,
    // and a class signing in behind one school address still fits in it.
    public int AuthPerFiveMinutes { get; set; } = 40;
}

public static class RateLimits
{
    public const string Auth = "auth";

    // One client usually owns a whole IPv6 /64, so every address in it shares one budget.
    public static string Key(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return address.ToString();
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }

    public static IServiceCollection AddAppRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection("RateLimits").Get<RateLimitOptions>() ?? new RateLimitOptions();
        if (options.RequestsPerMinute < 1 || options.AuthPerFiveMinutes < 1)
            throw new InvalidOperationException("RateLimits__RequestsPerMinute and RateLimits__AuthPerFiveMinutes must be positive numbers.");
        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(
                Key(ctx.Connection.RemoteIpAddress), _ => Window(options.RequestsPerMinute, TimeSpan.FromMinutes(1))));
            o.AddPolicy(Auth, ctx => RateLimitPartition.GetFixedWindowLimiter(
                Key(ctx.Connection.RemoteIpAddress), _ => Window(options.AuthPerFiveMinutes, TimeSpan.FromMinutes(5))));
            o.OnRejected = async (ctx, ct) =>
            {
                // The limiter knows when its window reopens; a fixed guess would send clients back too early or too late.
                var wait = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? retry : TimeSpan.FromMinutes(1);
                ctx.HttpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                await Results.Problem(statusCode: 429, title: "Забагато запитів. Спробуйте пізніше.").ExecuteAsync(ctx.HttpContext);
            };
        });
    }

    private static FixedWindowRateLimiterOptions Window(int permits, TimeSpan window) =>
        new() { PermitLimit = permits, Window = window, QueueLimit = 0 };
}
