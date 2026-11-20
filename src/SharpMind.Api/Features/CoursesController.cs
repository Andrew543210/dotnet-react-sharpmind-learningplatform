using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Route("api/courses")]
public sealed class CoursesController(AppDbContext db, LearningService learning) : ApiController
{
    private const int CatalogPageSize = 12;

    [AllowAnonymous, HttpGet]
    public Task<PagedList<CourseCard>> Catalog([FromQuery] string? search, [FromQuery] string? topic, [FromQuery] string? level,
        [FromQuery] string sort = "title", [FromQuery] int page = 1)
    {
        Require((search?.Length ?? 0) <= TextSearch.MaxLength, "Невірні параметри пошуку.");
        var query = db.Courses.Where(c => c.IsPublished && !c.IsArchived);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = TextSearch.Anywhere(search);
            query = query.Where(c => EF.Functions.ILike(c.Title, pattern, TextSearch.Escape));
        }
        if (!string.IsNullOrEmpty(topic)) query = query.Where(c => c.Topic == topic);
        if (!string.IsNullOrEmpty(level)) query = query.Where(c => c.Level == level);
        return PageOf(Sorted(query, sort).Select(CardSelector), page, CatalogPageSize);
    }

    // The id ends every order, so courses with the same title or popularity keep one place across pages.
    private IQueryable<Course> Sorted(IQueryable<Course> courses, string sort) => sort switch
    {
        "title" => courses.OrderBy(c => c.Title).ThenBy(c => c.Id),
        "newest" => courses.OrderByDescending(c => c.Id),
        "popular" => courses.OrderByDescending(c => db.Enrollments.Count(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Approved))
            .ThenBy(c => c.Title).ThenBy(c => c.Id),
        _ => throw new RuleException(400, "Невірні параметри пошуку.")
    };

    [AllowAnonymous, HttpGet("rules")]
    public PassRules Rules() => LearningRules.Public;

    [AllowAnonymous, HttpGet("{id:int}")]
    public async Task<CourseDetails> Details(int id)
    {
        var course = await db.Courses.Where(c => c.Id == id).Select(c => new { c.MentorId, c.CurriculumJson }).SingleOrDefaultAsync(Aborted) ?? throw Missing();
        var card = await db.Courses.Where(c => c.Id == id).Select(CardSelector).SingleAsync(Aborted);
        var enrollment = await db.Enrollments.Where(e => e.CourseId == id && e.StudentId == VisitorId)
            .Select(e => new EnrollmentState(e.Id, e.Status, e.DecisionReason)).SingleOrDefaultAsync(Aborted);
        var isPublic = card.IsPublished && !card.IsArchived;
        var isStudent = enrollment?.Status == EnrollmentStatus.Approved;
        Require(isPublic || isStudent || course.MentorId == VisitorId || IsAdmin, "Курс недоступний.", 404);
        var content = Curriculum.FromJson(course.CurriculumJson);
        return new(card, content.Outcomes, content.Prerequisites, ModuleOutline.Of(content), enrollment,
            isStudent ? await learning.Status(enrollment!.Id, content, Aborted) : null, LearningRules.Public);
    }

    [Authorize(Roles = AppRoles.Student), HttpPost("{id:int}/enroll")]
    public async Task<EnrollmentCreated> Enroll(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(id) ?? throw Missing();
        Require(course.IsPublished && !course.IsArchived, "Курс більше не приймає заявки.", 409);
        var enrollment = await db.Enrollments.SingleOrDefaultAsync(e => e.CourseId == id && e.StudentId == UserId, Aborted);
        if (enrollment is null)
        {
            enrollment = new Enrollment { CourseId = id, StudentId = UserId, RequestedAt = Now };
            db.Enrollments.Add(enrollment);
        }
        else if (enrollment.Status == EnrollmentStatus.Rejected)
        {
            enrollment.Status = EnrollmentStatus.Pending;
            enrollment.DecisionReason = "";
            enrollment.RequestedAt = Now;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(enrollment.Id, enrollment.Status);
    }

    [Authorize(Roles = AppRoles.Student), HttpGet("mine")]
    public async Task<IEnumerable<MyCourse>> Mine()
    {
        var mine = db.Enrollments.Where(e => e.StudentId == UserId);
        // The programme is read only where progress is shown; pending and rejected requests need just the card.
        var enrollments = await mine.OrderByDescending(e => e.RequestedAt).ThenBy(e => e.Id).Select(e => new
        {
            e.Id,
            e.CourseId,
            e.Status,
            e.DecisionReason,
            Programme = e.Status == EnrollmentStatus.Approved ? e.Course.CurriculumJson : null
        }).ToListAsync(Aborted);
        var cards = await mine.Select(e => e.Course).Select(CardSelector).ToDictionaryAsync(c => c.Id, Aborted);
        var statuses = await learning.Statuses(enrollments.Where(e => e.Programme is not null)
            .Select(e => (e.Id, Curriculum.FromJson(e.Programme!))).ToArray(), Aborted);
        // The dashboard needs only the summary; answers and attempt history stay on the course pages.
        return enrollments.Select(e => new MyCourse(cards[e.CourseId], e.Status, e.DecisionReason,
            statuses.TryGetValue(e.Id, out var s) ? new ProgressSummary(s.Progress, s.CertificateId) : null));
    }

    [Authorize(Roles = AppRoles.Student), HttpGet("{id:int}/ranking")]
    public async Task<IEnumerable<RankingRow>> Ranking(int id)
    {
        Require(await db.Enrollments.AnyAsync(e => e.CourseId == id && e.StudentId == UserId && e.Status == EnrollmentStatus.Approved, Aborted), "Доступ відсутній.", 404);
        // Points are the best score of every test plus the best grade of every practice, summed per learner in one query.
        var rows = await db.Database.SqlQuery<LearnerPoints>($"""
            SELECT e."Id" AS "EnrollmentId", e."StudentId" = {UserId} AS "IsMe",
                COALESCE((SELECT SUM(best) FROM (SELECT MAX(a."Score") AS best FROM "QuizAttempts" a
                    WHERE a."EnrollmentId" = e."Id" GROUP BY a."AssessmentKey") q), 0)::integer
                + COALESCE((SELECT SUM(best) FROM (SELECT MAX(s."Grade") AS best FROM "Submissions" s
                    WHERE s."EnrollmentId" = e."Id" AND s."Grade" IS NOT NULL GROUP BY s."ModuleKey") p), 0)::integer AS "Points"
            FROM "Enrollments" e
            WHERE e."CourseId" = {id} AND e."Status" = {EnrollmentStatus.Approved}
            ORDER BY "Points" DESC, e."Id"
            LIMIT 100
            """).ToListAsync(Aborted);
        return rows.Select((e, i) => new RankingRow(i + 1, $"Учасник {e.EnrollmentId:D4}", e.IsMe, e.Points));
    }

    // One projection serves the catalog, the course page and the dashboard, so a card never loads the programme.
    private static readonly Expression<Func<Course, CourseCard>> CardSelector = c => new CourseCard(c.Id, c.Slug, c.Title,
        c.Description, c.Topic, c.Level, c.Mentor.FullName, c.ModuleCount, c.Minutes, c.IsPublished, c.IsArchived, c.Version);
}

public sealed record LearnerPoints(int EnrollmentId, bool IsMe, int Points);
