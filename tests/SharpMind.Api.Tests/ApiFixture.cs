using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string database = $"sharpmind_test_{Guid.NewGuid():N}";
    private string connection = "";
    private string adminConnection = "";
    private readonly List<string> extraDatabases = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing")
        .UseSetting("ConnectionStrings:Database", connection);

    public async ValueTask InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("SHARPMIND_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set SHARPMIND_TEST_CONNECTION to a PostgreSQL connection with CREATE DATABASE permission. Tests create and drop only their random sharpmind_test_* database.");
        var admin = new NpgsqlConnectionStringBuilder(configured) { Database = "postgres", Pooling = false };
        adminConnection = admin.ConnectionString;
        await CreateDatabase(database);
        connection = new NpgsqlConnectionStringBuilder(configured) { Database = database, IncludeErrorDetail = false }.ConnectionString;
        await Change(db => db.Database.MigrateAsync());
    }

    public async Task<T> Read<T>(Func<AppDbContext, Task<T>> read)
    {
        using var scope = Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public Task Change(Func<AppDbContext, Task> change) => Read(async db =>
    {
        await change(db);
        return await db.SaveChangesAsync();
    });

    private async Task CreateDatabase(string name)
    {
        await using var c = new NpgsqlConnection(adminConnection);
        await c.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", c);
        await command.ExecuteNonQueryAsync();
    }

    // A second, unmigrated database for tests of what the server does before setup.
    public async Task<string> EmptyDatabase()
    {
        var name = $"sharpmind_test_{Guid.NewGuid():N}";
        await CreateDatabase(name);
        extraDatabases.Add(name);
        return new NpgsqlConnectionStringBuilder(connection) { Database = name }.ConnectionString;
    }

    public async Task<HttpResponseMessage> Send(HttpClient client, string path, object? body = null, HttpMethod? method = null)
    {
        var csrf = await client.GetJson("/api/auth/csrf");
        var request = new HttpRequestMessage(method ?? HttpMethod.Post, path);
        request.Headers.Add("X-CSRF-TOKEN", csrf.Text("token"));
        if (body is not null) request.Content = body as HttpContent ?? JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var c = new NpgsqlConnection(adminConnection);
        await c.OpenAsync();
        foreach (var name in extraDatabases.Append(database))
        {
            if (!name.StartsWith("sharpmind_test_", StringComparison.Ordinal)) throw new InvalidOperationException("Unsafe test database name.");
            await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", c);
            await command.ExecuteNonQueryAsync();
        }
    }
}
