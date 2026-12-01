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
        learning.MapGet("/quizzes/{key}", Quiz);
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

    private static async Task<QuizPage> Quiz(int courseId, string key,
        CurrentUser me, AppDbContext db, LearningService learning, CancellationToken aborted)
    {
        var (enrollment, content) = await Open(db, await FindEnrollment(db, me, courseId, aborted), aborted);
        var questions = Questions(content, key, enrollment.Id);
        var status = await learning.Status(enrollment.Id, content, cancellationToken: aborted);
        RequireUnlocked(key, status);
        return new(key, LearningRules.PassScore(key), LearningRules.DailyAttempts(key), LearningRules.QuizCooldownSeconds,
            questions.Select(q => new QuizQuestion(q.Id, q.Text, q.Options)), status.Attempts.Where(a => a.AssessmentKey == key));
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

    private static Question[] Questions(Curriculum content, string key, int enrollmentId)
    {
        var questions = key == Curriculum.FinalKey ? content.FinalQuestions : content.FindModule(key)?.Questions ?? throw Missing();
        return [.. questions.Select(q => q.ShownTo(enrollmentId))];
    }

    private static void RequireUnlocked(string key, LearningStatus status) =>
        Require(key != Curriculum.FinalKey || status.FinalUnlocked, "Спочатку завершіть усі модулі.", 409);
}
