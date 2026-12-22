using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Authorize, Route("api/media")]
public sealed class MediaController(AppDbContext db, IMediaStorage storage, ILogger<MediaController> logger) : ApiController
{
    [Authorize(Roles = AppRoles.Staff), HttpGet("course/{courseId:int}")]
    public async Task<IReadOnlyList<MediaItem>> List(int courseId)
    {
        await RequireManaged(courseId);
        return await db.CourseMedia.Where(m => m.CourseId == courseId).OrderBy(m => m.CreatedAt).Select(MediaItem.Selector).ToListAsync(Aborted);
    }

    [Authorize(Roles = AppRoles.Staff), HttpPost("course/{courseId:int}/modules/{key}")]
    [RequestSizeLimit(MediaRules.MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MediaRules.MaxRequestBytes)]
    public async Task<UploadedMedia> Upload(int courseId, string key, [FromForm] IFormFile file, [FromForm] string title, [FromForm] string? transcript,
        [FromForm] IFormFile? captions)
    {
        title = title.Trim();
        Require(title.Length is > 0 and <= MediaRules.MaxTitleLength, $"Додайте підпис або опис для доступності (до {MediaRules.MaxTitleLength} символів).");
        Require(file.Length is > 0 and <= MediaRules.MaxVideoBytes, "Максимум 100 МіБ для відео та 5 МіБ для зображення.");
        await RequireManaged(courseId);
        await using var input = file.OpenReadStream();
        var buffer = new byte[MediaRules.HeaderBytes];
        var header = buffer.AsMemory(0, await input.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, Aborted));
        var contentType = MediaRules.Detect(header.Span)
            ?? throw new RuleException(400, "Дозволено лише PNG, JPEG, WebP, MP4 та WebM із відповідною сигнатурою файла.");
        var media = new CourseMedia
        {
            CourseId = courseId,
            ModuleKey = key,
            Title = title,
            ContentType = contentType,
            Transcript = Transcript(transcript, contentType),
            Captions = captions is null ? "" : await Captions(captions, contentType),
            Length = file.Length,
            CreatedAt = Now
        };
        Require(MediaRules.IsVideo(contentType) || file.Length <= MediaRules.MaxImageBytes, "Зображення має бути не більше 5 МіБ.");
        try
        {
            // Copying up to 100 MiB takes a while, so it happens before the course lock; the rules are checked again under
            // the lock and the file is removed if they no longer hold.
            await storage.Save(media.Id, header, input, Aborted);
            await AddRecord(media);
        }
        catch
        {
            storage.Delete(media.Id);
            throw;
        }
        return new(media.Id, media.Title, media.ContentType, media.Length, media.ModuleKey);
    }

    private async Task AddRecord(CourseMedia media)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(media.CourseId) ?? throw Missing();
        RequireOwner(course, "Курс не знайдено.");
        Require(!await db.HasStudents(course.Id, Aborted), "Матеріали курсу вже використовуються. Створіть нову версію курсу.", 409);
        Require(Curriculum.FromJson(course.CurriculumJson).FindModule(media.ModuleKey) is not null, "Спочатку збережіть модуль.", 409);
        Require(await db.CourseMedia.CountAsync(m => m.CourseId == course.Id, Aborted) < MediaRules.MaxFilesPerCourse,
            $"До курсу можна додати до {MediaRules.MaxFilesPerCourse} медіафайлів.");
        db.CourseMedia.Add(media);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Read(Guid id)
    {
        var contentType = await Readable(id).Select(m => m.ContentType).SingleOrDefaultAsync(Aborted) ?? throw Missing();
        var file = storage.Open(id) ?? throw new RuleException(404, "Файл недоступний. Зверніться до підтримки.");
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.ContentDisposition = "inline";
        return File(file, contentType, enableRangeProcessing: true);
    }

    [HttpGet("{id:guid}/captions")]
    public async Task<IActionResult> ReadCaptions(Guid id)
    {
        var captions = await Readable(id).Select(m => m.Captions).SingleOrDefaultAsync(Aborted) ?? throw Missing();
        Require(captions != "", "Субтитрів для цього відео немає.", 404);
        Response.Headers.CacheControl = "private, no-store";
        return Content(captions, "text/vtt; charset=utf-8");
    }

    [Authorize(Roles = AppRoles.Staff), HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var courseId = await db.CourseMedia.Where(m => m.Id == id).Select(m => (int?)m.CourseId).SingleOrDefaultAsync(Aborted) ?? throw Missing();
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(courseId) ?? throw Missing();
        RequireOwner(course, "Файл не знайдено.");
        Require(!await db.HasStudents(courseId, Aborted), "Матеріали курсу вже використовуються.", 409);
        await db.CourseMedia.Where(m => m.Id == id).ExecuteDeleteAsync();
        await tx.CommitAsync();
        // The record is already gone, so a file that cannot be removed now is only an orphan to clean up, not a failed request.
        try { storage.Delete(id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.MediaFileKept(ex, id); }
        return NoContent();
    }

    private async Task RequireManaged(int courseId) =>
        Require(await db.Courses.AnyAsync(c => c.Id == courseId && (c.MentorId == UserId || IsAdmin), Aborted), "Курс не знайдено.", 404);

    // The mentor of the course, an admin, or a student approved for it may see its media.
    private IQueryable<CourseMedia> Readable(Guid id) => db.CourseMedia.Where(m => m.Id == id && (IsAdmin || m.Course.MentorId == UserId
        || db.Enrollments.Any(e => e.CourseId == m.CourseId && e.StudentId == UserId && e.Status == EnrollmentStatus.Approved)));

    private static string Transcript(string? transcript, string contentType)
    {
        var text = transcript?.Trim() ?? "";
        Require(text.Length <= MediaRules.MaxTranscriptLength && (!MediaRules.IsVideo(contentType) || text.Length >= MediaRules.MinTranscriptLength),
            $"Для відео додайте текстову версію або докладний конспект ({MediaRules.MinTranscriptLength}–{MediaRules.MaxTranscriptLength} символів).");
        return text;
    }

    // Captions are a WebVTT text file and belong only to a video.
    private async Task<string> Captions(IFormFile file, string contentType)
    {
        Require(MediaRules.IsVideo(contentType), "Субтитри можна додати лише до відео.");
        Require(file.Length is > 0 and <= MediaRules.MaxCaptionsBytes, "Файл субтитрів має бути до 200 КБ.");
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        var text = await reader.ReadToEndAsync(Aborted);
        Require(text.StartsWith("WEBVTT", StringComparison.Ordinal) && text.Length <= MediaRules.MaxCaptionsLength, "Субтитри мають бути у форматі WebVTT (.vtt).");
        return text;
    }
}
