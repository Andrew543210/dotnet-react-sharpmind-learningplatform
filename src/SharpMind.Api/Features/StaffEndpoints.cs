using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class StaffEndpoints
{
    public static void MapStaff(this IEndpointRouteBuilder api)
    {
        var staff = api.MapGroup("/staff").WithTags("Studio").RequireRole(AppRoles.Staff);
        staff.MapGet("/courses", Courses);
        staff.MapGet("/enrollments", Enrollments);
        staff.MapPost("/enrollments/{id:int}/decision", Decide);
        staff.MapGet("/submissions", Submissions);
        staff.MapPost("/submissions/{id:guid}/grade", Grade);
    }

    private static Task<PagedList<StaffCourse>> Courses(CurrentUser me, AppDbContext db, CancellationToken aborted, int page = 1) => db.Courses
        .Where(c => c.MentorId == me.Id || me.IsAdmin).OrderBy(c => c.Title).ThenBy(c => c.Id)
        .Select(c => new StaffCourse(c.Id, c.Title, c.IsPublished, c.IsArchived, c.Version, c.Mentor.FullName,
            db.Enrollments.Count(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Approved),
            db.Enrollments.Count(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Pending),
            db.Certificates.Count(x => x.Enrollment.CourseId == c.Id))).ToPage(page, aborted);

    private static Task<PagedList<StaffEnrollment>> Enrollments(CurrentUser me, AppDbContext db, CancellationToken aborted,
        int page = 1, bool all = false) => db.Enrollments
        .Where(e => (e.Course.MentorId == me.Id || me.IsAdmin) && (all || e.Status == EnrollmentStatus.Pending))
        .OrderBy(e => e.RequestedAt).ThenBy(e => e.Id)
        .Select(e => new StaffEnrollment(e.Id, e.CourseId, e.Course.Title, e.Student.FullName, e.Status, e.DecisionReason, e.RequestedAt)).ToPage(page, aborted);

    private static async Task<NoContent> Decide(int id, EnrollmentDecision request, CurrentUser me, AppDbContext db)
    {
        var lookup = await db.Enrollments.AsNoTracking().Where(e => e.Id == id && (e.Course.MentorId == me.Id || me.IsAdmin))
            .Select(e => new { e.CourseId, e.StudentId }).SingleOrDefaultAsync() ?? throw Missing();
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(lookup.CourseId) ?? throw Missing();
        Require(me.Manages(course), "Заявку не знайдено.", 404);
        var enrollment = await db.LockEnrollment(lookup.CourseId, lookup.StudentId) ?? throw Missing();
        if (enrollment.Status == request.Status) return TypedResults.NoContent();
        Require(enrollment.Status == EnrollmentStatus.Pending, "Рішення вже прийнято. Оновіть список.", 409);
        var reason = request.Reason.Trim();
        if (request.Status == EnrollmentStatus.Rejected)
            Require(reason.Length >= 10, "Поясніть причину відмови (від 10 символів).");
        else
            Require(!course.IsArchived && Curriculum.FromJson(course.CurriculumJson).Validate() is null, "Курс має бути повним і не архівованим.", 409);
        enrollment.Status = request.Status;
        enrollment.DecisionReason = reason;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

    private static async Task<PagedList<StaffSubmission>> Submissions(CurrentUser me, AppDbContext db, CancellationToken aborted, int page = 1, bool all = false)
    {
        var works = await db.Submissions
            .Where(s => (s.Enrollment.Course.MentorId == me.Id || me.IsAdmin) && (all || s.Grade == null))
            .OrderBy(s => s.Grade != null).ThenBy(s => s.SubmittedAt).ThenBy(s => s.Id)
            .Select(s => new StaffSubmission(s.Id, s.ModuleKey, "", s.Answer, s.Grade, s.Feedback, LearningService.Rubric(s.RubricJson), s.SubmittedAt,
                s.Enrollment.CourseId, s.Enrollment.Course.Title, s.Enrollment.Student.FullName)).ToPage(page, aborted);
        // The titles live inside the programmes, and one programme serves every work of its course.
        var courseIds = works.Items.Select(s => s.CourseId).Distinct().ToArray();
        var programmes = await db.Courses.Where(c => courseIds.Contains(c.Id)).Select(c => new { c.Id, c.CurriculumJson })
            .ToDictionaryAsync(c => c.Id, c => Curriculum.FromJson(c.CurriculumJson), aborted);
        return works with { Items = [.. works.Items.Select(s => s with { ModuleTitle = programmes[s.CourseId].FindModule(s.ModuleKey)?.Title ?? s.ModuleKey })] };
    }

    private static async Task<NoContent> Grade(Guid id, GradeRequest request, CurrentUser me, AppDbContext db, TimeProvider clock)
    {
        var feedback = request.Feedback.Trim();
        Require(feedback.Length >= 20, "Додайте змістовний відгук (від 20 символів).");
        var lookup = await db.Submissions.AsNoTracking().Where(s => s.Id == id && (s.Enrollment.Course.MentorId == me.Id || me.IsAdmin))
            .Select(s => new { s.Enrollment.CourseId, s.Enrollment.StudentId }).SingleOrDefaultAsync() ?? throw Missing();
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(lookup.CourseId) ?? throw Missing();
        Require(me.Manages(course), "Роботу не знайдено.", 404);
        _ = await db.LockEnrollment(lookup.CourseId, lookup.StudentId) ?? throw Missing();
        var submission = await db.Submissions.SingleAsync(s => s.Id == id);
        int[] rubric = [request.Correctness, request.Reasoning, request.Testing, request.Clarity];
        if (submission.Grade is not null)
        {
            Require(submission.Feedback == feedback && LearningService.Rubric(submission.RubricJson).SequenceEqual(rubric),
                "Роботу вже оцінено. Збережену оцінку не можна перезаписати.", 409);
            return TypedResults.NoContent();
        }
        submission.Grade = rubric.Sum();
        submission.Feedback = feedback;
        submission.RubricJson = JsonSerializer.Serialize(rubric);
        submission.GradedAt = clock.UtcNow();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }
}
