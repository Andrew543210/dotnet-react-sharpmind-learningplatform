using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class AdminEndpoints
{
    public static void MapAdmin(this IEndpointRouteBuilder api)
    {
        var admin = api.MapGroup("/admin").WithTags("Administration").RequireRole(AppRoles.Admin);
        admin.MapGet("/users", Users);
    }

    private static Task<PagedList<UserAccount>> Users(AppDbContext db, CancellationToken aborted, string? search = null, int page = 1)
    {
        Require((search?.Length ?? 0) <= TextSearch.MaxLength, "Невірні параметри пошуку.");
        var query = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = TextSearch.Anywhere(search);
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern, TextSearch.Escape) || EF.Functions.ILike(u.Email!, pattern, TextSearch.Escape));
        }
        return query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new UserAccount(u.Id, u.FullName, u.Email, u.Role, u.IsDisabled)).ToPage(page, aborted);
    }
}
