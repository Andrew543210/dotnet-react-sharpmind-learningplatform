using System.Net;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class AccountTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task RegistrationNeverAcceptsClientAssignedPrivilegesAndValidatesPasswords()
    {
        using var client = f.CreateClient();
        var email = $"new-{Guid.NewGuid():N}@test.invalid";
        Assert.Equal(HttpStatusCode.BadRequest, await f.Send(client, "/api/auth/register", new { email, password = "short", fullName = "New Learner", role = "Admin" }).Status());
        var result = await f.Send(client, "/api/auth/register", new { email, password = $"Unique-{Guid.NewGuid():N}", fullName = "New Learner", role = "Admin" });
        result.EnsureSuccessStatusCode();
        var profile = await result.Json();
        Assert.Equal("Student", profile.Text("role"));
        Assert.Equal(HttpStatusCode.Forbidden, await client.GetAsync("/api/admin/users").Status());
    }

    [Fact]
    public async Task AdministrativeChangesRevokeExistingSessionsAndProtectTheActingAdmin()
    {
        using var admin = await f.Login("admin");
        using var other = await f.Login("other");
        var own = await admin.GetJson("/api/auth/me");
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, $"/api/admin/users/{own.Text("id")}", ApiCalls.Account(AppRoles.Student, isDisabled: true), HttpMethod.Put).Status());
        await f.Send(admin, $"/api/admin/users/{f.OtherStudentId}", ApiCalls.Account(AppRoles.Student, isDisabled: true), HttpMethod.Put).Succeeds();
        Assert.Equal(HttpStatusCode.Unauthorized, await other.GetAsync("/api/support").Status());
        Assert.Equal(HttpStatusCode.Unauthorized, await f.SignIn(other, "other").Status());
    }

    [Fact]
    public async Task ABlockedAccountLosesItsSessionEvenWithoutANewSecurityStamp()
    {
        using var student = await f.Login("student");
        Assert.Equal(HttpStatusCode.OK, await student.GetAsync("/api/support").Status());
        await f.Change(db => db.Users.Where(u => u.Id == f.StudentId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDisabled, true)));
        Assert.Equal(HttpStatusCode.Unauthorized, await student.GetAsync("/api/support").Status());
        Assert.Equal(HttpStatusCode.Unauthorized, await f.SignIn(student, "student").Status());
    }

    [Fact]
    public async Task SigningOutEndsEveryCopyOfTheSession()
    {
        await f.AddUser("two-devices");
        using var laptop = await f.Login("two-devices");
        using var phone = await f.Login("two-devices");
        Assert.Equal(HttpStatusCode.NoContent, await f.Send(laptop, "/api/auth/logout").Status());
        Assert.Equal(HttpStatusCode.Unauthorized, await phone.GetAsync("/api/support").Status());
    }
}
