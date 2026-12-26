using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class CourseEndpoints
{
    private const int CatalogPageSize = 12;

    public static void MapCourses(this IEndpointRouteBuilder api)
    {
        var courses = api.MapGroup("/courses").WithTags("Courses");
        courses.MapGet("", Catalog).AllowAnonymous();
        courses.MapGet("/rules", () => LearningRules.Public).AllowAnonymous();
        courses.MapGet("/{id:int}", Details).AllowAnonymous();
        courses.MapGet("/mine", Mine).RequireRole(AppRoles.Student);
        courses.MapPost("/{id:int}/enroll", Enroll).RequireRole(AppRoles.Student);
        courses.MapGet("/{id:int}/ranking", Ranking).RequireRole(AppRoles.Student);
    }

    private static Task<PagedList<CourseCard>> Catalog(AppDbContext db, CancellationToken aborted,
        string? search = null, string? topic = null, string? level = null, string sort = "title", int page = 1)
    {
        Require((search?.Length ?? 0) <= TextSearch.MaxLength, "Невірні параметри пошуку.");
        var query = db.Courses.Where(Course.IsPublic);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = TextSearch.Anywhere(search);
            query = query.Where(c => EF.Functions.ILike(c.Title, pattern, TextSearch.Escape));
        }
        if (!string.IsNullOrEmpty(topic)) query = query.Where(c => c.Topic == topic);
        if (!string.IsNullOrEmpty(level)) query = query.Where(c => c.Level == level);
        return Sorted(db, query, sort).Select(CardSelector).ToPage(page, aborted, CatalogPageSize);
    }

    // The id ends every order, so courses with the same title or popularity keep one place across pages.
    private static IQueryable<Course> Sorted(AppDbContext db, IQueryable<Course> courses, string sort) => sort switch
    {
        "title" => courses.OrderBy(c => c.Title).ThenBy(c => c.Id),
        "newest" => courses.OrderByDescending(c => c.Id),
        "popular" => courses.OrderByDescending(c => db.Enrollments.Count(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Approved))
            .ThenBy(c => c.Title).ThenBy(c => c.Id),
        _ => throw new RuleException(400, "Невірні параметри пошуку.")
    };

    private static async Task<CourseDetails> Details(int id, CurrentUser me, AppDbContext db, LearningService learning, CancellationToken aborted)
    {
        var course = await db.Courses.Where(c => c.Id == id).Select(c => new { c.MentorId, c.CurriculumJson }).SingleOrDefaultAsync(aborted) ?? throw Missing();
        var card = await db.Courses.Where(c => c.Id == id).Select(CardSelector).SingleAsync(aborted);
        var enrollment = await db.Enrollments.Where(e => e.CourseId == id && e.StudentId == me.VisitorId)
            .Select(e => new EnrollmentState(e.Id, e.Status, e.DecisionReason)).SingleOrDefaultAsync(aborted);
        var isPublic = card.IsPublished && !card.IsArchived;
        var isStudent = enrollment?.Status == EnrollmentStatus.Approved;
        // Whoever applied keeps the page of a hidden or archived course, because it shows the decision.
        Require(isPublic || enrollment is not null || course.MentorId == me.VisitorId || me.IsAdmin, "Курс недоступний.", 404);
        var content = Curriculum.FromJson(course.CurriculumJson);
        return new(card, content.Outcomes, content.Prerequisites, ModuleOutline.Of(content), enrollment,
            isStudent ? await learning.Status(enrollment!.Id, content, cancellationToken: aborted) : null, LearningRules.Public);
    }

    private static async Task<EnrollmentCreated> Enroll(int id, CurrentUser me, AppDbContext db, TimeProvider clock)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(id) ?? throw Missing();
        Require(course.IsPublished && !course.IsArchived, "Курс більше не приймає заявки.", 409);
        var enrollment = await db.Enrollments.SingleOrDefaultAsync(e => e.CourseId == id && e.StudentId == me.Id);
        if (enrollment is null)
        {
            enrollment = new Enrollment { CourseId = id, StudentId = me.Id, RequestedAt = clock.UtcNow() };
            db.Enrollments.Add(enrollment);
        }
        else if (enrollment.Status == EnrollmentStatus.Rejected)
        {
            enrollment.Status = EnrollmentStatus.Pending;
            enrollment.DecisionReason = "";
            enrollment.RequestedAt = clock.UtcNow();
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(enrollment.Id, enrollment.Status);
    }

    private static async Task<IEnumerable<MyCourse>> Mine(CurrentUser me, AppDbContext db, LearningService learning, CancellationToken aborted)
    {
        var mine = db.Enrollments.Where(e => e.StudentId == me.Id);
        // The programme is read only where progress is shown; pending and rejected requests need just the card.
        var enrollments = await mine.OrderByDescending(e => e.RequestedAt).ThenBy(e => e.Id).Select(e => new
        {
            e.Id,
            e.CourseId,
            e.Status,
            e.DecisionReason,
            Programme = e.Status == EnrollmentStatus.Approved ? e.Course.CurriculumJson : null
        }).ToListAsync(aborted);
        var cards = await mine.Select(e => e.Course).Select(CardSelector).ToDictionaryAsync(c => c.Id, aborted);
        var statuses = await learning.Statuses(enrollments.Where(e => e.Programme is not null)
            .Select(e => (e.Id, Curriculum.FromJson(e.Programme!))).ToArray(), cancellationToken: aborted);
        // The dashboard needs only the summary; answers and attempt history stay on the course pages.
        return enrollments.Select(e => new MyCourse(cards[e.CourseId], e.Status, e.DecisionReason,
            statuses.TryGetValue(e.Id, out var s) ? new ProgressSummary(s.Progress, s.CertificateId) : null));
    }

    private static async Task<IEnumerable<RankingRow>> Ranking(int id, CurrentUser me, AppDbContext db, CancellationToken aborted)
    {
        Require(await db.Enrollments.AnyAsync(e => e.CourseId == id && e.StudentId == me.Id && e.Status == EnrollmentStatus.Approved, aborted), "Доступ відсутній.", 404);
        // Points are the best score of every test plus the best grade of every practice, summed per learner in one query.
        var rows = await db.Database.SqlQuery<LearnerPoints>($"""
            SELECT e."Id" AS "EnrollmentId", e."StudentId" = {me.Id} AS "IsMe",
                COALESCE((SELECT SUM(best) FROM (SELECT MAX(a."Score") AS best FROM "QuizAttempts" a
                    WHERE a."EnrollmentId" = e."Id" GROUP BY a."AssessmentKey") q), 0)::integer
                + COALESCE((SELECT SUM(best) FROM (SELECT MAX(s."Grade") AS best FROM "Submissions" s
                    WHERE s."EnrollmentId" = e."Id" AND s."Grade" IS NOT NULL GROUP BY s."ModuleKey") p), 0)::integer AS "Points"
            FROM "Enrollments" e
            WHERE e."CourseId" = {id} AND e."Status" = {EnrollmentStatus.Approved}
            ORDER BY "Points" DESC, e."Id"
            LIMIT 100
            """).ToListAsync(aborted);
        return rows.Select((e, i) => new RankingRow(i + 1, $"Учасник {e.EnrollmentId:D4}", e.IsMe, e.Points));
    }

    // One projection serves the catalog, the course page and the dashboard, so a card never loads the programme.
    private static readonly Expression<Func<Course, CourseCard>> CardSelector = c => new CourseCard(c.Id, c.Slug, c.Title,
        c.Description, c.Topic, c.Level, c.Mentor.FullName, c.ModuleCount, c.Minutes, c.IsPublished, c.IsArchived, c.Version);
}

public sealed record LearnerPoints(int EnrollmentId, bool IsMe, int Points);
