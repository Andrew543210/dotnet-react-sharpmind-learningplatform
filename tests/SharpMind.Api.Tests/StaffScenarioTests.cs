using System.Net;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

// The paths a mentor or an admin takes through the studio, the refusals among them.
public sealed class StaffScenarioTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private Curriculum Draft => f.Content with { Outcomes = [], Prerequisites = "", Modules = [f.Content.Modules[0] with { Lesson = "Чернетка", Questions = [] }], FinalQuestions = [] };

    private static async Task<int> Version(HttpClient staff, int id) =>
        (await staff.GetJson($"/api/staff/courses/{id}")).Number("version");

    private async Task<int> Create(HttpClient mentor, string slug, Curriculum content)
    {
        var created = await f.Send(mentor, "/api/staff/courses", ApiCalls.Course(slug, content, 0));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Json()).Number("id");
    }

    private async Task<HttpStatusCode> Publish(HttpClient staff, int id, bool published = true) =>
        await f.Send(staff, $"/api/staff/courses/{id}/publish?version={await Version(staff, id)}&published={published}").Status();

    private async Task<HttpStatusCode> Save(HttpClient staff, int id, string slug, Curriculum content, string title = "Курс для перевірки") =>
        await f.Send(staff, $"/api/staff/courses/{id}", ApiCalls.Course(slug, content, await Version(staff, id), title), HttpMethod.Put).Status();

    [Fact]
    public async Task ACourseIsPublishedOnlyWhenCompleteAndStaysCompleteWhilePublished()
    {
        using var mentor = await f.Login("mentor");
        using var stranger = await f.Login("foreignmentor");
        var id = await Create(mentor, "scenario-draft", Draft);
        Assert.Equal(HttpStatusCode.BadRequest, await Publish(mentor, id));
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(stranger, $"/api/staff/courses/{id}", ApiCalls.Course("scenario-draft", f.Content, await Version(mentor, id)), HttpMethod.Put).Status());

        var stale = await Version(mentor, id);
        Assert.Equal(HttpStatusCode.NoContent, await Save(mentor, id, "scenario-draft", f.Content));
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(mentor, $"/api/staff/courses/{id}", ApiCalls.Course("scenario-draft", Draft, stale), HttpMethod.Put).Status());
        Assert.Equal(HttpStatusCode.NoContent, await Publish(mentor, id));
        Assert.Equal(HttpStatusCode.BadRequest, await Save(mentor, id, "scenario-draft", Draft));

        Assert.Equal(HttpStatusCode.NoContent, await Publish(mentor, id, false));
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(mentor, "/api/staff/courses/999999/publish?version=1&published=true").Status());
    }
}
