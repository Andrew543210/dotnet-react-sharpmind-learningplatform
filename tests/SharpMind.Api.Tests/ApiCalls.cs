using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

// The requests and answers most tests share, so a test names only what it is about.
public static class ApiCalls
{
    public static readonly object Grade = new
    {
        correctness = 35,
        reasoning = 20,
        testing = 20,
        clarity = 8,
        feedback = "Correct implementation and meaningful checks of boundary cases."
    };

    public static object Course(string slug, Curriculum content, int version = 0, string title = "Курс для перевірки") => new
    {
        slug,
        title,
        description = "Короткий опис курсу, щоб пройти перевірку довжини опису.",
        topic = "Programming",
        level = "Beginner",
        content,
        version
    };

    public static object Account(string role, bool isDisabled = false, string previousRole = AppRoles.Student) =>
        new { role, isDisabled, previousRole, wasDisabled = false };

    public static object Attempt(Dictionary<string, int> answers) => new { requestId = Guid.NewGuid(), answers };

    // The answers as a person gives them: the option is chosen by its text, wherever it stands on this learner's page.
    public static async Task<Dictionary<string, int>> Answers(this HttpClient student, string quiz, Question[] questions, bool right = true)
    {
        var shown = (await student.GetJson(quiz)).GetProperty("questions").EnumerateArray();
        return shown.ToDictionary(page => page.Text("id")!, page =>
        {
            var question = questions.Single(q => q.Id == page.Text("id"));
            var choice = question.Options[right ? question.Correct : (question.Correct + 1) % question.Options.Length];
            return page.GetProperty("options").EnumerateArray().Select(o => o.GetString()).ToList().IndexOf(choice);
        });
    }

    public static Task<JsonElement> Json(this HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>();

    public static Task<JsonElement> GetJson(this HttpClient client, string path) => client.GetFromJsonAsync<JsonElement>(path);

    public static async Task<HttpStatusCode> Status(this Task<HttpResponseMessage> request) => (await request).StatusCode;

    public static async Task<JsonElement> Succeeds(this Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.Json();
    }

    public static int Number(this JsonElement json, string name) => json.GetProperty(name).GetInt32();

    public static string? Text(this JsonElement json, string name) => json.GetProperty(name).GetString();

    public static Guid Key(this JsonElement json, string name) => json.GetProperty(name).GetGuid();

    public static JsonElement[] Items(this JsonElement page) => [.. page.GetProperty("items").EnumerateArray()];
}
