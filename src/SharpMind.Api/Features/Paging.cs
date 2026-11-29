using Microsoft.EntityFrameworkCore;

namespace SharpMind.Api.Features;

public sealed record PagedList<T>(int Total, int Page, IReadOnlyList<T> Items);

public static class Paging
{
    private const int MaxPage = 10_000;

    public static async Task<PagedList<T>> ToPage<T>(this IQueryable<T> ordered, int page, CancellationToken aborted, int size = 50)
    {
        Rule.Require(page is >= 1 and <= MaxPage, "Невірна сторінка.");
        return new(await ordered.CountAsync(aborted), page, await ordered.Skip((page - 1) * size).Take(size).ToListAsync(aborted));
    }
}
