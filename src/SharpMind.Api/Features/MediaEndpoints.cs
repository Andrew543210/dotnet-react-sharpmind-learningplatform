using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class MediaEndpoints
{
    public static void MapMedia(this IEndpointRouteBuilder api)
    {
        var media = api.MapGroup("/media").WithTags("Media");
        media.MapGet("/{id:guid}", Read);
        media.MapGet("/{id:guid}/captions", ReadCaptions);
        media.MapGet("/course/{courseId:int}", List).RequireRole(AppRoles.Staff);
        // The token is checked for every change of the API, so the form does not ask for it a second time.
        media.MapPost("/course/{courseId:int}/modules/{key}", Upload).RequireRole(AppRoles.Staff).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MediaRules.MaxRequestBytes)).WithFormOptions(multipartBodyLengthLimit: MediaRules.MaxRequestBytes);
        media.MapDelete("/{id:guid}", Delete).RequireRole(AppRoles.Staff);
    }

    private static async Task<List<MediaItem>> List(int courseId, CurrentUser me, AppDbContext db, CancellationToken aborted)
    {
        await RequireManaged(db, me, courseId, aborted);
        return await db.CourseMedia.Where(m => m.CourseId == courseId).OrderBy(m => m.CreatedAt).Select(MediaItem.Selector).ToListAsync(aborted);
    }

    private static async Task<CreatedGuid> Upload(int courseId, string key,
        IFormFile file, [FromForm] string title, [FromForm] string? transcript, IFormFile? captions,
        CurrentUser me, AppDbContext db, IMediaStorage storage, TimeProvider clock, CancellationToken aborted)
    {
        title = title.Trim();
        Require(title.Length is > 0 and <= MediaRules.MaxTitleLength, $"Додайте підпис або опис для доступності (до {MediaRules.MaxTitleLength} символів).");
        Require(file.Length is > 0 and <= MediaRules.MaxVideoBytes, "Максимум 100 МіБ для відео та 5 МіБ для зображення.");
        await RequireManaged(db, me, courseId, aborted);
        await using var input = file.OpenReadStream();
        var buffer = new byte[MediaRules.HeaderBytes];
        var header = buffer.AsMemory(0, await input.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, aborted));
        var contentType = MediaRules.Detect(header.Span)
            ?? throw new RuleException(400, "Дозволено лише PNG, JPEG, WebP, MP4 та WebM із відповідною сигнатурою файла.");
        var media = new CourseMedia
        {
            CourseId = courseId,
            ModuleKey = key,
            Title = title,
            ContentType = contentType,
            Transcript = Transcript(transcript, contentType),
            Captions = captions is null ? "" : await Captions(captions, contentType, aborted),
            Length = file.Length,
            CreatedAt = clock.UtcNow()
        };
        Require(MediaRules.IsVideo(contentType) || file.Length <= MediaRules.MaxImageBytes, "Зображення має бути не більше 5 МіБ.");
        try
        {
            // Copying up to 100 MiB takes a while, so it happens before the course lock; the rules are checked again under
            // the lock and the file is removed if they no longer hold.
            await storage.Save(media.Id, header, input, aborted);
            await AddRecord(db, me, media);
        }
        catch
        {
            storage.Delete(media.Id);
            throw;
        }
        return new(media.Id);
    }

    private static async Task AddRecord(AppDbContext db, CurrentUser me, CourseMedia media)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(media.CourseId) ?? throw Missing();
        Require(me.Manages(course), "Курс не знайдено.", 404);
        Require(!await db.HasStudents(course.Id), "Матеріали курсу вже використовуються. Створіть нову версію курсу.", 409);
        Require(Curriculum.FromJson(course.CurriculumJson).FindModule(media.ModuleKey) is not null, "Спочатку збережіть модуль.", 409);
        Require(await db.CourseMedia.CountAsync(m => m.CourseId == course.Id) < MediaRules.MaxFilesPerCourse,
            $"До курсу можна додати до {MediaRules.MaxFilesPerCourse} медіафайлів.");
        db.CourseMedia.Add(media);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static async Task<FileStreamHttpResult> Read(Guid id, HttpResponse response,
        CurrentUser me, AppDbContext db, IMediaStorage storage, CancellationToken aborted)
    {
        var contentType = await Readable(db, me, id).Select(m => m.ContentType).SingleOrDefaultAsync(aborted) ?? throw Missing();
        var file = storage.Open(id) ?? throw new RuleException(404, "Файл недоступний. Зверніться до підтримки.");
        response.Headers.ContentDisposition = "inline";
        return TypedResults.Stream(file, contentType, enableRangeProcessing: true);
    }

    private static async Task<ContentHttpResult> ReadCaptions(Guid id, CurrentUser me, AppDbContext db, CancellationToken aborted)
    {
        var captions = await Readable(db, me, id).Select(m => m.Captions).SingleOrDefaultAsync(aborted) ?? throw Missing();
        Require(captions != "", "Субтитрів для цього відео немає.", 404);
        return TypedResults.Text(captions, "text/vtt", Encoding.UTF8);
    }

    private static async Task<NoContent> Delete(Guid id, CurrentUser me, AppDbContext db, IMediaStorage storage)
    {
        var courseId = await db.CourseMedia.Where(m => m.Id == id).Select(m => (int?)m.CourseId).SingleOrDefaultAsync() ?? throw Missing();
        await using var tx = await db.Database.BeginTransactionAsync();
        var course = await db.LockCourse(courseId) ?? throw Missing();
        Require(me.Manages(course), "Файл не знайдено.", 404);
        Require(!await db.HasStudents(courseId), "Матеріали курсу вже використовуються.", 409);
        await db.CourseMedia.Where(m => m.Id == id).ExecuteDeleteAsync();
        await tx.CommitAsync();
        storage.Delete(id);
        return TypedResults.NoContent();
    }

    private static async Task RequireManaged(AppDbContext db, CurrentUser me, int courseId, CancellationToken aborted) =>
        Require(await db.Courses.AnyAsync(c => c.Id == courseId && (c.MentorId == me.Id || me.IsAdmin), aborted), "Курс не знайдено.", 404);

    // The mentor of the course, an admin, or a student approved for it may see its media.
    private static IQueryable<CourseMedia> Readable(AppDbContext db, CurrentUser me, Guid id) => db.CourseMedia.Where(m => m.Id == id
        && (me.IsAdmin || m.Course.MentorId == me.Id || db.Enrollments.Any(e => e.CourseId == m.CourseId && e.StudentId == me.Id && e.Status == EnrollmentStatus.Approved)));

    private static string Transcript(string? transcript, string contentType)
    {
        var text = transcript?.Trim() ?? "";
        Require(text.Length <= MediaRules.MaxTranscriptLength && (!MediaRules.IsVideo(contentType) || text.Length >= MediaRules.MinTranscriptLength),
            $"Для відео додайте текстову версію або докладний конспект ({MediaRules.MinTranscriptLength}–{MediaRules.MaxTranscriptLength} символів).");
        return text;
    }

    // Captions are a WebVTT text file and belong only to a video.
    private static async Task<string> Captions(IFormFile file, string contentType, CancellationToken aborted)
    {
        Require(MediaRules.IsVideo(contentType), "Субтитри можна додати лише до відео.");
        Require(file.Length is > 0 and <= MediaRules.MaxCaptionsBytes, "Файл субтитрів має бути до 200 КБ.");
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        var text = await reader.ReadToEndAsync(aborted);
        Require(text.StartsWith("WEBVTT", StringComparison.Ordinal), "Субтитри мають бути у форматі WebVTT (.vtt).");
        return text;
    }
}
