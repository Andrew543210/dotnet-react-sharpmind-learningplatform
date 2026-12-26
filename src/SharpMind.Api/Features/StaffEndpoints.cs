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
        staff.MapGet("/courses/{id:int}", Course);
        staff.MapPost("/courses", Create);
        staff.MapPut("/courses/{id:int}", Update);
        staff.MapPost("/courses/{id:int}/publish", Publish);
        staff.MapPost("/courses/{id:int}/archive", Archive);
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

    private static async Task<EditableCourse> Course(int id, CurrentUser me, AppDbContext db, CancellationToken aborted)
    {
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && (c.MentorId == me.Id || me.IsAdmin), aborted) ?? throw Missing();
        return new(course.Id, course.Slug, course.Title, course.Description, course.Topic, course.Level, course.IsPublished, course.IsArchived,
            course.Version, course.MentorId, Curriculum.FromJson(course.CurriculumJson), await db.HasStudents(id, aborted));
    }

    private static async Task<CreatedNumber> Create(CourseRequest request, CurrentUser me, AppDbContext db)
    {
        RequireValid(request.Content.CheckDraft());
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockUser(me.Id);
        Require(await IsActiveStaff(db, me.Id), "Для цієї дії немає доступу.", 403);
        await RequireFreeCode(db, request.Slug);
        var course = new Course { MentorId = me.Id };
        Apply(request, course);
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(course.Id);
    }

    private static async Task<NoContent> Update(int id, CourseRequest request, CurrentUser me, AppDbContext db)
    {
        RequireValid(request.Content.CheckDraft());
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await LockOwned(db, me, id, request.Version);
        var changed = Curriculum.FromJson(course.CurriculumJson).ToJson() != request.Content.ToJson();
        var moduleKeys = request.Content.Modules.Select(m => m.Key).ToArray();
        Require(!await db.CourseMedia.AnyAsync(m => m.CourseId == id && !moduleKeys.Contains(m.ModuleKey)),
            "Перед видаленням модуля видаліть його медіаматеріали.", 409);
        Require(!changed || !await db.HasStudents(id), "За цим курсом уже навчаються. Створіть новий курс для зміненої програми.", 409);
        if (course.IsPublished) RequireValid(request.Content.Validate());
        await RequireFreeCode(db, request.Slug, id);
        Apply(request, course);
        course.Version++;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> Publish(int id, int version, bool published, CurrentUser me, AppDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await LockOwned(db, me, id, version);
        Require(!course.IsArchived, "Спочатку відновіть курс з архіву.", 409);
        if (published)
        {
            RequireValid(Curriculum.FromJson(course.CurriculumJson).Validate());
            Require(await IsActiveStaff(db, course.MentorId), "Призначте активного ментора перед публікацією.", 409);
        }
        course.IsPublished = published;
        course.Version++;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> Archive(int id, int version, bool archived, CurrentUser me, AppDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await LockOwned(db, me, id, version);
        if (!archived)
        {
            // A restored course counts again for its mentor, so the mentor must still be active staff, checked under their lock.
            await db.LockUser(course.MentorId);
            Require(await IsActiveStaff(db, course.MentorId), "Призначте активного ментора перед відновленням курсу.", 409);
        }
        course.IsArchived = archived;
        course.IsPublished = false;
        course.Version++;
        // An archived course can never approve pending requests, so students get a decision instead of waiting forever.
        if (archived)
            await db.Enrollments.Where(e => e.CourseId == id && e.Status == EnrollmentStatus.Pending).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EnrollmentStatus.Rejected)
                .SetProperty(e => e.DecisionReason, "Курс перенесено в архів, тому він більше не приймає заявки."));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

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

    private static async Task RequireFreeCode(AppDbContext db, string slug, int courseId = 0) =>
        Require(!await db.Courses.AnyAsync(c => c.Slug == slug && c.Id != courseId), $"Код курсу «{slug}» уже зайнятий. Оберіть інший.", 409);

    private static async Task<Course> LockOwned(AppDbContext db, CurrentUser me, int id, int version)
    {
        var course = await db.LockCourse(id) ?? throw Missing();
        Require(me.Manages(course), "Курс не знайдено.", 404);
        Require(course.Version == version, "Курс уже змінено. Оновіть сторінку.", 409);
        return course;
    }

    private static Task<bool> IsActiveStaff(AppDbContext db, string userId) => db.Users.Where(u => u.Id == userId).AnyAsync(AppRoles.ActiveStaff);

    private static void Apply(CourseRequest request, Course course)
    {
        course.Slug = request.Slug;
        course.Title = request.Title.Trim();
        course.Description = request.Description.Trim();
        course.Topic = request.Topic;
        course.Level = request.Level;
        course.SetCurriculum(request.Content);
    }
}
