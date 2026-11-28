using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed class DatabaseSetup(AppDbContext db, UserManager<AppUser> users, IConfiguration config, IHostEnvironment environment)
{
    private const string Migrate = "--migrate", BootstrapAdmin = "--bootstrap-admin", SeedDemo = "--seed-demo", SeedContent = "--seed-content";
    private static readonly string[] Commands = [Migrate, SeedDemo, SeedContent, BootstrapAdmin];

    private const string DefaultMentor = "mentor@demo.sharpmind.test";
    private static readonly Dictionary<string, string> DemoMentorOfTopic = new()
    {
        [CourseTopics.WebDevelopment] = "mentor2@demo.sharpmind.test",
        [CourseTopics.DataScience] = "mentor3@demo.sharpmind.test",
        [CourseTopics.DevOps] = "mentor4@demo.sharpmind.test"
    };
    private static readonly (string Email, string Name, string Role)[] DemoAccounts =
    [
        ("admin@demo.sharpmind.test", "Адміністратор демо", AppRoles.Admin),
        (DefaultMentor, "Олександр Коваль", AppRoles.Mentor),
        (DemoMentorOfTopic[CourseTopics.WebDevelopment], "Ірина Мельник", AppRoles.Mentor),
        (DemoMentorOfTopic[CourseTopics.DataScience], "Данило Бондар", AppRoles.Mentor),
        (DemoMentorOfTopic[CourseTopics.DevOps], "Софія Ткаченко", AppRoles.Mentor),
        ("student@demo.sharpmind.test", "Марія Шевченко", AppRoles.Student)
    ];

    // Anything that looks like a setup option runs setup mode, so a typo fails loudly instead of starting the web server
    // or silently doing nothing.
    public static bool IsRequested(string[] args) => args.Any(x => x.StartsWith("--migrate", StringComparison.Ordinal)
        || x.StartsWith("--seed", StringComparison.Ordinal) || x.StartsWith("--bootstrap", StringComparison.Ordinal));

    public static async Task Run(IServiceProvider services, IConfiguration config, IHostEnvironment environment, string[] args)
    {
        var unknown = args.Where(x => IsRequested([x]) && !Commands.Contains(x)).ToArray();
        if (unknown.Length > 0)
            throw new InvalidOperationException($"Unknown setup option {string.Join(", ", unknown)}. Use {string.Join(", ", Commands)}.");
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var setup = new DatabaseSetup(db, scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(), config, environment);
        if (args.Contains(Migrate)) await db.Database.MigrateAsync();
        if (args.Contains(BootstrapAdmin)) await setup.CreateFirstAdmin();
        if (args.Contains(SeedDemo)) await setup.CreateDemoAccounts();
        if (args.Contains(SeedContent)) await setup.ImportCourses(shareAmongDemoMentors: args.Contains(SeedDemo));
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

    private async Task CreateDemoAccounts()
    {
        if (environment.IsProduction()) throw new InvalidOperationException("Demo data is forbidden in Production.");
        var password = Required("Demo:Password");
        foreach (var (email, name, role) in DemoAccounts)
            if (await users.FindByEmailAsync(email) is null) await CreateUser(email, name, role, password);
    }

    private async Task ImportCourses(bool shareAmongDemoMentors)
    {
        var mentor = await users.FindByEmailAsync(config["Content:MentorEmail"] ?? DefaultMentor)
            ?? throw new InvalidOperationException("Create a mentor and set Content__MentorEmail before importing content.");
        if (!AppRoles.IsStaff(mentor.Role) || mentor.IsDisabled) throw new InvalidOperationException("Content mentor must be active staff.");
        var directory = config["Content:Directory"] ?? Path.Combine(environment.ContentRootPath, "Content");
        foreach (var file in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            var seed = JsonSerializer.Deserialize<CourseSeed>(await File.ReadAllTextAsync(file), Curriculum.JsonOptions)
                ?? throw new InvalidOperationException("Invalid course file.");
            if (seed.Error() is { } error) throw new InvalidOperationException($"{name}: {error}");
            if (await db.Courses.AnyAsync(c => c.Slug == seed.Slug))
            {
                Console.WriteLine($"Skipped {name}: course {seed.Slug} already exists and is not overwritten.");
                continue;
            }
            var owner = shareAmongDemoMentors && DemoMentorOfTopic.TryGetValue(seed.Topic, out var email)
                ? await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("Missing demo mentor.")
                : mentor;
            db.Courses.Add(seed.ToCourse(owner.Id));
        }
        await db.SaveChangesAsync();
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
