using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SharpMind.Api.Tests;

public sealed class ApiTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task SigningInNeedsTheTokenOfThePage()
    {
        using var anonymous = f.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/auth/login", new { email = "a@b.test", password = "wrong" })).StatusCode);
        using var student = await f.Login("student");
        Assert.Equal(HttpStatusCode.NotFound, await student.GetAsync($"/api/learning/{f.OtherCourseId}/modules/state").Status());
    }

    [Fact]
    public async Task UnknownApiAddressesAnswerWithAProblemInsteadOfThePage()
    {
        using var client = f.CreateClient();
        foreach (var response in new[] { await client.GetAsync("/api/does-not-exist"), await f.Send(client, "/api/courses/1/nothing-here") })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("Адресу API не знайдено.", (await response.Json()).Text("title"));
        }
    }

    [Fact]
    public async Task FailedQuizAttemptDoesNotRevealCorrectAnswers()
    {
        using var student = await f.Login("other");
        using var mentor = await f.Login("mentor");
        await f.Approve(student, mentor);
        var module = f.Content.Modules[0];
        var path = $"/api/learning/{f.CourseId}/quizzes/{module.Key}";
        var wrong = await student.Answers(path, module.Questions, right: false);
        var body = ApiCalls.Attempt(wrong);
        foreach (var response in new[] { await f.Send(student, path, body), await f.Send(student, path, body) })
        {
            response.EnsureSuccessStatusCode();
            var raw = await response.Content.ReadAsStringAsync();
            var result = JsonDocument.Parse(raw).RootElement;
            Assert.Equal(0, result.Number("score"));
            Assert.False(result.GetProperty("passed").GetBoolean());
            Assert.Empty(result.GetProperty("feedback").EnumerateArray());
            Assert.DoesNotContain("\"correct\"", raw);
            Assert.DoesNotContain("\"explanation\"", raw);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, await f.Send(student, path, ApiCalls.Attempt(wrong)).Status());
    }

    [Fact]
    public async Task PagesReadTheRulesTheServerApplies()
    {
        var rules = await f.CreateClient().GetJson("/api/courses/rules");
        Assert.Equal("""{"modulePass":70,"practicePass":60,"finalPass":80,"questionsPerTest":10,"moduleAttemptsPerDay":10,"finalAttemptsPerDay":5,"cooldownSeconds":60,"rubric":{"correctness":40,"reasoning":25,"testing":25,"clarity":10}}""",
            rules.GetRawText());
    }
}
