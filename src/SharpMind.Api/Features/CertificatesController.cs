using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Route("api/certificates")]
public sealed class CertificatesController(AppDbContext db) : ApiController
{
    [AllowAnonymous, HttpGet("{id:guid}")]
    public async Task<CertificateView> Verify(Guid id) => await db.Certificates.Where(c => c.Id == id)
        .Select(c => new CertificateView(c.Id, c.FullName, c.CourseTitle, c.MentorName, c.FinalScore, c.IssuedAt)).SingleOrDefaultAsync(Aborted) ?? throw Missing();
}
