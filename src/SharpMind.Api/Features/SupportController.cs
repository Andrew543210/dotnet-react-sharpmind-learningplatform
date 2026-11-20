using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Authorize, Route("api/support")]
public sealed class SupportController(AppDbContext db) : ApiController
{
    private const int TicketsPerDay = 10;

    [HttpGet]
    public Task<PagedList<TicketView>> List([FromQuery] int page = 1) => PageOf(db.SupportTickets.Where(t => IsAdmin || t.UserId == UserId)
        .OrderBy(t => t.ResolvedAt != null).ThenByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
        .Select(t => new TicketView(t.Id, t.Subject, t.Message, t.Reply, t.CreatedAt, t.ResolvedAt, t.User.FullName)), page);

    [HttpPost]
    public async Task<CreatedGuid> Create(TicketRequest request)
    {
        var (subject, message) = (request.Subject.Trim(), request.Message.Trim());
        Require(request.RequestId != Guid.Empty && subject.Length >= 5 && message.Length >= 20, "Заповніть тему та повідомлення.");
        // A double click sends the same request twice; under the lock the second one finds the first ticket and returns it.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockUser(UserId);
        var existing = await db.SupportTickets.FindAsync(request.RequestId);
        if (existing is not null)
        {
            Require(existing.UserId == UserId && existing.Subject == subject && existing.Message == message, "Ідентифікатор звернення вже використано.", 409);
            return new(existing.Id);
        }
        Require(await db.SupportTickets.CountAsync(t => t.UserId == UserId && t.CreatedAt > Now.AddDays(-1), Aborted) < TicketsPerDay,
            $"Дозволено до {TicketsPerDay} звернень за 24 години.", 429);
        db.SupportTickets.Add(new SupportTicket { Id = request.RequestId, UserId = UserId, Subject = subject, Message = message, CreatedAt = Now });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(request.RequestId);
    }

    [Authorize(Roles = AppRoles.Admin), HttpPost("{id:guid}/reply")]
    public async Task<IActionResult> Reply(Guid id, ReplyRequest request)
    {
        var reply = request.Reply.Trim();
        Require(reply.Length >= 20, "Додайте змістовну відповідь.");
        var count = await db.SupportTickets.Where(t => t.Id == id && t.ResolvedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Reply, reply).SetProperty(t => t.ResolvedAt, Now));
        if (count == 0)
        {
            var ticket = await db.SupportTickets.FindAsync(id) ?? throw Missing();
            Require(ticket.Reply == reply, "На звернення вже відповіли. Оновіть список.", 409);
        }
        return NoContent();
    }
}
