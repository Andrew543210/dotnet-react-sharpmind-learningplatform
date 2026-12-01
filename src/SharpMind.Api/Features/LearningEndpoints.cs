using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class LearningEndpoints
{
    public static void MapLearning(this IEndpointRouteBuilder api)
    {
        var learning = api.MapGroup("/learning/{courseId:int}").WithTags("Learning").RequireRole(AppRoles.Student);
        learning.MapGet("/modules/{key}", Module);
        learning.MapPost("/modules/{key}/complete", Complete);
    }

    private static async Task<ModulePage> Module(int courseId, string key,
        CurrentUser me, AppDbContext db, LearningService learning, CancellationToken aborted)
    {
        var (enrollment, content) = await Open(db, await FindEnrollment(db, me, courseId, aborted), aborted);
        var module = content.FindModule(key) ?? throw Missing();
        return new(module.Key, module.Title, module.Lesson, module.Practice, new(courseId, enrollment.Course.Title),
            ModuleOutline.Of(content), LearningRules.Public, await learning.Status(enrollment.Id, content, key, aborted));
    }

    private static async Task<NoContent> Complete(int courseId, string key, CurrentUser me, AppDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Open(db, await db.LockEnrollment(courseId, me.Id));
        Require(content.FindModule(key) is not null, "Модуль не знайдено.", 404);
        if (!await db.LessonCompletions.AnyAsync(x => x.EnrollmentId == enrollment.Id && x.ModuleKey == key))
            db.LessonCompletions.Add(new LessonCompletion { EnrollmentId = enrollment.Id, ModuleKey = key });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

    private static Task<Enrollment?> FindEnrollment(AppDbContext db, CurrentUser me, int courseId, CancellationToken aborted) =>
        db.Enrollments.SingleOrDefaultAsync(e => e.CourseId == courseId && e.StudentId == me.Id, aborted);

    // Only an approved student gets the programme; for anyone else it does not exist.
    private static async Task<(Enrollment Enrollment, Curriculum Content)> Open(AppDbContext db, Enrollment? enrollment, CancellationToken aborted = default)
    {
        if (enrollment?.Status != EnrollmentStatus.Approved) throw Missing();
        await db.Entry(enrollment).Reference(e => e.Course).LoadAsync(aborted);
        return (enrollment, Curriculum.FromJson(enrollment.Course.CurriculumJson));
    }
}
