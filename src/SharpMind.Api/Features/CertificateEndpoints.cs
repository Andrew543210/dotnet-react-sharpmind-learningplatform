using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

public static class CertificateEndpoints
{
    // The page is public, so anybody who holds the link can check a certificate.
    public static void MapCertificates(this IEndpointRouteBuilder api) =>
        api.MapGet("/certificates/{id:guid}", Verify).WithTags("Certificates").AllowAnonymous();

    private static async Task<CertificateView> Verify(Guid id, AppDbContext db, CancellationToken aborted) => await db.Certificates.Where(c => c.Id == id)
        .Select(c => new CertificateView(c.Id, c.FullName, c.CourseTitle, c.MentorName, c.FinalScore, c.IssuedAt)).SingleOrDefaultAsync(aborted) ?? throw Rule.Missing();
}
