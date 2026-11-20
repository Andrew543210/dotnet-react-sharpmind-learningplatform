using Microsoft.EntityFrameworkCore;

namespace SharpMind.Api.Infrastructure;

public static class DatabaseSetup
{
    private const string Migrate = "--migrate";
    private static readonly string[] Commands = [Migrate];

    // Anything that looks like a setup option runs setup mode, so a typo fails loudly instead of starting the web server.
    public static bool IsRequested(string[] args) => args.Any(x => x.StartsWith("--migrate", StringComparison.Ordinal));

    public static async Task Run(IServiceProvider services, string[] args)
    {
        var unknown = args.Where(x => IsRequested([x]) && !Commands.Contains(x)).ToArray();
        if (unknown.Length > 0)
            throw new InvalidOperationException($"Unknown setup option {string.Join(", ", unknown)}. Use {string.Join(", ", Commands)}.");
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }
}
