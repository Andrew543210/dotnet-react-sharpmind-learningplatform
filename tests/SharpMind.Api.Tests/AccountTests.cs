using System.Net;
using Microsoft.EntityFrameworkCore;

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
}
