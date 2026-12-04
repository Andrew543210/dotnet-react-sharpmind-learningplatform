using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class StaffTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task TheStudioListsCoursesFiftyAtATime()
    {
        var mentorId = await f.AddUser("busy-mentor", AppRoles.Mentor);
        for (var i = 1; i <= 51; i++)
            await f.AddCourse(new Course { Slug = $"busy-{i}", Title = $"Курс {i:D2}", Description = "Курс для перевірки сторінок списку.", MentorId = mentorId });
        using var mentor = await f.Login("busy-mentor");
        var first = await mentor.GetJson("/api/staff/courses");
        var second = await mentor.GetJson("/api/staff/courses?page=2");
        Assert.Equal(51, first.Number("total"));
        Assert.Equal(50, first.GetProperty("items").GetArrayLength());
        Assert.Equal("Курс 51", Assert.Single(second.Items()).Text("title"));
    }
}
