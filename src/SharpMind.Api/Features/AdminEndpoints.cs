using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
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
        admin.MapPut("/users/{id}", UpdateUser);
        admin.MapGet("/mentors", Mentors);
        admin.MapPost("/courses/{id:int}/mentor", AssignMentor);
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

    private static async Task<NoContent> UpdateUser(string id, UserUpdate request,
        CurrentUser me, AppDbContext db, UserManager<AppUser> users)
    {
        Require(id != me.Id, "Не можна змінювати власні права або блокувати себе.", 409);
        // Both accounts are locked in one order, so two admins changing each other, or a course assigned to this mentor
        // meanwhile, wait for one another instead of each passing its checks on old data.
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var account in new[] { id, me.Id }.Order(StringComparer.Ordinal)) await db.LockUser(account);
        Require(await db.Users.AnyAsync(u => u.Id == me.Id && u.Role == AppRoles.Admin && !u.IsDisabled), "Ваші права вже змінено. Оновіть сторінку.", 403);
        var user = await users.FindByIdAsync(id) ?? throw Missing();
        // The form says which rights it was opened with, so an old one cannot undo a change its admin has not seen.
        Require(user.Role == request.PreviousRole && user.IsDisabled == request.WasDisabled, "Права цього користувача вже змінено. Оновіть сторінку.", 409);
        var staysActiveStaff = AppRoles.IsStaff(request.Role) && !request.IsDisabled;
        Require(staysActiveStaff || !await db.Courses.AnyAsync(c => c.MentorId == id && !c.IsArchived),
            "Спочатку перепризначте або архівуйте курси цього ментора.", 409);
        user.Role = request.Role;
        user.IsDisabled = request.IsDisabled;
        // One write saves the change with a new stamp, so the account's sessions end together with it.
        Require((await users.UpdateSecurityStampAsync(user)).Succeeded, "Не вдалося змінити обліковий запис.", 409);
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

    private static Task<List<MentorOption>> Mentors(AppDbContext db, CancellationToken aborted) => db.Users.Where(AppRoles.ActiveStaff)
        .OrderBy(u => u.FullName).ThenBy(u => u.Id).Select(u => new MentorOption(u.Id, u.FullName)).ToListAsync(aborted);

    private static async Task<NoContent> AssignMentor(int id, AssignmentRequest request, AppDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(id) ?? throw Missing();
        Require(course.Version == request.Version, "Курс змінено. Оновіть сторінку.", 409);
        await db.LockUser(request.MentorId);
        Require(await db.Users.Where(u => u.Id == request.MentorId).AnyAsync(AppRoles.ActiveStaff), "Оберіть активного ментора.");
        course.MentorId = request.MentorId;
        course.Version++;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }
}
