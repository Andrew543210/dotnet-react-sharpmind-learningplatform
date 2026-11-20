using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class StaffTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private static readonly JsonSerializerOptions Escaped = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions Unescaped = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    [Fact]
    public async Task AModuleKeyEndingInALineBreakIsRejected()
    {
        using var mentor = await f.Login("mentor");
        var content = f.Content with { Modules = [f.Content.Modules[0] with { Key = "intro\n" }, f.Content.Modules[1]] };
        Assert.Equal(HttpStatusCode.BadRequest, await f.Send(mentor, "/api/staff/courses", ApiCalls.Course("line-break-key", content)).Status());
        Assert.Equal(HttpStatusCode.OK, await f.Send(mentor, "/api/staff/courses", ApiCalls.Course("plain-key", f.Content)).Status());
        Assert.NotNull(content.Validate());
    }

    [Fact]
    public async Task AUkrainianProgrammeIsMeasuredByItsRealSize()
    {
        using var mentor = await f.Login("mentor");
        var lesson = string.Concat(Enumerable.Repeat("Стан форми події компонента ", 1500))[..40000];
        var modules = Enumerable.Range(1, 5).Select(i => f.Content.Modules[i % 2] with { Key = $"module-{i}", Lesson = lesson }).ToArray();
        var content = f.Content with { Modules = modules };
        // Escaped as \uXXXX this programme is over the old 800 000 character limit; its UTF-8 text is far below it.
        Assert.True(JsonSerializer.Serialize(content, Escaped).Length > 800_000);
        var body = new StringContent(JsonSerializer.Serialize(ApiCalls.Course("ukrainian-lessons", content), Unescaped), Encoding.UTF8, "application/json");
        var created = await f.Send(mentor, "/api/staff/courses", body);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Json()).Number("id");
        var saved = await mentor.GetJson($"/api/staff/courses/{id}");
        Assert.Equal(lesson, saved.GetProperty("content").GetProperty("modules")[4].Text("lesson"));
    }

    [Fact]
    public void ADraftKeepsTheLimitsOfAPublishedProgrammeButMayBeUnfinished()
    {
        var unfinished = f.Content with { Modules = [f.Content.Modules[0] with { Questions = f.Content.Modules[0].Questions[..3], Lesson = "Чернетка" }] };
        Assert.Null(unfinished.CheckDraft());
        Assert.NotNull(unfinished.Validate());
        Assert.Null(f.Content.Validate());
        var tooLong = f.Content with { Modules = [f.Content.Modules[0] with { Lesson = new string('у', 40001) }, f.Content.Modules[1]] };
        Assert.Equal(tooLong.CheckDraft(), tooLong.Validate());
        Assert.NotNull(tooLong.CheckDraft());
        var final = f.Content with { Modules = [f.Content.Modules[0] with { Key = Curriculum.FinalKey }, f.Content.Modules[1]] };
        Assert.NotNull(final.CheckDraft());
    }

    [Fact]
    public async Task TheStudioListsCoursesFiftyAtATime()
    {
        var mentorId = await f.AddUser("busy-mentor", AppRoles.Mentor);
        for (var i = 1; i <= 51; i++)
            await f.AddCourse(new Course { Slug = $"busy-{i}", Title = $"Курс {i:D2}", Description = "Курс для перевірки сторінок списку.", MentorId = mentorId });
        using var mentor = await f.Login("busy-mentor");
        var first = await mentor.GetJson("/api/staff/courses");
        var second = await mentor.GetJson("/api/staff/courses?page=2");
        Assert.Equal(51, first.Number("total"));
        Assert.Equal(50, first.GetProperty("items").GetArrayLength());
        Assert.Equal("Курс 51", Assert.Single(second.Items()).Text("title"));
    }
}
