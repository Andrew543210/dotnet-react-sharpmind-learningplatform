using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

// Each test builds the schema of an older release in its own database, stores data the way that release did,
// and checks that the next migrations keep it both ways.
public sealed class MigrationTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private const string Released = "20261120084942_AddCourseSummary";

    private async Task<AppDbContext> OldDatabase(string migration)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(await f.EmptyDatabase()).Options);
        await db.GetService<IMigrator>().MigrateAsync(migration);
        return db;
    }

    private static Task MigrateTo(AppDbContext db, string? migration = null) => db.GetService<IMigrator>().MigrateAsync(migration);

    // Raw SQL goes through string.Format, so the JSON braces are doubled. Stores a mentor, a student, a published course with one approved enrollment and its certificate.
    private static Task<int> SeedReleasedData(AppDbContext db) => db.Database.ExecuteSqlRawAsync("""
        INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail", "EmailConfirmed", "PhoneNumberConfirmed",
            "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "FullName", "Role", "IsDisabled")
        VALUES ('mentor', 'm@test.invalid', 'M@TEST.INVALID', 'm@test.invalid', 'M@TEST.INVALID', false, false, false, true, 0, 'Mentor', 'Mentor', false),
               ('student', 's@test.invalid', 'S@TEST.INVALID', 's@test.invalid', 'S@TEST.INVALID', false, false, false, true, 0, 'Student', 'Student', false);
        INSERT INTO "Courses" ("Id", "Slug", "Title", "Description", "Topic", "Level", "MentorId", "CurriculumJson", "IsPublished", "IsArchived", "Version", "ModuleCount", "Minutes")
        VALUES (1, 'kept', 'Kept course', 'A course stored by the released schema.', 'Programming', 'Beginner', 'mentor', '{{"modules": []}}', true, false, 1, 0, 0);
        INSERT INTO "Enrollments" ("Id", "CourseId", "StudentId", "Status", "DecisionReason", "RequestedAt")
        VALUES (1, 1, 'student', 'Approved', '', now());
        INSERT INTO "Certificates" ("Id", "EnrollmentId", "FullName", "CourseTitle", "MentorName", "FinalScore", "IssuedAt")
        VALUES ('6f1c8a52-5d0e-4c55-9a43-1f2a7c9b0e11', 1, 'Student', 'Kept course', 'Mentor', 90, now());
        """);

    [Fact]
    public async Task CoursesStoredBeforeTheSummaryGetTheirModulesAndMinutesCounted()
    {
        await using var db = await OldDatabase("20261118100324_AddCourseMedia");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail", "EmailConfirmed", "PhoneNumberConfirmed",
                "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "FullName", "Role", "IsDisabled")
            VALUES ('mentor', 'm@test.invalid', 'M@TEST.INVALID', 'm@test.invalid', 'M@TEST.INVALID', false, false, false, true, 0, 'Mentor', 'Mentor', false);
            INSERT INTO "Courses" ("Id", "Slug", "Title", "Description", "Topic", "Level", "MentorId", "CurriculumJson", "IsPublished", "IsArchived", "Version")
            VALUES (1, 'full', 'Two modules', '', 'Programming', 'Beginner', 'mentor', '{{"modules": [{{"minutes": 90}}, {{"minutes": 45}}]}}', true, false, 1),
                   (2, 'empty', 'No modules yet', '', 'Programming', 'Beginner', 'mentor', '{{}}', false, false, 1);
            """);
        await MigrateTo(db);
        var courses = await db.Courses.OrderBy(c => c.Id).Select(c => new { c.ModuleCount, c.Minutes }).ToListAsync();
        Assert.Equal((2, 135), (courses[0].ModuleCount, courses[0].Minutes));
        Assert.Equal((0, 0), (courses[1].ModuleCount, courses[1].Minutes));
        await MigrateTo(db, Migration.InitialDatabase);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task ACertificateBlocksDeletingItsEnrollmentAndSurvivesTheMigrations()
    {
        await using var db = await OldDatabase(Released);
        await SeedReleasedData(db);
        await MigrateTo(db);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("""DELETE FROM "Enrollments" WHERE "Id" = 1"""));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        Assert.Equal(1, await db.Certificates.CountAsync());
        await MigrateTo(db, Released);
        Assert.Equal(1, await db.Certificates.CountAsync());
    }
}
