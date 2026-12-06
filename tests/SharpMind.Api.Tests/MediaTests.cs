using System.Net;

namespace SharpMind.Api.Tests;

public sealed class MediaTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    // The smallest picture and the first bytes of a video: enough for the type check, not for playing.
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jO0YAAAAASUVORK5CYII=");
    private static readonly byte[] Mp4 = [0, 0, 0, 24, .. "ftypisom"u8, 0, 0, 0, 0];
    private static readonly byte[] Heic = [0, 0, 0, 24, .. "ftypheic"u8, 0, 0, 0, 0];
    private static readonly byte[] Matroska = [26, 69, 223, 163, 159, 66, 134, 129, 1, 66, 130, 136, .. "matroska"u8];

    [Fact]
    public async Task UploadChecksOwnershipTypeAndCurriculumLock()
    {
        using var mentor = await f.Login("mentor");
        using var otherMentor = await f.Login("foreignmentor");
        using var student = await f.Login("student");
        using var other = await f.Login("other");
        Assert.Equal(HttpStatusCode.NotFound, await Upload(otherMentor, f.CourseId, Png, "image.png").Status());
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.CourseId, "<svg onload='x'/>"u8.ToArray(), "image.png").Status());
        var id = (await Upload(mentor, f.CourseId, Png, "../../image.png").Succeeds()).Key("id");
        await f.Approve(student, mentor);
        Assert.Equal(HttpStatusCode.Conflict, await Upload(mentor, f.CourseId, Png, "second.png").Status());
        Assert.True(File.Exists(Path.Combine(f.MediaRoot, id.ToString("N"))));
        Assert.All(Directory.GetFiles(f.MediaRoot), path => Assert.Matches("^[a-f0-9]{32}$", Path.GetFileName(path)));
    }

    [Fact]
    public async Task VideoRequiresTextAlternative()
    {
        using var mentor = await f.Login("foreignmentor");
        const string transcript = "This is a test-only MP4 signature, not a playable educational video. It verifies the upload contract.";
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.OtherCourseId, Heic, "photo.mp4", transcript).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.OtherCourseId, Matroska, "lesson.webm", transcript).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await Upload(mentor, f.OtherCourseId, Mp4, "lesson.mp4").Status());
        await Upload(mentor, f.OtherCourseId, Mp4, "lesson.mp4", transcript).Succeeds();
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
