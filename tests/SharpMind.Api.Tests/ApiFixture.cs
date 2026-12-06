using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string database = $"sharpmind_test_{Guid.NewGuid():N}";
    private readonly string password = $"Test-{Guid.NewGuid():N}";
    private string connection = "";
    private string adminConnection = "";
    private readonly List<string> extraDatabases = [];
    public Curriculum Content { get; private set; } = null!;
    public int CourseId { get; private set; }
    public int OtherCourseId { get; private set; }
    public string MentorId { get; private set; } = "";
    public string StudentId { get; private set; } = "";
    public string OtherStudentId { get; private set; } = "";
    public string MediaRoot { get; } = Path.Combine(Path.GetTempPath(), $"sharpmind-test-media-{Guid.NewGuid():N}");
    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing")
        .UseSetting("ConnectionStrings:Database", connection).UseSetting("Media:RootPath", MediaRoot)
        .ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Clock));

    public async ValueTask InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("SHARPMIND_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set SHARPMIND_TEST_CONNECTION to a PostgreSQL connection with CREATE DATABASE permission. Tests create and drop only their random sharpmind_test_* database.");
        var admin = new NpgsqlConnectionStringBuilder(configured) { Database = "postgres", Pooling = false };
        adminConnection = admin.ConnectionString;
        await CreateDatabase(database);
        connection = new NpgsqlConnectionStringBuilder(configured) { Database = database, IncludeErrorDetail = false }.ConnectionString;
        await Change(db => db.Database.MigrateAsync());
        StudentId = await AddUser("student");
        OtherStudentId = await AddUser("other");
        MentorId = await AddUser("mentor", AppRoles.Mentor);
        var foreignMentorId = await AddUser("foreignmentor", AppRoles.Mentor);
        await AddUser("admin", AppRoles.Admin);

        var file = Path.Combine(AppContext.BaseDirectory, "Content", "react-state-forms.json");
        var seed = JsonSerializer.Deserialize<CourseSeed>(await File.ReadAllTextAsync(file), Curriculum.JsonOptions)!;
        Content = seed.Content;
        CourseId = await AddCourse(new Course { Slug = "test-react", Title = seed.Title, Description = seed.Description, MentorId = MentorId, IsPublished = true });
        OtherCourseId = await AddCourse(new Course { Slug = "other-react", Title = "Another course", Description = seed.Description, MentorId = foreignMentorId, IsPublished = true });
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

    public Task Store(params IEnumerable<object> rows) => Change(db =>
    {
        db.AddRange(rows);
        return Task.CompletedTask;
    });

    // Stores a course with the full test programme.
    public async Task<int> AddCourse(Course course)
    {
        course.SetCurriculum(Content);
        await Store(course);
        return course.Id;
    }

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

    // Every account signs in with the same password; tests that need a clean history add their own.
    public async Task<string> AddUser(string name, string role = AppRoles.Student, string? fullName = null)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { Email = $"{name}@test.invalid", UserName = $"{name}@test.invalid", FullName = fullName ?? $"Test {name}", Role = role };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        return user.Id;
    }

    public async Task<HttpClient> Login(string name)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.OK, (await SignIn(client, name)).StatusCode);
        return client;
    }

    public Task<HttpResponseMessage> SignIn(HttpClient client, string name) =>
        Send(client, "/api/auth/login", new { email = $"{name}@test.invalid", password });

    public async Task<HttpResponseMessage> Send(HttpClient client, string path, object? body = null, HttpMethod? method = null)
    {
        var csrf = await client.GetJson("/api/auth/csrf");
        var request = new HttpRequestMessage(method ?? HttpMethod.Post, path);
        request.Headers.Add("X-CSRF-TOKEN", csrf.Text("token"));
        if (body is not null) request.Content = body as HttpContent ?? JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    public async Task<int> Approve(HttpClient student, HttpClient mentor, int? courseId = null)
    {
        var id = courseId ?? CourseId;
        var enrollment = (await Send(student, $"/api/courses/{id}/enroll").Succeeds()).Number("id");
        await Send(mentor, $"/api/staff/enrollments/{enrollment}/decision", new { status = "Approved", reason = "" }).Succeeds();
        return enrollment;
    }

    // Everything a module asks for: the lesson read, the test passed and the practice graded.
    public async Task CompleteModule(HttpClient student, HttpClient mentor, CourseModule module)
    {
        var learning = $"/api/learning/{CourseId}";
        var submission = Guid.NewGuid();
        await Send(student, $"{learning}/modules/{module.Key}/complete").Succeeds();
        await PassQuiz(student, module.Key, module.Questions);
        await Send(student, $"{learning}/modules/{module.Key}/submissions", new { requestId = submission, answer = new string('x', 120) }).Succeeds();
        await Send(mentor, $"/api/staff/submissions/{submission}/grade", ApiCalls.Grade).Succeeds();
    }

    public async Task PassQuiz(HttpClient student, string key, Question[] questions)
    {
        var quiz = $"/api/learning/{CourseId}/quizzes/{key}";
        await Send(student, quiz, ApiCalls.Attempt(await student.Answers(quiz, questions))).Succeeds();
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
        if (Directory.Exists(MediaRoot)) Directory.Delete(MediaRoot, true);
    }
}
