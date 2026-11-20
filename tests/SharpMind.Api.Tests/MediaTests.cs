using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SharpMind.Api.Tests;

public sealed class MediaTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    // The smallest picture and the first bytes of a video: enough for the type check, not for playing.
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jO0YAAAAASUVORK5CYII=");
    private static readonly byte[] Mp4 = [0, 0, 0, 24, .. "ftypisom"u8, 0, 0, 0, 0];
    private static readonly byte[] Heic = [0, 0, 0, 24, .. "ftypheic"u8, 0, 0, 0, 0];
    private static readonly byte[] Matroska = [26, 69, 223, 163, 159, 66, 134, 129, 1, 66, 130, 136, .. "matroska"u8];

    [Fact]
    public async Task UploadChecksOwnershipTypePrivateReadRangeAndCurriculumLock()
    {
        using var mentor = await f.Login("mentor");
        using var otherMentor = await f.Login("foreignmentor");
        using var student = await f.Login("student");
        using var other = await f.Login("other");
        Assert.Equal(HttpStatusCode.NotFound, await Upload(otherMentor, f.CourseId, Png, "image.png").Status());
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.CourseId, "<svg onload='x'/>"u8.ToArray(), "image.png").Status());
        var id = (await Upload(mentor, f.CourseId, Png, "../../image.png").Succeeds()).Key("id");
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }).GetAsync($"/api/media/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await other.GetAsync($"/api/media/{id}").Status());
        await f.Approve(student, mentor);
        var visible = await student.GetAsync($"/api/media/{id}");
        visible.EnsureSuccessStatusCode();
        Assert.Equal("image/png", visible.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await visible.Content.ReadAsByteArrayAsync());
        var range = new HttpRequestMessage(HttpMethod.Get, $"/api/media/{id}");
        range.Headers.Range = new RangeHeaderValue(0, 7);
        var ranged = await student.SendAsync(range);
        Assert.Equal(HttpStatusCode.PartialContent, ranged.StatusCode);
        Assert.Equal(8, (await ranged.Content.ReadAsByteArrayAsync()).Length);
        Assert.Equal(HttpStatusCode.Conflict, await Upload(mentor, f.CourseId, Png, "second.png").Status());
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(otherMentor, $"/api/media/{id}", method: HttpMethod.Delete).Status());
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(mentor, $"/api/media/{id}", method: HttpMethod.Delete).Status());
        Assert.Single(Directory.GetFiles(f.MediaRoot));
        Assert.All(Directory.GetFiles(f.MediaRoot), path => Assert.Matches("^[a-f0-9]{32}$", Path.GetFileName(path)));
    }

    [Fact]
    public async Task VideoRequiresTextAlternativeAndCanBeRemovedBeforeEnrollment()
    {
        using var mentor = await f.Login("foreignmentor");
        const string transcript = "This is a test-only MP4 signature, not a playable educational video. It verifies the upload contract.";
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.OtherCourseId, Heic, "photo.mp4", transcript).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.OtherCourseId, Matroska, "lesson.webm", transcript).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.OtherCourseId, Mp4, "lesson.mp4").Status());
        var id = (await Upload(mentor, f.OtherCourseId, Mp4, "lesson.mp4", transcript).Succeeds()).Key("id");
        await f.Send(mentor, $"/api/media/{id}", method: HttpMethod.Delete).Succeeds();
        Assert.Equal(HttpStatusCode.NotFound, await mentor.GetAsync($"/api/media/{id}").Status());
    }

    [Fact]
    public async Task DeletingSucceedsEvenWhenTheFileCannotBeRemoved()
    {
        using var mentor = await f.Login("foreignmentor");
        var id = (await Upload(mentor, f.OtherCourseId, Png, "stuck.png").Succeeds()).Key("id");
        // A directory in place of the file cannot be deleted as a file on any platform, like a file held open by a backup tool.
        var path = Path.Combine(f.MediaRoot, id.ToString("N"));
        File.Delete(path);
        Directory.CreateDirectory(Path.Combine(path, "busy"));
        Assert.Equal(HttpStatusCode.NoContent, await f.Send(mentor, $"/api/media/{id}", method: HttpMethod.Delete).Status());
        Assert.Equal(HttpStatusCode.NotFound, await mentor.GetAsync($"/api/media/{id}").Status());
        Directory.Delete(path, true);
    }

    private Task<HttpResponseMessage> Upload(HttpClient client, int courseId, byte[] bytes, string filename, string? transcript = null)
    {
        var multipart = new MultipartFormDataContent
        {
            { new ByteArrayContent(bytes), "file", filename },
            { new StringContent("An accessible description of the learning material"), "title" }
        };
        if (transcript is not null) multipart.Add(new StringContent(transcript), "transcript");
        return f.Send(client, $"/api/media/course/{courseId}/modules/state", multipart);
    }
}
