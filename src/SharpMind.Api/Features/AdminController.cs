using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Authorize(Roles = AppRoles.Admin), Route("api/admin")]
public sealed class AdminController(AppDbContext db, UserManager<AppUser> users) : ApiController
{
    [HttpGet("users")]
    public async Task<PagedList<UserAccount>> Users([FromQuery] string? search, [FromQuery] int page = 1)
    {
        Require((search?.Length ?? 0) <= TextSearch.MaxLength, "Невірні параметри пошуку.");
        var query = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = TextSearch.Anywhere(search);
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern, TextSearch.Escape) || EF.Functions.ILike(u.Email!, pattern, TextSearch.Escape));
        }
        return await PageOf(query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new UserAccount(u.Id, u.FullName, u.Email, u.Role, u.IsDisabled)), page);
    }

    [HttpPut("users/{id}")]
    public async Task<IActionResult> UpdateUser(string id, UserUpdate request)
    {
        Require(id != UserId, "Не можна змінювати власні права або блокувати себе.", 409);
        // Both accounts are locked in one order, so two admins changing each other, or a course assigned to this mentor
        // meanwhile, wait for one another instead of each passing its checks on old data.
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var account in new[] { id, UserId }.Order(StringComparer.Ordinal)) await db.LockUser(account);
        Require(await db.Users.AnyAsync(u => u.Id == UserId && u.Role == AppRoles.Admin && !u.IsDisabled, Aborted), "Ваші права вже змінено. Оновіть сторінку.", 403);
        var user = await users.FindByIdAsync(id) ?? throw Missing();
        var staysActiveStaff = AppRoles.IsStaff(request.Role) && !request.IsDisabled;
        Require(staysActiveStaff || !await db.Courses.AnyAsync(c => c.MentorId == id && !c.IsArchived, Aborted),
            "Спочатку перепризначте або архівуйте курси цього ментора.", 409);
        user.Role = request.Role;
        user.IsDisabled = request.IsDisabled;
        // One write saves the change with a new stamp, so the account's sessions end together with it.
        Require((await users.UpdateSecurityStampAsync(user)).Succeeded, "Не вдалося змінити обліковий запис.", 409);
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpGet("mentors")]
    public async Task<IReadOnlyList<MentorOption>> Mentors() => await db.Users.Where(AppRoles.ActiveStaff)
        .OrderBy(u => u.FullName).ThenBy(u => u.Id).Select(u => new MentorOption(u.Id, u.FullName)).ToListAsync(Aborted);

    [HttpPost("courses/{id:int}/mentor")]
    public async Task<IActionResult> Assign(int id, AssignmentRequest request)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(id) ?? throw Missing();
        Require(course.Version == request.Version, "Курс змінено. Оновіть сторінку.", 409);
        await db.LockUser(request.MentorId);
        Require(await db.Users.Where(u => u.Id == request.MentorId).AnyAsync(AppRoles.ActiveStaff, Aborted), "Оберіть активного ментора.");
        course.MentorId = request.MentorId;
        course.Version++;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }
}
