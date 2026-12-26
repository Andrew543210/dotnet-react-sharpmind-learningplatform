using System.Net;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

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
    public async Task APasswordThatIsGuessedFirstIsRefusedWithTheReason()
    {
        using var client = f.CreateClient();
        foreach (var password in new[] { "aaaaaaaaaaaaaaa", "123456789012345", "Qwertyuiopasdfghjkl", "olena.kovalenko@test.invalid", "Олена Коваленко1", "SharpMind-2026!!" })
        {
            var refused = await f.Send(client, "/api/auth/register", new { email = "olena.kovalenko@test.invalid", password, fullName = "Олена Коваленко" });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(PasswordRules.TooPredictable, (await refused.Json()).Text("title"));
        }
        await f.Send(client, "/api/auth/register", new { email = "olena.kovalenko@test.invalid", password = "Олена любить довгі прогулянки", fullName = "Олена Коваленко" }).Succeeds();
    }

    [Fact]
    public async Task EveryValidAddressCanRegister()
    {
        foreach (var email in new[] { "o'brien@test.invalid", "a&b@test.invalid" })
        {
            using var client = f.CreateClient();
            var profile = await f.Send(client, "/api/auth/register", new { email, password = $"Unique-{Guid.NewGuid():N}", fullName = "New Learner" }).Succeeds();
            Assert.Equal(email, profile.Text("email"));
        }
    }

    [Fact]
    public async Task AdministrativeChangesRevokeExistingSessionsAndProtectTheActingAdmin()
    {
        using var admin = await f.Login("admin");
        using var other = await f.Login("other");
        var own = await admin.GetJson("/api/auth/me");
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, $"/api/admin/users/{own.Text("id")}", ApiCalls.Account(AppRoles.Student, isDisabled: true), HttpMethod.Put).Status());
        await f.Send(admin, $"/api/admin/users/{f.OtherStudentId}", ApiCalls.Account(AppRoles.Student, isDisabled: true), HttpMethod.Put).Succeeds();
        Assert.Equal(HttpStatusCode.NoContent, await other.GetAsync("/api/auth/me").Status());
        Assert.Equal(HttpStatusCode.Unauthorized, await f.SignIn(other, "other").Status());
    }

    [Fact]
    public async Task TheCsrfTokenNamesTheAccountItIsFor()
    {
        using var visitor = f.CreateClient();
        Assert.Null((await visitor.GetJson("/api/auth/csrf")).Text("userId"));
        var id = await f.AddUser("token-owner");
        using var owner = await f.Login("token-owner");
        Assert.Equal(id, (await owner.GetJson("/api/auth/csrf")).Text("userId"));
    }

    [Fact]
    public async Task ABlockedAccountLosesItsSessionEvenWithoutANewSecurityStamp()
    {
        using var student = await f.Login("student");
        Assert.Equal(HttpStatusCode.OK, await student.GetAsync("/api/auth/me").Status());
        await f.Change(db => db.Users.Where(u => u.Id == f.StudentId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDisabled, true)));
        Assert.Equal(HttpStatusCode.NoContent, await student.GetAsync("/api/auth/me").Status());
        Assert.Equal(HttpStatusCode.Unauthorized, await f.SignIn(student, "student").Status());
    }

    [Fact]
    public async Task SigningOutEndsEveryCopyOfTheSession()
    {
        await f.AddUser("two-devices");
        using var laptop = await f.Login("two-devices");
        using var phone = await f.Login("two-devices");
        Assert.Equal(HttpStatusCode.NoContent, await f.Send(laptop, "/api/auth/logout").Status());
        Assert.Equal(HttpStatusCode.NoContent, await phone.GetAsync("/api/auth/me").Status());
    }

    [Fact]
    public async Task ANewPasswordNeedsTheOldOneAndEndsTheOtherSessions()
    {
        using var laptop = f.CreateClient();
        using var phone = f.CreateClient();
        const string email = "new-password@test.invalid";
        var (old, changed) = ($"Unique-{Guid.NewGuid():N}", $"Unique-{Guid.NewGuid():N}");
        await f.Send(laptop, "/api/auth/register", new { email, password = old, fullName = "New Learner" }).Succeeds();
        await f.Send(phone, "/api/auth/login", new { email, password = old }).Succeeds();
        Assert.Equal(HttpStatusCode.BadRequest, await f.Send(laptop, "/api/auth/password", new { currentPassword = changed, newPassword = changed }).Status());
        Assert.Equal(HttpStatusCode.NoContent, await f.Send(laptop, "/api/auth/password", new { currentPassword = old, newPassword = changed }).Status());
        Assert.Equal(HttpStatusCode.OK, await laptop.GetAsync("/api/auth/me").Status());
        Assert.Equal(HttpStatusCode.NoContent, await phone.GetAsync("/api/auth/me").Status());
        Assert.Equal(HttpStatusCode.Unauthorized, await f.Send(phone, "/api/auth/login", new { email, password = old }).Status());
    }
}
