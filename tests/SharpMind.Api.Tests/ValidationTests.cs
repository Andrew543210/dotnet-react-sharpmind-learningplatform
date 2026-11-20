using System.Net;
using System.Text;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

public sealed class ValidationTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    private static async Task<(string Title, string Errors)> Problem(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Json();
        var errors = body.TryGetProperty("errors", out var e) ? string.Join(" ", e.EnumerateObject().SelectMany(p => p.Value.EnumerateArray().Select(x => x.GetString()))) : "";
        return (body.Text("title")!, errors);
    }

    [Fact]
    public async Task FieldErrorsNameTheFieldInUkrainian()
    {
        using var client = f.CreateClient();
        var (_, errors) = await Problem(await f.Send(client, "/api/auth/register", new { email = "not-an-email", password = "short", fullName = "" }));
        Assert.Contains("Укажіть правильну адресу пошти.", errors);
        Assert.Contains("Поле «Пароль» має містити від 15 до 128 символів.", errors);
        Assert.Contains("Заповніть поле «Повне ім’я».", errors);
        Assert.DoesNotContain("field", errors, StringComparison.OrdinalIgnoreCase);
        using var mentor = await f.Login("mentor");
        var enrollment = await f.Send(mentor, "/api/staff/enrollments/1/decision", new { status = "Approved" });
        Assert.Contains("«Причина»", (await Problem(enrollment)).Errors);
    }

    [Fact]
    public async Task UnreadableJsonGetsOnePlainSentence()
    {
        using var client = await f.Login("student");
        foreach (var body in new[] { "{\"requestId\": \"not-a-guid\", \"subject\": \"Тема звернення\", \"message\": \"Повідомлення достатньої довжини.\"}", "{", "" })
        {
            var (title, errors) = await Problem(await f.Send(client, "/api/support", new StringContent(body, Encoding.UTF8, "application/json")));
            Assert.Equal(ValidationMessages.BadFormat, title);
            Assert.Equal("", errors);
        }
    }
}
