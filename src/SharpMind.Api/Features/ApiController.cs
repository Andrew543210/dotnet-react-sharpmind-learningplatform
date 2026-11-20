using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Features;

[ApiController]
public abstract class ApiController : ControllerBase
{
    private const int MaxPage = 10_000;
    // Null for a visitor of a public page.
    protected string? VisitorId => User.FindFirstValue(ClaimTypes.NameIdentifier);
    protected string UserId => VisitorId ?? throw new RuleException(401, "Увійдіть до облікового запису.");
    // Read from the registered clock, so time limits can be tested without waiting.
    protected DateTime Now => HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
    // Reads stop when the client goes away; writes run without it, so a change that started is never cut in half.
    protected CancellationToken Aborted => HttpContext.RequestAborted;
    protected bool IsAdmin => User.IsInRole(AppRoles.Admin);
    // Mentors manage their own courses and admins manage all; for anyone else the course does not exist.
    protected void RequireOwner(Course course, string message) => Require(IsAdmin || course.MentorId == UserId, message, 404);
    protected static RuleException Missing() => new(404, "Запис не знайдено або доступ відсутній.");
    protected static void Require([DoesNotReturnIf(false)] bool condition, string message, int status = 400)
    {
        if (!condition) throw new RuleException(status, message);
    }
    protected static void Require(Refusal? refusal)
    {
        if (refusal is not null)
            throw new RuleException(refusal.Kind == RefusalKind.Conflict ? 409 : 429, refusal.Message);
    }
    // A rule that answers with the reason of a refusal, or null when everything is in order.
    protected static void RequireValid(string? error)
    {
        if (error is not null) throw new RuleException(400, error);
    }
    protected async Task<PagedList<T>> PageOf<T>(IQueryable<T> ordered, int page, int size = 50)
    {
        Require(page is >= 1 and <= MaxPage, "Невірна сторінка.");
        return new(await ordered.CountAsync(Aborted), page, await ordered.Skip((page - 1) * size).Take(size).ToListAsync(Aborted));
    }
}

// A refused request: the message is shown to the person, the status tells the client how to treat it.
public sealed class RuleException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
