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
    }

    private static Task<PagedList<CourseCard>> Catalog(AppDbContext db, CancellationToken aborted,
        string? search = null, string? topic = null, string? level = null, int page = 1)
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
        return query.OrderBy(c => c.Title).ThenBy(c => c.Id).Select(CardSelector).ToPage(page, aborted, CatalogPageSize);
    }

    // One projection serves the catalog, the course page and the dashboard, so a card never loads the programme.
    private static readonly Expression<Func<Course, CourseCard>> CardSelector = c => new CourseCard(c.Id, c.Slug, c.Title,
        c.Description, c.Topic, c.Level, c.Mentor.FullName, c.ModuleCount, c.Minutes, c.IsPublished, c.IsArchived, c.Version);
}
