using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace SharpMind.Api.Domain;

public sealed record Question(string Id, string Text, string[] Options, [property: JsonRequired] int Correct, string Explanation)
{
    // Every learner gets the options in an order of their own, made only from the texts: neither the place of an option in the
    // course nor the answers of another learner point at the right one, and the same request always means the same answers.
    public Question ShownTo(int enrollmentId)
    {
        var options = Options.OrderBy(text => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{enrollmentId}\n{Id}\n{text}"))), StringComparer.Ordinal).ToArray();
        return this with { Options = options, Correct = Array.IndexOf(options, Options[Correct]) };
    }
}
public sealed record CourseModule(string Key, string Title, int Minutes, string Lesson, string Practice, Question[] Questions);
public sealed record Curriculum(string[] Outcomes, string Prerequisites, CourseModule[] Modules, Question[] FinalQuestions)
{
    // The key of the course-wide final test, kept apart from module keys.
    public const string FinalKey = "final";
    // Letters stay as they are instead of \uXXXX escapes, so a stored Ukrainian programme stays readable.
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
    public static Curriculum FromJson(string json) => JsonSerializer.Deserialize<Curriculum>(json, JsonOptions)
        ?? throw new InvalidOperationException("Missing curriculum.");

    public CourseModule? FindModule(string key) => Modules.SingleOrDefault(m => m.Key == key);
}
