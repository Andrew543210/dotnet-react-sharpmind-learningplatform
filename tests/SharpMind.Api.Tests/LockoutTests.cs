using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class LockoutTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task RepeatedCredentialFailuresLockTheAccountWithoutRevealingItsExistence()
    {
        using var client = f.CreateClient();
        async Task<string?> Refusal(string email)
        {
            var response = await f.Send(client, "/api/auth/login", new { email, password = "wrong-but-long-password" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var problem = await response.Json();
            Assert.False(problem.TryGetProperty("errors", out _));
            return problem.Text("title");
        }
        var unknown = await Refusal("missing@test.invalid");
        for (var i = 0; i < 6; i++) Assert.Equal(unknown, await Refusal("student@test.invalid"));
        using var scope = f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(f.StudentId);
        Assert.True(await users.IsLockedOutAsync(user!));
    }
}
