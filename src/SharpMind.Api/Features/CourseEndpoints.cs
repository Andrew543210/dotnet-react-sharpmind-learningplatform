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

    // One projection serves the catalog, the course page and the dashboard, so a card never loads the programme.
    private static readonly Expression<Func<Course, CourseCard>> CardSelector = c => new CourseCard(c.Id, c.Slug, c.Title,
        c.Description, c.Topic, c.Level, c.Mentor.FullName, c.ModuleCount, c.Minutes, c.IsPublished, c.IsArchived, c.Version);
}
