using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

// Each test builds the schema of an older release in its own database, stores data the way that release did,
// and checks that the next migrations keep it both ways.
public sealed class MigrationTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private async Task<AppDbContext> OldDatabase(string migration)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(await f.EmptyDatabase()).Options);
        await db.GetService<IMigrator>().MigrateAsync(migration);
        return db;
    }

    private static Task MigrateTo(AppDbContext db, string? migration = null) => db.GetService<IMigrator>().MigrateAsync(migration);

    [Fact]
    public async Task CoursesStoredBeforeTheSummaryGetTheirModulesAndMinutesCounted()
    {
        await using var db = await OldDatabase("20261118100324_AddCourseMedia");
        // Raw SQL goes through string.Format, so the JSON braces are doubled.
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
}
