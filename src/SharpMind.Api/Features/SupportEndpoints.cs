using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class SupportEndpoints
{
    private const int TicketsPerDay = 10;

    public static void MapSupport(this IEndpointRouteBuilder api)
    {
        var support = api.MapGroup("/support").WithTags("Support");
        support.MapGet("", List);
        support.MapPost("", Create);
        support.MapPost("/{id:guid}/reply", Reply).RequireRole(AppRoles.Admin);
    }

    private static Task<PagedList<TicketView>> List(CurrentUser me, AppDbContext db, CancellationToken aborted, int page = 1) => db.SupportTickets
        .Where(t => me.IsAdmin || t.UserId == me.Id)
        .OrderBy(t => t.ResolvedAt != null).ThenByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
        .Select(t => new TicketView(t.Id, t.Subject, t.Message, t.Reply, t.CreatedAt, t.ResolvedAt, t.User.FullName)).ToPage(page, aborted);

    private static async Task<CreatedGuid> Create(TicketRequest request, CurrentUser me, AppDbContext db, TimeProvider clock)
    {
        var (subject, message) = (request.Subject.Trim(), request.Message.Trim());
        Require(request.RequestId != Guid.Empty && subject.Length >= 5 && message.Length >= 20, "Заповніть тему та повідомлення.");
        // A double click sends the same request twice; under the lock the second one finds the first ticket and returns it.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockUser(me.Id);
        var existing = await db.SupportTickets.FindAsync(request.RequestId);
        if (existing is not null)
        {
            Require(existing.UserId == me.Id && existing.Subject == subject && existing.Message == message, "Ідентифікатор звернення вже використано.", 409);
            return new(existing.Id);
        }
        var now = clock.UtcNow();
        Require(await db.SupportTickets.CountAsync(t => t.UserId == me.Id && t.CreatedAt > now.AddDays(-1)) < TicketsPerDay,
            $"Дозволено до {TicketsPerDay} звернень за 24 години.", 429);
        db.SupportTickets.Add(new SupportTicket { Id = request.RequestId, UserId = me.Id, Subject = subject, Message = message, CreatedAt = now });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(request.RequestId);
    }

    private static async Task<NoContent> Reply(Guid id, ReplyRequest request, AppDbContext db, TimeProvider clock)
    {
        var reply = request.Reply.Trim();
        Require(reply.Length >= 20, "Додайте змістовну відповідь.");
        var count = await db.SupportTickets.Where(t => t.Id == id && t.ResolvedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Reply, reply).SetProperty(t => t.ResolvedAt, clock.UtcNow()));
        if (count == 0)
        {
            var ticket = await db.SupportTickets.FindAsync(id) ?? throw Missing();
            Require(ticket.Reply == reply, "На звернення вже відповіли. Оновіть список.", 409);
        }
        return TypedResults.NoContent();
    }
}
