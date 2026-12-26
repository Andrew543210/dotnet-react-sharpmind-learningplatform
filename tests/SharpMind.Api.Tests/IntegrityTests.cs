using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

public sealed class IntegrityTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task ArchivingCourseRejectsPendingRequests()
    {
        using var student = await f.Login("student");
        using var mentor = await f.Login("mentor");
        var courseId = await f.AddCourse(new Course { Slug = "archive-check", Title = "Archive check", Description = "Course used to verify archiving.", MentorId = f.MentorId, IsPublished = true });
        await f.Send(student, $"/api/courses/{courseId}/enroll").Succeeds();
        var version = (await mentor.GetJson($"/api/staff/courses/{courseId}")).Number("version");
        await f.Send(mentor, $"/api/staff/courses/{courseId}/archive?version={version}&archived=true").Succeeds();
        var mine = (await student.GetJson("/api/courses/mine")).EnumerateArray()
            .Single(x => x.GetProperty("course").Number("id") == courseId);
        Assert.Equal("Rejected", mine.Text("enrollmentStatus"));
        Assert.False(string.IsNullOrWhiteSpace(mine.Text("decisionReason")));
        Assert.Equal("Rejected", (await student.GetJson($"/api/courses/{courseId}")).GetProperty("enrollment").Text("status"));
        Assert.Equal(HttpStatusCode.NotFound, await f.CreateClient().GetAsync($"/api/courses/{courseId}").Status());
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(student, $"/api/courses/{courseId}/enroll").Status());
        var pending = await mentor.GetJson("/api/staff/enrollments");
        Assert.DoesNotContain(pending.Items(), x => x.Number("courseId") == courseId);
    }

    [Fact]
    public async Task CatalogCardsSummariseTheStoredProgramme()
    {
        using var anonymous = f.CreateClient();
        var catalog = await anonymous.GetJson("/api/courses?search=Another%20course");
        var card = Assert.Single(catalog.Items());
        Assert.Equal(f.Content.Modules.Length, card.Number("moduleCount"));
        Assert.Equal(f.Content.Modules.Sum(m => m.Minutes), card.Number("minutes"));
        Assert.Equal("Test foreignmentor", card.Text("mentorName"));
    }

    [Fact]
    public async Task CatalogPagesAreStableWhenTitlesRepeatAndRejectUnknownSorts()
    {
        for (var i = 0; i < 30; i++)
            await f.AddCourse(new Course { Slug = $"twin-course-{i:D2}", Title = "Twin catalog course", Description = "Same title on purpose.", MentorId = f.MentorId, IsPublished = true });
        using var anonymous = f.CreateClient();
        foreach (var sort in new[] { "title", "popular" })
        {
            var ids = new List<int>();
            for (var page = 1; page <= 3; page++)
                ids.AddRange((await anonymous.GetJson($"/api/courses?search=Twin%20catalog&sort={sort}&page={page}"))
                    .Items().Select(x => x.Number("id")));
            Assert.Equal(30, ids.Distinct().Count());
        }
        Assert.Equal(HttpStatusCode.BadRequest, await anonymous.GetAsync("/api/courses?sort=cheapest").Status());
    }

    [Fact]
    public async Task UserListPagesAreStableWhenNamesRepeat()
    {
        for (var i = 0; i < 51; i++) await f.AddUser($"twin{i:D2}", fullName: "Pagination Twin");
        using var admin = await f.Login("admin");
        var first = await admin.GetJson("/api/admin/users?search=Pagination%20Twin&page=1");
        var second = await admin.GetJson("/api/admin/users?search=Pagination%20Twin&page=2");
        var ids = first.Items().Concat(second.Items())
            .Select(x => x.Text("id")).ToArray();
        Assert.Equal(51, first.Number("total"));
        Assert.Equal(51, ids.Distinct().Count());
    }

    [Fact]
    public async Task ContentImportAppliesTheStudioRulesAndKeepsExistingCourses()
    {
        var environment = f.Services.GetRequiredService<IHostEnvironment>();
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"sharpmind-seed-{Guid.NewGuid():N}")).FullName;
        try
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Content:Directory"] = directory,
                ["Content:MentorEmail"] = "mentor@test.invalid"
            }).Build();
            var seed = new CourseSeed("test-react", "Changed title", "A description that is long enough for the rules.", "Programming", "Beginner", f.Content);
            await File.WriteAllTextAsync(Path.Combine(directory, "existing.json"), JsonSerializer.Serialize(seed, Curriculum.JsonOptions));
            await DatabaseSetup.Run(f.Services, config, environment, ["--seed-content"]);
            Assert.NotEqual("Changed title", await f.Read(db => db.Courses.Where(c => c.Slug == "test-react").Select(c => c.Title).SingleAsync()));
            await File.WriteAllTextAsync(Path.Combine(directory, "unknown-topic.json"), JsonSerializer.Serialize(seed with { Slug = "unknown-topic", Topic = "Cooking" }, Curriculum.JsonOptions));
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseSetup.Run(f.Services, config, environment, ["--seed-content"]));
            Assert.Contains("unknown-topic.json: topic", error.Message);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task RowLocksRefuseToRunOutsideATransaction()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockCourse(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockEnrollment(1, "student"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockUser("student"));
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockUser("student");
    }

    [Fact]
    public async Task RankingAddsTheBestScoreOfEachTestAndPractice()
    {
        await f.AddUser("ranked");
        using var mentor = await f.Login("mentor");
        using var second = await f.Login("ranked");
        var top = await f.Approve(second, mentor);
        var key = f.Content.Modules[0].Key;
        var now = DateTime.UtcNow;
        QuizAttempt Test(string assessment, int score) => new() { Id = Guid.NewGuid(), EnrollmentId = top, AssessmentKey = assessment, Score = score, SubmittedAt = now };
        Submission Practice(int grade) => new() { Id = Guid.NewGuid(), EnrollmentId = top, ModuleKey = key, Answer = "Answer", Grade = grade, GradedAt = now, SubmittedAt = now };
        await f.Store(Test(key, 40), Test(key, 90), Test(Curriculum.FinalKey, 80), Practice(50), Practice(85));
        var ranking = (await second.GetJson($"/api/courses/{f.CourseId}/ranking")).EnumerateArray().ToArray();
        Assert.Equal(1, ranking[0].Number("rank"));
        Assert.Equal(255, ranking[0].Number("points"));
        Assert.True(ranking[0].GetProperty("isMe").GetBoolean());
        Assert.All(ranking[1..], r => Assert.False(r.GetProperty("isMe").GetBoolean()));
    }
}
