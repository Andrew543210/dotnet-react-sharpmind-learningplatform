using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed class DatabaseSetup(AppDbContext db, UserManager<AppUser> users, IConfiguration config)
{
    private const string Migrate = "--migrate", BootstrapAdmin = "--bootstrap-admin";
    private static readonly string[] Commands = [Migrate, BootstrapAdmin];

    // Anything that looks like a setup option runs setup mode, so a typo fails loudly instead of starting the web server
    // or silently doing nothing.
    public static bool IsRequested(string[] args) => args.Any(x => x.StartsWith("--migrate", StringComparison.Ordinal)
        || x.StartsWith("--bootstrap", StringComparison.Ordinal));

    public static async Task Run(IServiceProvider services, IConfiguration config, string[] args)
    {
        var unknown = args.Where(x => IsRequested([x]) && !Commands.Contains(x)).ToArray();
        if (unknown.Length > 0)
            throw new InvalidOperationException($"Unknown setup option {string.Join(", ", unknown)}. Use {string.Join(", ", Commands)}.");
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var setup = new DatabaseSetup(db, scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(), config);
        if (args.Contains(Migrate)) await db.Database.MigrateAsync();
        if (args.Contains(BootstrapAdmin)) await setup.CreateFirstAdmin();
    }

    private async Task CreateFirstAdmin()
    {
        var email = Required("Bootstrap:Email");
        var password = Required("Bootstrap:Password");
        if (await users.FindByEmailAsync(email) is not null)
            throw new InvalidOperationException("An account with Bootstrap__Email already exists. Bootstrap does not modify existing users; choose another email.");
        if (await db.Users.AnyAsync(u => u.Role == AppRoles.Admin))
            throw new InvalidOperationException("An administrator already exists. Bootstrap does not modify existing users.");
        await CreateUser(email, config["Bootstrap:FullName"] ?? "Адміністратор", AppRoles.Admin, password);
        Console.WriteLine("Administrator account created.");
    }

    // Compose passes a setting that is not in .env as an empty text.
    private string Required(string setting) => config[setting] is { } value && !string.IsNullOrWhiteSpace(value) ? value
        : throw new InvalidOperationException($"Set {setting.Replace(":", "__")}.");

    private async Task CreateUser(string email, string name, string role, string password)
    {
        if (password.Length is < 15 or > 128) throw new InvalidOperationException("Password must contain 15–128 characters.");
        var result = await users.CreateAsync(new AppUser { UserName = email, Email = email, FullName = name, Role = role }, password);
        if (!result.Succeeded) throw new InvalidOperationException($"Unable to create the account {email}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
    }
}
