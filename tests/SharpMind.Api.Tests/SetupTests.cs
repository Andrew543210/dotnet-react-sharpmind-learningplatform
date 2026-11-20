using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

// Each test runs the setup commands against its own empty database, the way an operator runs them before the first start.
public sealed class SetupTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private const string Password = "a-long-demo-password-1";
    private static readonly string ContentDirectory = Path.Combine(AppContext.BaseDirectory, "Content");
    private sealed class Site(IServiceProvider services, IAsyncDisposable app)
    {
        public Task Run(Dictionary<string, string?> settings, params string[] args) => RunIn("Testing", settings, args);

        public async Task RunIn(string environment, Dictionary<string, string?> settings, params string[] args)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            var host = new HostingEnvironment { EnvironmentName = environment, ContentRootPath = AppContext.BaseDirectory };
            await DatabaseSetup.Run(services, config, host, args);
        }

        public async Task<T> Read<T>(Func<AppDbContext, Task<T>> read)
        {
            using var scope = services.CreateScope();
            return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        public async Task AddUser(string email, string role)
        {
            using var scope = services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.CreateAsync(new AppUser { UserName = email, Email = email, FullName = email, Role = role }, Password)).Succeeded);
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private async Task<Site> EmptySite()
    {
        var connection = await f.EmptyDatabase();
        var app = f.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Database", connection));
        var site = new Site(app.Services, app);
        await site.Run([], "--migrate");
        return site;
    }

    private static Dictionary<string, string?> Admin(string email, string? password) => new() { ["Bootstrap:Email"] = email, ["Bootstrap:Password"] = password };

    private static Task<InvalidOperationException> Refused(Func<Task> run) => Assert.ThrowsAsync<InvalidOperationException>(run);

    [Fact]
    public async Task AMistypedOptionStopsBeforeAnythingRuns()
    {
        Assert.True(DatabaseSetup.IsRequested(["--seed-everything"]));
        Assert.False(DatabaseSetup.IsRequested(["--urls=http://localhost"]));
        var site = await EmptySite();
        await using var _ = site;
        var error = await Refused(() => site.Run([], "--migrate", "--seed-everything"));
        Assert.Contains("--seed-everything", error.Message);
    }

    [Fact]
    public async Task TheFirstAdministratorIsCreatedOnceAndNeverOverwritten()
    {
        var site = await EmptySite();
        await using var _ = site;
        Assert.Contains("Bootstrap__Email", (await Refused(() => site.Run([], "--bootstrap-admin"))).Message);
        Assert.Contains("Bootstrap__Password", (await Refused(() => site.Run(Admin("root@test.invalid", null), "--bootstrap-admin"))).Message);
        Assert.Contains("15–128", (await Refused(() => site.Run(Admin("root@test.invalid", "short"), "--bootstrap-admin"))).Message);
        Assert.Contains("Unable to create", (await Refused(() => site.Run(Admin("not an email", Password), "--bootstrap-admin"))).Message);

        await site.Run(Admin("root@test.invalid", Password), "--bootstrap-admin");
        var admin = await site.Read(db => db.Users.SingleAsync());
        Assert.Equal(("root@test.invalid", AppRoles.Admin, "Адміністратор"), (admin.Email, admin.Role, admin.FullName));

        Assert.Contains("already exists", (await Refused(() => site.Run(Admin("root@test.invalid", Password), "--bootstrap-admin"))).Message);
        Assert.Contains("administrator already exists", (await Refused(() => site.Run(Admin("second@test.invalid", Password), "--bootstrap-admin"))).Message);
        Assert.Equal(1, await site.Read(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task DemoDataGivesEachTopicItsMentorAndARepeatChangesNothing()
    {
        var site = await EmptySite();
        await using var _ = site;
        Assert.Contains("Production", (await Refused(() => site.RunIn("Production", new() { ["Demo:Password"] = Password }, "--seed-demo"))).Message);
        Assert.Contains("Demo__Password", (await Refused(() => site.Run([], "--seed-demo"))).Message);

        Dictionary<string, string?> settings = new() { ["Demo:Password"] = Password, ["Content:Directory"] = ContentDirectory };
        await site.Run(settings, "--seed-demo", "--seed-content");
        await site.Run(settings, "--seed-demo", "--seed-content");

        Assert.Equal(6, await site.Read(db => db.Users.CountAsync()));
        var owners = await site.Read(db => db.Courses.Select(c => new { c.Topic, c.Mentor.Email, c.IsPublished }).ToListAsync());
        Assert.Equal(Directory.GetFiles(ContentDirectory, "*.json").Length, owners.Count);
        Assert.All(owners, c => Assert.True(c.IsPublished));
        Assert.All(owners.Where(c => c.Topic == "DevOps"), c => Assert.Equal("mentor4@demo.sharpmind.test", c.Email));
        Assert.All(owners.Where(c => c.Topic == "Programming"), c => Assert.Equal("mentor@demo.sharpmind.test", c.Email));
    }

    [Fact]
    public async Task ContentIsImportedOnlyForActiveStaffAndOnlyWhenEveryFileIsValid()
    {
        var site = await EmptySite();
        await using var _ = site;
        var directory = Directory.CreateTempSubdirectory("sharpmind-content-").FullName;
        Dictionary<string, string?> settings = new() { ["Content:MentorEmail"] = "author@test.invalid", ["Content:Directory"] = directory };
        Assert.Contains("Content__MentorEmail", (await Refused(() => site.Run(settings, "--seed-content"))).Message);
        await site.AddUser("author@test.invalid", AppRoles.Student);
        Assert.Contains("active staff", (await Refused(() => site.Run(settings, "--seed-content"))).Message);

        settings["Content:MentorEmail"] = "mentor@test.invalid";
        await site.AddUser("mentor@test.invalid", AppRoles.Mentor);
        var valid = Path.Combine(ContentDirectory, "react-state-forms.json");
        File.Copy(valid, Path.Combine(directory, "a.json"));
        await File.WriteAllTextAsync(Path.Combine(directory, "b.json"), "null");
        Assert.Contains("Invalid course file", (await Refused(() => site.Run(settings, "--seed-content"))).Message);
        await File.WriteAllTextAsync(Path.Combine(directory, "b.json"), (await File.ReadAllTextAsync(valid)).Replace("\"Beginner\"", "\"Expert\""));
        Assert.StartsWith("b.json:", (await Refused(() => site.Run(settings, "--seed-content"))).Message);
        Assert.Equal(0, await site.Read(db => db.Courses.CountAsync()));

        File.Delete(Path.Combine(directory, "b.json"));
        await site.Run(settings, "--seed-content");
        Assert.Equal("mentor@test.invalid", await site.Read(db => db.Courses.Select(c => c.Mentor.Email).SingleAsync()));
        Directory.Delete(directory, true);
    }
}
