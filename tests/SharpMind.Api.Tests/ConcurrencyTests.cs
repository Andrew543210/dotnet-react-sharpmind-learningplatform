using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

// Requests sent at the same moment, the way a double click or two open tabs send them: the row locks must let exactly
// one of them change the data and give the others an answer that matches it.
public sealed class ConcurrencyTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private const int Burst = 6;
    private static Task<HttpResponseMessage[]> Together(Func<int, Task<HttpResponseMessage>> send) =>
        Task.WhenAll(Enumerable.Range(0, Burst).Select(i => Task.Run(() => send(i))));

    private async Task<(HttpClient Student, string Id)> NewStudent(string name)
    {
        var id = await f.AddUser(name);
        return (await f.Login(name), id);
    }

    [Fact]
    public async Task RepeatedEnrollmentsMakeOneRequest()
    {
        var (student, id) = await NewStudent("burst-enroll");
        using var _ = student;
        var answers = await Together(_ => f.Send(student, $"/api/courses/{f.CourseId}/enroll"));
        Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
        var ids = await Task.WhenAll(answers.Select(async a => (await a.Json()).Number("id")));
        Assert.Single(ids.Distinct());
        Assert.Equal(1, await f.Read(db => db.Enrollments.CountAsync(e => e.StudentId == id)));
    }

    [Fact]
    public async Task OpposingDecisionsLeaveTheFirstOneStanding()
    {
        using var student = (await NewStudent("burst-decision")).Student;
        using var mentor = await f.Login("mentor");
        var enrollment = (await (await f.Send(student, $"/api/courses/{f.CourseId}/enroll")).Content.ReadFromJsonAsync<JsonElement>()).Number("id");
        var answers = await Together(i => f.Send(mentor, $"/api/staff/enrollments/{enrollment}/decision",
            i % 2 == 0 ? new { status = "Approved", reason = "" } : new { status = "Rejected", reason = "Курс уже заповнений цього разу." }));
        var status = await f.Read(db => db.Enrollments.Where(e => e.Id == enrollment).Select(e => e.Status).SingleAsync());
        // Requests that asked for the stored decision repeat it; the opposite ones are refused.
        for (var i = 0; i < Burst; i++)
            Assert.Equal((i % 2 == 0) == (status == "Approved") ? HttpStatusCode.NoContent : HttpStatusCode.Conflict, answers[i].StatusCode);
    }

    [Fact]
    public async Task OnlyOneQuizAttemptCountsFromABurst()
    {
        var (student, id) = await NewStudent("burst-quiz");
        using var _ = student;
        using var mentor = await f.Login("mentor");
        await f.Approve(student, mentor);
        var module = f.Content.Modules[0];
        var quiz = $"/api/learning/{f.CourseId}/quizzes/{module.Key}";
        var answers = await student.Answers(quiz, module.Questions);
        var results = await Together(_ => f.Send(student, quiz, ApiCalls.Attempt(answers)));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(results.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1, await f.Read(db => db.QuizAttempts.CountAsync(a => a.Enrollment.StudentId == id)));
    }

    [Fact]
    public async Task OnlyOnePracticeWaitsForCheckingAndOnlyOneGradeIsKept()
    {
        var (student, id) = await NewStudent("burst-practice");
        using var _ = student;
        using var mentor = await f.Login("mentor");
        await f.Approve(student, mentor);
        var root = $"/api/learning/{f.CourseId}/modules/{f.Content.Modules[0].Key}/submissions";
        var sent = await Together(i => f.Send(student, root, new { requestId = Guid.NewGuid(), answer = new string((char)('a' + i), 120) }));
        Assert.Single(sent, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(sent.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var submission = await f.Read(db => db.Submissions.Where(s => s.Enrollment.StudentId == id).Select(s => s.Id).SingleAsync());

        var graded = await Together(i => f.Send(mentor, $"/api/staff/submissions/{submission}/grade",
            new { correctness = 30 + i, reasoning = 20, testing = 20, clarity = 8, feedback = "Correct implementation and meaningful checks of boundary cases." }));
        Assert.Single(graded, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.All(graded.Where(r => r.StatusCode != HttpStatusCode.NoContent), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task ACertificateIsIssuedOnceForABurstOfRequests()
    {
        var (student, id) = await NewStudent("burst-certificate");
        using var _ = student;
        using var mentor = await f.Login("mentor");
        await f.Approve(student, mentor);
        foreach (var module in f.Content.Modules) await f.CompleteModule(student, mentor, module);
        await f.PassQuiz(student, Curriculum.FinalKey, f.Content.FinalQuestions);

        var issued = await Together(_ => f.Send(student, $"/api/learning/{f.CourseId}/certificate"));
        Assert.All(issued, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var ids = await Task.WhenAll(issued.Select(async r => (await r.Json()).Key("id")));
        Assert.Single(ids.Distinct());
        Assert.Equal(1, await f.Read(db => db.Certificates.CountAsync(c => c.Enrollment.StudentId == id)));
    }
}
