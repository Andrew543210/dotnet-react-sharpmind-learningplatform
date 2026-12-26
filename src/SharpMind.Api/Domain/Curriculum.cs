using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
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
    // Letters stay as they are instead of \uXXXX escapes, so the size of a Ukrainian programme is its real size.
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
    // Below the 1 MiB request limit, so the title and description of the same request still fit.
    public const int MaxBytes = 900_000;
    private const int MinLessonLength = 1200;
    private const int MinPracticeLength = 300;
    // \z, unlike $, does not accept a key that ends in a line break.
    private static readonly Regex ModuleKeyPattern = new(@"\A[a-z0-9-]+\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    public static bool IsModuleKey(string? key) => key is { Length: > 0 and <= 60 } && ModuleKeyPattern.IsMatch(key);
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
    public int SizeInBytes() => Encoding.UTF8.GetByteCount(ToJson());
    public static Curriculum FromJson(string json) => JsonSerializer.Deserialize<Curriculum>(json, JsonOptions)
        ?? throw new InvalidOperationException("Missing curriculum.");

    public CourseModule? FindModule(string key) => Modules.SingleOrDefault(m => m.Key == key);

    private IEnumerable<Question[]> Tests => Modules.Select(m => m.Questions).Append(FinalQuestions);

    // Limits every saved programme keeps, an unfinished draft included.
    public string? CheckDraft()
    {
        if (Outcomes is null || Prerequisites is null || Modules is null || FinalQuestions is null) return "Неповна структура програми.";
        if (Outcomes.Length > 12 || Outcomes.Any(x => x is null || x.Length > 500) || Prerequisites.Length > 2000
            || Modules.Length > 20 || !Modules.All(FitsModule))
            return "Програма має некоректну структуру або завелика.";
        if (SizeInBytes() > MaxBytes) return "Програма завелика: скоротіть уроки або практичні завдання.";
        if (Modules.Select(m => m.Key).Distinct().Count() != Modules.Length) return "Ключі модулів мають бути унікальними.";
        if (Tests.Any(t => t.Length > LearningRules.QuestionsPerTest || !t.All(FitsQuestion) || t.Select(q => q.Id).Distinct().Count() != t.Length))
            return $"Питання потребує тексту, {LearningRules.OptionsPerQuestion} варіантів відповіді й пояснення в межах довжини.";
        return null;
    }

    // A published course also needs every part filled in: full lessons and the exact number of questions per test.
    public string? Validate()
    {
        if (CheckDraft() is { } limits) return limits;
        if (Outcomes.Length < 2 || Outcomes.Any(string.IsNullOrWhiteSpace) || string.IsNullOrWhiteSpace(Prerequisites))
            return "Укажіть передумови та від 2 до 12 результатів навчання.";
        if (Modules.Length < 2) return "Курс повинен містити від 2 до 20 модулів.";
        if (Modules.FirstOrDefault(IsUnfinished) is { } unfinished)
            return $"Модуль «{(string.IsNullOrWhiteSpace(unfinished.Title) ? "без назви" : unfinished.Title)}»: потрібні назва, урок від {MinLessonLength} символів і практична робота від {MinPracticeLength}.";
        foreach (var questions in Tests)
        {
            if (questions.Length != LearningRules.QuestionsPerTest) return $"Кожен тест має містити рівно {LearningRules.QuestionsPerTest} питань.";
            if (questions.Any(q => string.IsNullOrWhiteSpace(q.Text) || string.IsNullOrWhiteSpace(q.Explanation)
                || q.Options.Any(string.IsNullOrWhiteSpace) || q.Options.Distinct().Count() != LearningRules.OptionsPerQuestion))
                return $"Питання потребує {LearningRules.OptionsPerQuestion} різних відповідей, правильної відповіді та пояснення.";
            if (questions.Select(q => q.Text).Distinct().Count() != questions.Length) return "Питання в тесті не можуть повторюватися.";
        }
        return null;
    }

    private static bool IsUnfinished(CourseModule m) => string.IsNullOrWhiteSpace(m.Title)
        || m.Lesson.Trim().Length < MinLessonLength || m.Practice.Trim().Length < MinPracticeLength;
    private static bool FitsModule(CourseModule m) => m is { Title: not null, Lesson: not null, Practice: not null, Questions: not null }
        && IsModuleKey(m.Key) && m.Key != FinalKey && m.Title.Length <= 160 && m.Minutes is >= 20 and <= 1200
        && m.Lesson.Length <= 40000 && m.Practice.Length <= 12000;
    private static bool FitsQuestion(Question q) => q is { Text: not null, Options.Length: LearningRules.OptionsPerQuestion, Explanation: not null }
        && !string.IsNullOrWhiteSpace(q.Id) && q.Id.Length <= 60 && q.Text.Length <= 1000 && q.Explanation.Length <= 2000
        && q.Options.All(o => o is not null && o.Length <= 1000) && q.Correct is >= 0 and < LearningRules.OptionsPerQuestion;
}
