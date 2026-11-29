using System.Net;
using Microsoft.EntityFrameworkCore;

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
}
