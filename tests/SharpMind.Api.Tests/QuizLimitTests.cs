using System.Net;

namespace SharpMind.Api.Tests;

// Moves the clock of its own fixture, so other test classes keep real time.
public sealed class QuizLimitTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task AttemptsWaitForTheCooldownAndStopAtTheDailyLimit()
    {
        var module = f.Content.Modules[0];
        var address = $"/api/learning/{f.CourseId}/quizzes/{module.Key}";
        var student = await f.Login("student");
        using (var mentor = await f.Login("mentor")) await f.Approve(student, mentor);
        var wrong = await student.Answers(address, module.Questions, right: false);
        Task<HttpResponseMessage> Attempt() => f.Send(student, address, ApiCalls.Attempt(wrong));

        Assert.Equal(HttpStatusCode.OK, (await Attempt()).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Attempt()).StatusCode);
        for (var i = 2; i <= 10; i++)
        {
            f.Clock.Advance(TimeSpan.FromSeconds(61));
            Assert.Equal(HttpStatusCode.OK, (await Attempt()).StatusCode);
        }
        f.Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Attempt()).StatusCode);

        f.Clock.Advance(TimeSpan.FromHours(24));
        student.Dispose();
        student = await f.Login("student");
        Assert.Equal(HttpStatusCode.OK, (await Attempt()).StatusCode);
        student.Dispose();
    }
}
