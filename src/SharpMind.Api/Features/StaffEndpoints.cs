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
        staff.MapGet("/enrollments", Enrollments);
        staff.MapPost("/enrollments/{id:int}/decision", Decide);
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
}
