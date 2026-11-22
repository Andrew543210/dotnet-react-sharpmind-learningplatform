using System.Net;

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
}
