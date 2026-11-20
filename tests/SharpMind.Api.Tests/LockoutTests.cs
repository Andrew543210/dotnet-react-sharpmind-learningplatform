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
        for (var i = 0; i < 5; i++)
        {
            var result = await f.Send(client, "/api/auth/login", new { email = "student@test.invalid", password = "wrong-but-long-password" });
            Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        }
        using var scope = f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(f.StudentId);
        Assert.True(await users.IsLockedOutAsync(user!));
        var unknown = await f.Send(client, "/api/auth/login", new { email = "missing@test.invalid", password = "wrong-but-long-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }
}
