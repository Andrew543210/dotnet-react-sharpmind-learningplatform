using System.Net;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

// The database keeps the states the code relies on even when a write skips the API checks.
public sealed class StoredStateTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task ATakenCodeIsNamed()
    {
        using var mentor = await f.Login("mentor");
        var created = await f.Send(mentor, "/api/staff/courses", ApiCalls.Course("other-react", f.Content));
        var own = await mentor.GetJson($"/api/staff/courses/{f.CourseId}");
        var renamed = await f.Send(mentor, $"/api/staff/courses/{f.CourseId}", ApiCalls.Course("other-react", f.Content, own.Number("version")), HttpMethod.Put);
        foreach (var response in new[] { created, renamed })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("«other-react» уже зайнятий", (await response.Json()).Text("title"));
        }
    }

    [Fact]
    public async Task OneOfTheCoursesCreatedAtOnceGetsTheCode()
    {
        using var mentor = await f.Login("mentor");
        using var other = await f.Login("foreignmentor");
        var created = await Task.WhenAll(new[] { mentor, other, mentor, other }.Select(staff => f.Send(staff, "/api/staff/courses", ApiCalls.Course("created-at-once", f.Content)).Status()));
        Assert.Single(created, HttpStatusCode.OK);
        Assert.Equal(3, created.Count(status => status == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task EveryStateCheckRefusesARowThatBreaksIt()
    {
        var connection = await f.EmptyDatabase();
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options))
        {
            await db.Database.MigrateAsync();
            var user = new AppUser { Id = "owner", UserName = "o@test.invalid", Email = "o@test.invalid", FullName = "Owner", Role = AppRoles.Mentor };
            var course = new Course { Slug = "checked", Title = "Checked", Description = "Checked course", Mentor = user };
            course.SetCurriculum(f.Content);
            var enrollment = new Enrollment { Course = course, Student = user, RequestedAt = DateTime.UtcNow };
            db.AddRange(user, course, enrollment,
                new QuizAttempt { Id = Guid.NewGuid(), Enrollment = enrollment, AssessmentKey = "intro", Score = 50, SubmittedAt = DateTime.UtcNow },
                new Submission { Id = Guid.NewGuid(), Enrollment = enrollment, ModuleKey = "intro", Answer = "Answer", SubmittedAt = DateTime.UtcNow },
                new Certificate { Enrollment = enrollment, FullName = "Owner", CourseTitle = "Checked", MentorName = "Owner", FinalScore = 90, IssuedAt = DateTime.UtcNow },
                new SupportTicket { Id = Guid.NewGuid(), User = user, Subject = "Subject", Message = "Message", CreatedAt = DateTime.UtcNow },
                new CourseMedia { Course = course, ModuleKey = "intro", Title = "Image", ContentType = "image/png", Length = 1, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }
        var breaks = new Dictionary<string, string>
        {
            ["CK_User_Role"] = "UPDATE \"AspNetUsers\" SET \"Role\" = 'Owner'",
            ["CK_Course_Topic"] = "UPDATE \"Courses\" SET \"Topic\" = 'Cooking'",
            ["CK_Course_Level"] = "UPDATE \"Courses\" SET \"Level\" = 'Expert'",
            ["CK_Course_PublishedOrArchived"] = "UPDATE \"Courses\" SET \"IsPublished\" = true, \"IsArchived\" = true",
            ["CK_Course_Summary"] = "UPDATE \"Courses\" SET \"ModuleCount\" = -1",
            ["CK_Enrollment_Status"] = "UPDATE \"Enrollments\" SET \"Status\" = 'Waiting'",
            ["CK_Quiz_Score"] = "UPDATE \"QuizAttempts\" SET \"Score\" = 101",
            ["CK_Submission_Grade"] = "UPDATE \"Submissions\" SET \"Grade\" = 101, \"GradedAt\" = now()",
            ["CK_Submission_GradedTogether"] = "UPDATE \"Submissions\" SET \"Grade\" = 50",
            ["CK_Certificate_Score"] = "UPDATE \"Certificates\" SET \"FinalScore\" = -1",
            ["CK_Ticket_ResolvedWithReply"] = "UPDATE \"SupportTickets\" SET \"ResolvedAt\" = now()",
            ["CK_Media_Length"] = "UPDATE \"CourseMedia\" SET \"Length\" = 0",
            ["CK_Media_ContentType"] = "UPDATE \"CourseMedia\" SET \"ContentType\" = 'image/svg+xml'",
        };
        await using var c = new NpgsqlConnection(connection);
        await c.OpenAsync();
        foreach (var (constraint, sql) in breaks)
        {
            await using var tx = await c.BeginTransactionAsync();
            await using var command = new NpgsqlCommand(sql, c, tx);
            var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
            Assert.Equal((PostgresErrorCodes.CheckViolation, constraint), (error.SqlState, error.ConstraintName));
            await tx.RollbackAsync();
        }
    }
}
