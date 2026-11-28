using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

// Each test runs the setup commands against its own empty database, the way an operator runs them before the first start.
public sealed class SetupTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private const string Password = "a-long-demo-password-1";
    private sealed class Site(IServiceProvider services, IAsyncDisposable app) : IAsyncDisposable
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

    private static Dictionary<string, string?> Admin(string email, string password) => new() { ["Bootstrap:Email"] = email, ["Bootstrap:Password"] = password };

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
        Assert.Contains("Bootstrap__Password", (await Refused(() => site.Run(Admin("root@test.invalid", ""), "--bootstrap-admin"))).Message);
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
    public async Task DemoAccountsAreAddedOnce()
    {
        var site = await EmptySite();
        await using var _ = site;
        Assert.Contains("Production", (await Refused(() => site.RunIn("Production", new() { ["Demo:Password"] = Password }, "--seed-demo"))).Message);
        Assert.Contains("Demo__Password", (await Refused(() => site.Run([], "--seed-demo"))).Message);

        Dictionary<string, string?> settings = new() { ["Demo:Password"] = Password };
        await site.Run(settings, "--seed-demo");
        await site.Run(settings, "--seed-demo");

        Assert.Equal(6, await site.Read(db => db.Users.CountAsync()));
    }
}
