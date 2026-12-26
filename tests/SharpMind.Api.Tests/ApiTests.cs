using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class ApiTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task AuthenticationCsrfRolesAndValidationAreEnforced()
    {
        using var anonymous = f.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, await anonymous.GetAsync("/api/staff/courses").Status());
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/auth/login", new { email = "a@b.test", password = "wrong" })).StatusCode);
        using var student = await f.Login("student");
        Assert.Equal(HttpStatusCode.Forbidden, await student.GetAsync("/api/admin/users").Status());
        Assert.Equal(HttpStatusCode.Forbidden, await f.Send(student, "/api/staff/courses", new { }).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await f.Send(student, "/api/support", new { requestId = Guid.NewGuid(), subject = "X", message = "short" }).Status());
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
    public async Task MissingSessionAndMissingRoleAnswerWithAReadableProblem()
    {
        using var anonymous = f.CreateClient();
        using var student = await f.Login("student");
        foreach (var (response, title) in new[] { (await anonymous.GetAsync("/api/staff/courses"), "Сесія завершилась. Увійдіть до облікового запису."),
            (await student.GetAsync("/api/staff/courses"), "Для цієї дії немає доступу.") })
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(title, (await response.Json()).Text("title"));
        }
    }

    [Fact]
    public async Task MentorCannotModifyAnotherMentorsCourseOrDecision()
    {
        using var mentor = await f.Login("mentor");
        using var student = await f.Login("other");
        Assert.Equal(HttpStatusCode.NotFound, await mentor.GetAsync($"/api/staff/courses/{f.OtherCourseId}").Status());
        var enrolled = await f.Send(student, $"/api/courses/{f.OtherCourseId}/enroll");
        var id = (await enrolled.Json()).Number("id");
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(mentor, $"/api/staff/enrollments/{id}/decision", new { status = "Approved", reason = "" }).Status());
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(mentor, $"/api/staff/courses/{f.OtherCourseId}/archive?version=1&archived=true").Status());
    }

    [Fact]
    public async Task CompleteLearningWorkflowPreservesIntegrityAndIdempotency()
    {
        using var student = await f.Login("student");
        using var mentor = await f.Login("mentor");
        await f.Approve(student, mentor);
        await f.Send(student, $"/api/courses/{f.CourseId}/enroll").Succeeds();
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(student, $"/api/learning/{f.CourseId}/certificate").Status());
        Assert.Equal(HttpStatusCode.Conflict, await student.GetAsync($"/api/learning/{f.CourseId}/quizzes/final").Status());
        foreach (var module in f.Content.Modules)
        {
            var root = $"/api/learning/{f.CourseId}/modules/{module.Key}";
            await f.Send(student, $"{root}/complete").Succeeds();
            await f.Send(student, $"{root}/complete").Succeeds();

            var quiz = $"/api/learning/{f.CourseId}/quizzes/{module.Key}";
            Assert.False((await student.GetJson(quiz)).GetProperty("questions")[0].TryGetProperty("correct", out _));
            var answers = await student.Answers(quiz, module.Questions);
            var attempt = ApiCalls.Attempt(answers);
            var passed = await f.Send(student, quiz, attempt).Succeeds();
            Assert.Equal(100, passed.Number("score"));
            Assert.Equal(module.Questions.Length, passed.GetProperty("feedback").GetArrayLength());
            await f.Send(student, quiz, attempt).Succeeds();
            Assert.Equal(HttpStatusCode.Conflict, await f.Send(student, quiz, ApiCalls.Attempt(answers)).Status());

            var submissionId = Guid.NewGuid();
            var answer = new string('x', 120);
            await f.Send(student, $"{root}/submissions", new { requestId = submissionId, answer }).Succeeds();
            await f.Send(student, $"{root}/submissions", new { requestId = submissionId, answer }).Succeeds();
            Assert.Equal(HttpStatusCode.Conflict, await f.Send(student, $"{root}/submissions", new { requestId = Guid.NewGuid(), answer }).Status());

            var waiting = (await mentor.GetJson("/api/staff/submissions")).Items().Single(work => work.Key("id") == submissionId);
            Assert.Equal(module.Title, waiting.Text("moduleTitle"));
            var grading = $"/api/staff/submissions/{submissionId}/grade";
            await f.Send(mentor, grading, ApiCalls.Grade).Succeeds();
            await f.Send(mentor, grading, ApiCalls.Grade).Succeeds();
            var lower = new { correctness = 20, reasoning = 20, testing = 20, clarity = 8, feedback = "A different decision about the same work." };
            Assert.Equal(HttpStatusCode.Conflict, await f.Send(mentor, grading, lower).Status());
        }
        // A lesson shows the graded work of its own module only, with the rubric as numbers.
        foreach (var module in f.Content.Modules)
        {
            var lesson = await student.GetJson($"/api/learning/{f.CourseId}/modules/{module.Key}");
            var work = Assert.Single(lesson.GetProperty("status").GetProperty("submissions").EnumerateArray());
            Assert.Equal(module.Key, work.Text("moduleKey"));
            Assert.Equal([35, 20, 20, 8], work.GetProperty("rubric").EnumerateArray().Select(x => x.GetInt32()));
        }
        var details = await student.GetJson($"/api/courses/{f.CourseId}");
        Assert.Empty(details.GetProperty("status").GetProperty("submissions").EnumerateArray());
        await f.PassQuiz(student, Curriculum.FinalKey, f.Content.FinalQuestions);
        var certificateId = (await f.Send(student, $"/api/learning/{f.CourseId}/certificate").Succeeds()).Key("id");
        Assert.Equal(certificateId, (await f.Send(student, $"/api/learning/{f.CourseId}/certificate").Succeeds()).Key("id"));
        var verified = await f.CreateClient().GetJson($"/api/certificates/{certificateId}");
        Assert.Equal(100, verified.Number("finalScore"));
        Assert.False(verified.TryGetProperty("email", out _));
        Assert.Equal(2, await f.Read(db => db.LessonCompletions.CountAsync(x => x.Enrollment.StudentId == f.StudentId && x.Enrollment.CourseId == f.CourseId)));
        Assert.Equal(1, await f.Read(db => db.Certificates.CountAsync(x => x.Enrollment.StudentId == f.StudentId)));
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

    private SupportTicket Ticket(string userId, string subject) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Subject = subject,
        Message = "A stored support message for this check.",
        CreatedAt = f.Clock.GetUtcNow().UtcDateTime
    };

    [Fact]
    public async Task SupportIsPrivateAndRepeatedRequestsDoNotDuplicate()
    {
        using var first = await f.Login("student");
        using var second = await f.Login("other");
        var body = new { requestId = Guid.NewGuid(), subject = "Course access question", message = "Please help with access to my new course materials." };
        await f.Send(first, "/api/support", body).Succeeds();
        await f.Send(first, "/api/support", body).Succeeds();
        var own = await first.GetJson("/api/support");
        Assert.Single(own.Items());
        var others = await second.GetJson("/api/support");
        Assert.Empty(others.Items());
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(second, "/api/support", body).Status());
        await f.Store(Enumerable.Range(1, 51).Select(i => Ticket(f.StudentId, $"Pagination question {i}")));
        var pageOne = await first.GetJson("/api/support?page=1");
        var pageTwo = await first.GetJson("/api/support?page=2");
        Assert.Equal(52, pageOne.Number("total"));
        Assert.Equal(50, pageOne.GetProperty("items").GetArrayLength());
        Assert.Equal(2, pageTwo.GetProperty("items").GetArrayLength());
        var ids = pageOne.Items().Select(x => x.Key("id")).ToHashSet();
        Assert.All(pageTwo.Items(), x => Assert.DoesNotContain(x.Key("id"), ids));
        Assert.Equal(HttpStatusCode.BadRequest, await first.GetAsync("/api/support?page=0").Status());
        var privatePage = await second.GetJson("/api/support?page=2");
        Assert.Equal(0, privatePage.Number("total"));
    }

    [Fact]
    public async Task ARequestIsAnsweredOnceAndTheStudentReadsTheAnswer()
    {
        var ticket = Ticket(await f.AddUser("support-answer"), "Question that waits for an answer");
        await f.Store(ticket);
        using var student = await f.Login("support-answer");
        using var admin = await f.Login("admin");
        var path = $"/api/support/{ticket.Id}/reply";
        var answer = new { reply = "Your mentor has opened the course, please try again." };
        Assert.Equal(HttpStatusCode.Forbidden, await f.Send(student, path, answer).Status());
        Assert.Equal(HttpStatusCode.BadRequest, await f.Send(admin, path, new { reply = "Too short" }).Status());
        Assert.Equal(HttpStatusCode.NotFound, await f.Send(admin, $"/api/support/{Guid.NewGuid()}/reply", answer).Status());
        await f.Send(admin, path, answer).Succeeds();
        await f.Send(admin, path, answer).Succeeds();
        Assert.Equal(HttpStatusCode.Conflict, await f.Send(admin, path, new { reply = "A different answer to the same question." }).Status());
        var read = Assert.Single((await student.GetJson("/api/support")).Items());
        Assert.Equal(answer.reply, read.Text("reply"));
        Assert.NotEqual(JsonValueKind.Null, read.GetProperty("resolvedAt").ValueKind);
    }

    [Fact]
    public async Task ConcurrentSupportRequestsKeepTheirIdentityAndTheDailyLimit()
    {
        var userId = await f.AddUser("support-burst");
        using var client = await f.Login("support-burst");
        var body = new { requestId = Guid.NewGuid(), subject = "Повторне натискання", message = "Одне звернення, надіслане кількома кліками поспіль." };
        var repeats = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => f.Send(client, "/api/support", body)));
        Assert.All(repeats, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Single((await Task.WhenAll(repeats.Select(r => r.Json()))).Select(x => x.Key("id")).Distinct());
        await f.Store(Enumerable.Range(1, 8).Select(i => Ticket(userId, $"Earlier question {i}")));
        var burst = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => f.Send(client, "/api/support",
            new { requestId = Guid.NewGuid(), subject = $"Окреме питання {i}", message = "Окреме звернення, надіслане одночасно з іншими." })));
        Assert.Equal(1, burst.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(4, burst.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task PagesReadTheRulesTheServerApplies()
    {
        var rules = await f.CreateClient().GetJson("/api/courses/rules");
        Assert.Equal("""{"modulePass":70,"practicePass":60,"finalPass":80,"questionsPerTest":10,"moduleAttemptsPerDay":10,"finalAttemptsPerDay":5,"cooldownSeconds":60,"rubric":{"correctness":40,"reasoning":25,"testing":25,"clarity":10}}""",
            rules.GetRawText());
    }
}
