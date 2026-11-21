using Microsoft.EntityFrameworkCore;

namespace SharpMind.Api.Infrastructure;

public static class Health
{
    // Ready means the database answers and has every migration this build expects; a server started without --migrate
    // would otherwise pass the check and fail every request on a missing table.
    public static async Task<IResult> Ready(AppDbContext db, CancellationToken cancellation)
    {
        if (!await db.Database.CanConnectAsync(cancellation))
            return Results.Problem(statusCode: 503, title: "База даних недоступна.");
        if ((await db.Database.GetPendingMigrationsAsync(cancellation)).Any())
            return Results.Problem(statusCode: 503, title: "Базу даних не оновлено: запустіть застосунок із --migrate.");
        return Results.Ok(new { status = "ready" });
    }
}
