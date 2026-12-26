using System.Net;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class RoleChangeTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task TwoAdminsCannotDemoteEachOtherAtOnce()
    {
        for (var round = 0; round < 3; round++)
        {
            var first = await f.AddUser($"admin-a{round}", "Admin");
            var second = await f.AddUser($"admin-b{round}", "Admin");
            using var a = await f.Login($"admin-a{round}");
            using var b = await f.Login($"admin-b{round}");
            var results = await Task.WhenAll(
                f.Send(a, $"/api/admin/users/{second}", ApiCalls.Account(AppRoles.Student, previousRole: AppRoles.Admin), HttpMethod.Put),
                f.Send(b, $"/api/admin/users/{first}", ApiCalls.Account(AppRoles.Student, previousRole: AppRoles.Admin), HttpMethod.Put));
            Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.NoContent));
            Assert.Equal(1, await f.Read(db => db.Users.CountAsync(u => (u.Id == first || u.Id == second) && u.Role == AppRoles.Admin)));
        }
    }

    [Fact]
    public async Task AnOldFormCannotUndoTheChangeOfAnotherAdmin()
    {
        var id = await f.AddUser("blocked-meanwhile");
        using var admin = await f.Login("admin");
        await f.Send(admin, $"/api/admin/users/{id}", ApiCalls.Account(AppRoles.Student, isDisabled: true), HttpMethod.Put).Succeeds();
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, $"/api/admin/users/{id}", ApiCalls.Account(AppRoles.Mentor), HttpMethod.Put).Status());
        Assert.True(await f.Read(db => db.Users.AnyAsync(u => u.Id == id && u.IsDisabled && u.Role == AppRoles.Student)));
    }

    [Fact]
    public async Task ACourseOfADemotedMentorCannotBeRestored()
    {
        var mentorId = await f.AddUser("restore-mentor", "Mentor");
        var courseId = await f.AddCourse(new Course { Slug = "restore-check", Title = "Restore check course", Description = "Archived course of a mentor.", MentorId = mentorId, IsArchived = true });
        using var admin = await f.Login("admin");
        await f.Send(admin, $"/api/admin/users/{mentorId}", ApiCalls.Account(AppRoles.Student, previousRole: AppRoles.Mentor), HttpMethod.Put).Succeeds();
        var version = (await admin.GetJson($"/api/staff/courses/{courseId}")).Number("version");
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, $"/api/staff/courses/{courseId}/archive?version={version}&archived=false").Status());
    }
}
