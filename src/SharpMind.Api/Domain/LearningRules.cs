namespace SharpMind.Api.Domain;

public static class LearningRules
{
    public const int ModulePass = 70;
    public const int PracticePass = 60;
    public const int FinalPass = 80;
    public const int QuizCooldownSeconds = 60;
    public const int ModuleAttemptsPerDay = 10;
    public const int FinalAttemptsPerDay = 5;
    public const int QuestionsPerTest = 10;
    public const int OptionsPerQuestion = 4;
    public const int MaxCorrectness = 40, MaxReasoning = 25, MaxTesting = 25, MaxClarity = 10;
    // Sent to the pages, so the numbers they show are the ones the server checks.
    public static readonly PassRules Public = new(ModulePass, PracticePass, FinalPass, QuestionsPerTest,
        ModuleAttemptsPerDay, FinalAttemptsPerDay, QuizCooldownSeconds,
        new RubricLimits(MaxCorrectness, MaxReasoning, MaxTesting, MaxClarity));

    public static int PassScore(string assessmentKey) => assessmentKey == Curriculum.FinalKey ? FinalPass : ModulePass;
    public static int DailyAttempts(string assessmentKey) => assessmentKey == Curriculum.FinalKey ? FinalAttemptsPerDay : ModuleAttemptsPerDay;

    // Null unless every question has exactly one of its answers.
    public static int? Score(Question[] questions, IReadOnlyDictionary<string, int> answers)
    {
        var complete = answers.Count == questions.Length
            && questions.All(q => answers.TryGetValue(q.Id, out var answer) && answer is >= 0 and < OptionsPerQuestion);
        return complete ? questions.Count(q => answers[q.Id] == q.Correct) * 100 / questions.Length : null;
    }

    // A new attempt needs a test not yet passed, an attempt left for the last 24 hours and a pause after the previous one.
    public static Refusal? CheckAttempt(string key, IReadOnlyCollection<(int Score, DateTime SubmittedAt)> attempts, DateTime now)
    {
        if (attempts.Any(a => a.Score >= PassScore(key))) return new(RefusalKind.Conflict, "Тест уже складено. Результат збережено.");
        if (attempts.Count(a => a.SubmittedAt > now.AddDays(-1)) >= DailyAttempts(key)) return new(RefusalKind.Limit, "Ліміт спроб за 24 години вичерпано.");
        if (attempts.Any(a => a.SubmittedAt > now.AddSeconds(-QuizCooldownSeconds)))
            return new(RefusalKind.Limit, $"Перед наступною спробою зачекайте {QuizCooldownSeconds} секунд і перегляньте матеріал.");
        return null;
    }

    // A practice is submitted again only after the previous work was graded below the pass mark.
    public static Refusal? CheckSubmission(IReadOnlyCollection<int?> grades)
    {
        if (grades.Any(g => g is null)) return new(RefusalKind.Conflict, "Попередня робота очікує перевірки.");
        if (grades.Any(g => g >= PracticePass)) return new(RefusalKind.Conflict, "Практику вже зараховано.");
        return null;
    }

    public static bool ModulesComplete(IReadOnlyCollection<ModuleStatus> modules) => modules.Count > 0 && modules.All(m => StepsDone(m) == StepsPerModule);

    // The share of finished steps: the lesson, test and practice of every module, and the final test.
    public static int Progress(IReadOnlyCollection<ModuleStatus> modules, int finalScore)
    {
        if (modules.Count == 0) return 0;
        var done = modules.Sum(StepsDone) + (finalScore >= FinalPass ? 1 : 0);
        return done * 100 / (modules.Count * StepsPerModule + 1);
    }

    private const int StepsPerModule = 3;
    private static int StepsDone(ModuleStatus m) => new[] { m.Read, m.QuizScore >= ModulePass, m.PracticeGrade >= PracticePass }.Count(done => done);
}

public sealed record PassRules(int ModulePass, int PracticePass, int FinalPass, int QuestionsPerTest,
    int ModuleAttemptsPerDay, int FinalAttemptsPerDay, int CooldownSeconds, RubricLimits Rubric);
public sealed record RubricLimits(int Correctness, int Reasoning, int Testing, int Clarity);
public sealed record ModuleStatus(string Key, bool Read, int QuizScore, int PracticeGrade);
public enum RefusalKind { Conflict, Limit }
public sealed record Refusal(RefusalKind Kind, string Message);
