namespace SharpMind.Api.Domain;

public static class LearningRules
{
    public const int ModulePass = 70;
    public const int FinalPass = 80;
    public const int OptionsPerQuestion = 4;

    public static int PassScore(string assessmentKey) => assessmentKey == Curriculum.FinalKey ? FinalPass : ModulePass;

    // Null unless every question has exactly one of its answers.
    public static int? Score(Question[] questions, IReadOnlyDictionary<string, int> answers)
    {
        var complete = answers.Count == questions.Length
            && questions.All(q => answers.TryGetValue(q.Id, out var answer) && answer is >= 0 and < OptionsPerQuestion);
        return complete ? questions.Count(q => answers[q.Id] == q.Correct) * 100 / questions.Length : null;
    }
}
