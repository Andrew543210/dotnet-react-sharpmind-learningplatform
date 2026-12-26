using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace SharpMind.Api.Infrastructure;

public static class Health
{
    // Ready means the database answers and has every migration this build expects; an image started without --migrate
    // would otherwise pass the check and fail every request on a missing table.
    public static async Task<IResult> Ready(AppDbContext db, CancellationToken cancellation)
    {
        if (!await db.Database.CanConnectAsync(cancellation))
            return Results.Problem(statusCode: 503, title: "База даних недоступна.");
        if ((await db.Database.GetPendingMigrationsAsync(cancellation)).Any())
            return Results.Problem(statusCode: 503, title: "Базу даних не оновлено: запустіть застосунок із --migrate.");
        return Results.Ok(new { status = "ready" });
    }

    // The exit code of the container health check: 0 when this server answers that it is ready.
    public static async Task<int> Probe()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var address = ProbeAddress(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"), Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS"));
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.Host = ProbeHost(Environment.GetEnvironmentVariable("AllowedHosts"));
            using var response = await http.SendAsync(request);
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or FormatException) { return 1; }
    }

    // The container probe calls the address the server really listens on, not a fixed port.
    public static Uri ProbeAddress(string? urls, string? httpPorts)
    {
        var http = urls?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(u => u.StartsWith("http://", StringComparison.OrdinalIgnoreCase));
        var port = http is null ? httpPorts?.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "8080"
            : BindingAddress.Parse(http).Port.ToString(CultureInfo.InvariantCulture);
        return new Uri($"http://localhost:{port}/api/health/ready");
    }

    // The server refuses every name it does not expect, localhost too, so the probe introduces itself by a public one.
    public static string? ProbeHost(string? allowedHosts) => allowedHosts?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .FirstOrDefault(host => host != "*")?.Replace("*.", "health.");
}
