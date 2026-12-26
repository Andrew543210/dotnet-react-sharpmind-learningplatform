using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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

    private async Task<HttpStatusCode> Archive(HttpClient staff, int id, bool archived) =>
        await f.Send(staff, $"/api/staff/courses/{id}/archive?version={await Version(staff, id)}&archived={archived}").Status();

    private async Task<HttpStatusCode> Save(HttpClient staff, int id, string slug, Curriculum content, string title = "Курс для перевірки") =>
        await f.Send(staff, $"/api/staff/courses/{id}", ApiCalls.Course(slug, content, await Version(staff, id), title), HttpMethod.Put).Status();

    private Task<HttpResponseMessage> Decide(HttpClient mentor, int enrollment, string status, string reason = "") =>
        f.Send(mentor, $"/api/staff/enrollments/{enrollment}/decision", new { status, reason });

    [Fact]
    public async Task ACourseIsPublishedOnlyWhenCompleteAndStaysCompleteWhilePublished()
    {
        using var mentor = await f.Login("mentor");
        using var stranger = await f.Login("foreignmentor");
        var id = await Create(mentor, "scenario-draft", Draft);
        Assert.Equal(HttpStatusCode.BadRequest, await Publish(mentor, id));
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(stranger, $"/api/staff/courses/{id}", ApiCalls.Course("scenario-draft", f.Content, await Version(mentor, id)), HttpMethod.Put).Status());

        var stale = await Version(mentor, id);
        var saved = await f.Send(mentor, $"/api/staff/courses/{id}", ApiCalls.Course("scenario-draft", f.Content, stale), HttpMethod.Put).Succeeds();
        Assert.Equal(await Version(mentor, id), saved.Number("version"));
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(mentor, $"/api/staff/courses/{id}", ApiCalls.Course("scenario-draft", Draft, stale), HttpMethod.Put).Status());
        Assert.Equal(HttpStatusCode.NoContent, await Publish(mentor, id));
        Assert.Equal(HttpStatusCode.BadRequest, await Save(mentor, id, "scenario-draft", Draft));

        Assert.Equal(HttpStatusCode.NoContent, await Archive(mentor, id, true));
        Assert.Equal(HttpStatusCode.Conflict, await Publish(mentor, id));
        Assert.Equal(HttpStatusCode.NoContent, await Archive(mentor, id, false));
        Assert.Equal(HttpStatusCode.NoContent, await Publish(mentor, id, false));
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(mentor, "/api/staff/courses/999999/publish?version=1&published=true").Status());
    }

    [Fact]
    public async Task AnEnrollmentIsDecidedOnceArchivingAnswersTheWaitingAndApprovalFixesTheProgramme()
    {
        using var mentor = await f.Login("mentor");
        var id = await Create(mentor, "scenario-decisions", f.Content);
        Assert.Equal(HttpStatusCode.NoContent, await Publish(mentor, id));
        await f.AddUser("decided-student");
        await f.AddUser("waiting-student");
        using var student = await f.Login("decided-student");
        using var waiting = await f.Login("waiting-student");
        var enrollment = (await (await f.Send(student, $"/api/courses/{id}/enroll")).Content.ReadFromJsonAsync<JsonElement>()).Number("id");

        Assert.Equal(HttpStatusCode.BadRequest, (await Decide(mentor, enrollment, "Rejected", "Коротко")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Decide(mentor, enrollment, "Rejected", "Спершу пройдіть вступний курс.")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Decide(mentor, enrollment, "Rejected", "Повтор того самого рішення.")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Decide(mentor, enrollment, "Approved")).StatusCode);
        var again = await (await f.Send(student, $"/api/courses/{id}/enroll")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((enrollment, "Pending"), (again.Number("id"), again.Text("status")));

        var second = (await (await f.Send(waiting, $"/api/courses/{id}/enroll")).Content.ReadFromJsonAsync<JsonElement>()).Number("id");
        Assert.Equal(HttpStatusCode.NoContent, await Archive(mentor, id, true));
        Assert.Equal(HttpStatusCode.Conflict, (await Decide(mentor, second, "Approved")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(waiting, $"/api/courses/{id}/enroll").Status());
        var mine = await waiting.GetJson("/api/courses/mine");
        Assert.Contains("архів", mine.EnumerateArray().Single(c => c.GetProperty("course").Number("id") == id).Text("decisionReason"));
        Assert.Equal(HttpStatusCode.NoContent, await Archive(mentor, id, false));
        Assert.Equal(HttpStatusCode.NoContent, await Publish(mentor, id));
        Assert.Equal(HttpStatusCode.OK, await f.Send(waiting, $"/api/courses/{id}/enroll").Status());
        Assert.Equal(HttpStatusCode.NoContent, (await Decide(mentor, second, "Approved")).StatusCode);

        var changed = f.Content with { Prerequisites = "Інші передумови курсу." };
        Assert.Equal(HttpStatusCode.Conflict, await Save(mentor, id, "scenario-decisions", changed));
        var renamed = await f.Send(mentor, $"/api/staff/courses/{id}", ApiCalls.Course("scenario-decisions", f.Content, await Version(mentor, id), "Нова назва того самого курсу"), HttpMethod.Put);
        Assert.True(renamed.IsSuccessStatusCode, await renamed.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AModuleKeepsItsPlaceWhileItHasMedia()
    {
        using var mentor = await f.Login("mentor");
        var id = await Create(mentor, "scenario-media", f.Content);
        await f.Store(new CourseMedia { Id = Guid.NewGuid(), CourseId = id, ModuleKey = f.Content.Modules[1].Key, Title = "Схема", ContentType = "image/png", Length = 1, CreatedAt = DateTime.UtcNow });
        var withoutModule = f.Content with { Modules = [f.Content.Modules[0]] };
        Assert.Equal(HttpStatusCode.Conflict, await Save(mentor, id, "scenario-media", withoutModule));
    }

    [Fact]
    public async Task ListsRefusePagesOutsideTheirRange()
    {
        using var mentor = await f.Login("mentor");
        using var admin = await f.Login("admin");
        foreach (var path in new[] { "/api/staff/courses?page=0", "/api/staff/enrollments?page=0", "/api/staff/submissions?page=10001" })
            Assert.Equal(HttpStatusCode.BadRequest, await mentor.GetAsync(path).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await admin.GetAsync("/api/admin/users?page=0").Status());
        Assert.Equal(HttpStatusCode.BadRequest, await admin.GetAsync($"/api/admin/users?search={new string('a', 101)}").Status());
        var found = await admin.GetJson("/api/admin/users?search=FOREIGNMENTOR");
        Assert.Equal("foreignmentor@test.invalid", found.GetProperty("items")[0].Text("email"));
        // The wildcards of a search are plain characters, and Ukrainian letters match in either case.
        foreach (var wildcard in new[] { "%", "_", "\\" })
        {
            Assert.Equal(0, (await admin.GetJson($"/api/admin/users?search={Uri.EscapeDataString(wildcard)}")).Number("total"));
            Assert.Equal(0, (await admin.GetJson($"/api/courses?search={Uri.EscapeDataString(wildcard)}")).Number("total"));
        }
        var upper = await admin.GetJson($"/api/courses?search={Uri.EscapeDataString("СТАН, ФОРМИ")}");
        Assert.Contains(upper.Items(), c => c.Number("id") == f.CourseId);
    }

    [Fact]
    public async Task AnAdminMovesCoursesOnlyToActiveStaffAndKeepsMentorsWithCourses()
    {
        using var admin = await f.Login("admin");
        var mentorId = await f.AddUser("scenario-owner", AppRoles.Mentor);
        var studentId = await f.AddUser("scenario-learner");
        using var owner = await f.Login("scenario-owner");
        var id = await Create(owner, "scenario-owned", f.Content);
        var version = await Version(admin, id);

        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, $"/api/admin/users/{mentorId}", ApiCalls.Account(AppRoles.Student, previousRole: AppRoles.Mentor), HttpMethod.Put).Status());
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(admin, "/api/admin/users/missing-user", ApiCalls.Account(AppRoles.Student), HttpMethod.Put).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await f.Send(admin, $"/api/admin/courses/{id}/mentor", new { mentorId = studentId, version }).Status());
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, $"/api/admin/courses/{id}/mentor", new { mentorId = f.StudentId, version = version + 1 }).Status());
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(admin, "/api/admin/courses/999999/mentor", new { mentorId, version }).Status());
        var mentors = await admin.GetJson("/api/admin/mentors");
        Assert.Contains(mentors.EnumerateArray(), m => m.Text("id") == mentorId);

        var successorId = await f.AddUser("scenario-successor", AppRoles.Mentor);
        using var successor = await f.Login("scenario-successor");
        await f.Send(admin, $"/api/admin/courses/{id}/mentor", new { mentorId = successorId, version }).Succeeds();
        Assert.Equal(version + 1, await Version(successor, id));
        Assert.Equal(HttpStatusCode.NotFound, await owner.GetAsync($"/api/staff/courses/{id}").Status());
        Assert.Equal(HttpStatusCode.NoContent, await f.Send(admin, $"/api/admin/users/{mentorId}", ApiCalls.Account(AppRoles.Student, previousRole: AppRoles.Mentor), HttpMethod.Put).Status());
    }
}
