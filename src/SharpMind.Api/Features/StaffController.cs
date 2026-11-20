using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Authorize(Roles = AppRoles.Staff), Route("api/staff")]
public sealed class StaffController(AppDbContext db) : ApiController
{
    private IQueryable<Course> Owned => db.Courses.Where(c => c.MentorId == UserId || IsAdmin);

    [HttpGet("courses")]
    public Task<PagedList<StaffCourse>> Courses([FromQuery] int page = 1) => PageOf(Owned.OrderBy(c => c.Title).ThenBy(c => c.Id)
        .Select(c => new StaffCourse(c.Id, c.Title, c.IsPublished, c.IsArchived, c.Version, c.Mentor.FullName,
            db.Enrollments.Count(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Approved),
            db.Enrollments.Count(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Pending),
            db.Certificates.Count(x => x.Enrollment.CourseId == c.Id))), page);

    [HttpGet("courses/{id:int}")]
    public async Task<EditableCourse> Course(int id)
    {
        var course = await Owned.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, Aborted) ?? throw Missing();
        return new(course.Id, course.Slug, course.Title, course.Description, course.Topic, course.Level, course.IsPublished, course.IsArchived,
            course.Version, course.MentorId, Curriculum.FromJson(course.CurriculumJson), await db.HasStudents(id, Aborted));
    }

    [HttpPost("courses")]
    public async Task<CreatedNumber> Create(CourseRequest request)
    {
        RequireValid(request.Content.CheckDraft());
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockUser(UserId);
        Require(await IsActiveStaff(UserId), "Для цієї дії немає доступу.", 403);
        var course = new Course { MentorId = UserId };
        Apply(request, course);
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(course.Id);
    }

    [HttpPut("courses/{id:int}")]
    public async Task<IActionResult> Update(int id, CourseRequest request)
    {
        RequireValid(request.Content.CheckDraft());
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await LockOwned(id, request.Version);
        var changed = Curriculum.FromJson(course.CurriculumJson).ToJson() != request.Content.ToJson();
        var moduleKeys = request.Content.Modules.Select(m => m.Key).ToArray();
        Require(!await db.CourseMedia.AnyAsync(m => m.CourseId == id && !moduleKeys.Contains(m.ModuleKey), Aborted),
            "Перед видаленням модуля видаліть його медіаматеріали.", 409);
        Require(!changed || !await db.HasStudents(id, Aborted), "За цим курсом уже навчаються. Створіть новий курс для зміненої програми.", 409);
        if (course.IsPublished) RequireValid(request.Content.Validate());
        Apply(request, course);
        course.Version++;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpPost("courses/{id:int}/publish")]
    public async Task<IActionResult> Publish(int id, [FromQuery] int version, [FromQuery] bool published)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await LockOwned(id, version);
        Require(!course.IsArchived, "Спочатку відновіть курс з архіву.", 409);
        if (published)
        {
            RequireValid(Curriculum.FromJson(course.CurriculumJson).Validate());
            Require(await IsActiveStaff(course.MentorId), "Призначте активного ментора перед публікацією.", 409);
        }
        course.IsPublished = published;
        course.Version++;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpPost("courses/{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, [FromQuery] int version, [FromQuery] bool archived)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await LockOwned(id, version);
        if (!archived)
        {
            // A restored course counts again for its mentor, so the mentor must still be active staff, checked under their lock.
            await db.LockUser(course.MentorId);
            Require(await IsActiveStaff(course.MentorId), "Призначте активного ментора перед відновленням курсу.", 409);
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
        return NoContent();
    }

    [HttpGet("enrollments")]
    public Task<PagedList<StaffEnrollment>> Enrollments([FromQuery] int page = 1, [FromQuery] bool all = false) => PageOf(db.Enrollments
        .Where(e => (e.Course.MentorId == UserId || IsAdmin) && (all || e.Status == EnrollmentStatus.Pending))
        .OrderBy(e => e.RequestedAt).ThenBy(e => e.Id)
        .Select(e => new StaffEnrollment(e.Id, e.CourseId, e.Course.Title, e.Student.FullName, e.Status, e.DecisionReason, e.RequestedAt)), page);

    [HttpPost("enrollments/{id:int}/decision")]
    public async Task<IActionResult> Decide(int id, EnrollmentDecision request)
    {
        var lookup = await db.Enrollments.AsNoTracking().Where(e => e.Id == id && (e.Course.MentorId == UserId || IsAdmin))
            .Select(e => new { e.CourseId, e.StudentId }).SingleOrDefaultAsync(Aborted) ?? throw Missing();
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(lookup.CourseId) ?? throw Missing();
        RequireOwner(course, "Заявку не знайдено.");
        var enrollment = await db.LockEnrollment(lookup.CourseId, lookup.StudentId) ?? throw Missing();
        if (enrollment.Status == request.Status) return NoContent();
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
        return NoContent();
    }

    [HttpGet("submissions")]
    public Task<PagedList<StaffSubmission>> Submissions([FromQuery] int page = 1, [FromQuery] bool all = false) => PageOf(db.Submissions
        .Where(s => (s.Enrollment.Course.MentorId == UserId || IsAdmin) && (all || s.Grade == null))
        .OrderBy(s => s.Grade != null).ThenBy(s => s.SubmittedAt).ThenBy(s => s.Id)
        .Select(s => new StaffSubmission(s.Id, s.ModuleKey, s.Answer, s.Grade, s.Feedback, LearningService.Rubric(s.RubricJson), s.SubmittedAt,
            s.Enrollment.CourseId, s.Enrollment.Course.Title, s.Enrollment.Student.FullName)), page);

    [HttpPost("submissions/{id:guid}/grade")]
    public async Task<IActionResult> Grade(Guid id, GradeRequest request)
    {
        var feedback = request.Feedback.Trim();
        Require(feedback.Length >= 20, "Додайте змістовний відгук (від 20 символів).");
        var lookup = await db.Submissions.AsNoTracking().Where(s => s.Id == id && (s.Enrollment.Course.MentorId == UserId || IsAdmin))
            .Select(s => new { s.Enrollment.CourseId, s.Enrollment.StudentId }).SingleOrDefaultAsync(Aborted) ?? throw Missing();
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(lookup.CourseId) ?? throw Missing();
        RequireOwner(course, "Роботу не знайдено.");
        _ = await db.LockEnrollment(lookup.CourseId, lookup.StudentId) ?? throw Missing();
        var submission = await db.Submissions.SingleAsync(s => s.Id == id, Aborted);
        int[] rubric = [request.Correctness, request.Reasoning, request.Testing, request.Clarity];
        if (submission.Grade is not null)
        {
            Require(submission.Feedback == feedback && LearningService.Rubric(submission.RubricJson).SequenceEqual(rubric),
                "Роботу вже оцінено. Збережену оцінку не можна перезаписати.", 409);
            return NoContent();
        }
        submission.Grade = rubric.Sum();
        submission.Feedback = feedback;
        submission.RubricJson = JsonSerializer.Serialize(rubric);
        submission.GradedAt = Now;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    private async Task<Course> LockOwned(int id, int version)
    {
        var course = await db.LockCourse(id) ?? throw Missing();
        RequireOwner(course, "Курс не знайдено.");
        Require(course.Version == version, "Курс уже змінено. Оновіть сторінку.", 409);
        return course;
    }

    private Task<bool> IsActiveStaff(string userId) => db.Users.Where(u => u.Id == userId).AnyAsync(AppRoles.ActiveStaff, Aborted);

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
