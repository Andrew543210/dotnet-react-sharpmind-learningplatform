using SharpMind.Api.Domain;

namespace SharpMind.Api.Tests;

public sealed class LearningRulesTests
{
    private static Question[] Questions => [.. Enumerable.Range(1, 10).Select(i => new Question($"q{i}", $"Question {i}", ["A", "B", "C", "D"], i % 4, "Explanation"))];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, 70)]
    [InlineData(8, 80)]
    [InlineData(10, 100)]
    public void ScoreReflectsCorrectAnswers(int correct, int expected)
    {
        var questions = Questions;
        var answers = questions.Select((q, i) => new { q.Id, Value = i < correct ? q.Correct : (q.Correct + 1) % 4 }).ToDictionary(x => x.Id, x => x.Value);
        Assert.Equal(expected, LearningRules.Score(questions, answers));
    }

    [Fact]
    public void MissingForeignAndOutOfRangeAnswersAreRejected()
    {
        var answers = Questions.ToDictionary(q => q.Id, q => q.Correct);
        answers.Remove("q1");
        Assert.Null(LearningRules.Score(Questions, answers));
        answers["other"] = 0;
        Assert.Null(LearningRules.Score(Questions, answers));
        answers.Remove("other");
        answers["q1"] = 4;
        Assert.Null(LearningRules.Score(Questions, answers));
    }

    [Fact]
    public void EveryLearnerSeesTheOptionsInAnOrderOfTheirOwn()
    {
        var (first, second) = (Questions.Select(q => q.ShownTo(1)).ToArray(), Questions.Select(q => q.ShownTo(2)).ToArray());
        Assert.NotEqual(first.Select(q => q.Correct), second.Select(q => q.Correct));
        foreach (var (stored, shown) in Questions.Zip(first))
        {
            Assert.Equal(stored.Options, shown.Options.Order(StringComparer.Ordinal));
            Assert.Equal(stored.Options[stored.Correct], shown.Options[shown.Correct]);
            Assert.Equal(shown.Options, (stored with { Options = [.. stored.Options.Reverse()], Correct = 3 - stored.Correct }).ShownTo(1).Options);
        }
    }

    [Fact]
    public void EveryModuleRequiresReadingQuizAndPassingPractice()
    {
        ModuleStatus[] complete = [new("first", true, 70, 60), new("second", true, 80, 90)];
        Assert.True(LearningRules.ModulesComplete(complete));
        Assert.False(LearningRules.ModulesComplete([complete[0] with { Read = false }, complete[1]]));
        Assert.False(LearningRules.ModulesComplete([complete[0] with { QuizScore = 60 }, complete[1]]));
        Assert.False(LearningRules.ModulesComplete([complete[0] with { PracticeGrade = 59 }, complete[1]]));
        Assert.False(LearningRules.ModulesComplete([]));
        Assert.Equal(85, LearningRules.Progress(complete, 0));
        Assert.Equal(100, LearningRules.Progress(complete, 80));
    }

    [Fact]
    public void AnAttemptWaitsForThePauseAndTheDailyLimit()
    {
        var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        Assert.Null(LearningRules.CheckAttempt("intro", [], now));
        Assert.Equal(RefusalKind.Limit, LearningRules.CheckAttempt("intro", [(40, now.AddSeconds(-30))], now)?.Kind);
        Assert.Null(LearningRules.CheckAttempt("intro", [(40, now.AddSeconds(-61))], now));
        var day = Enumerable.Range(1, 10).Select(i => (40, now.AddHours(-i))).ToArray();
        Assert.Equal("Ліміт спроб за 24 години вичерпано.", LearningRules.CheckAttempt("intro", day, now)?.Message);
        Assert.Null(LearningRules.CheckAttempt(Curriculum.FinalKey, day[..4], now));
        Assert.NotNull(LearningRules.CheckAttempt(Curriculum.FinalKey, day[..5], now));
        Assert.Equal(RefusalKind.Conflict, LearningRules.CheckAttempt("intro", [(70, now.AddDays(-3))], now)?.Kind);
        Assert.Null(LearningRules.CheckAttempt(Curriculum.FinalKey, [(70, now.AddDays(-3))], now));
    }

    [Theory]
    [InlineData(new int[0], null)]
    [InlineData(new[] { 40 }, null)]
    [InlineData(new[] { 40, -1 }, "Попередня робота очікує перевірки.")]
    [InlineData(new[] { 40, 60 }, "Практику вже зараховано.")]
    public void PracticeIsSubmittedAgainOnlyAfterAGradeBelowThePassMark(int[] grades, string? refusal) =>
        Assert.Equal(refusal, LearningRules.CheckSubmission([.. grades.Select(g => g < 0 ? null : (int?)g)])?.Message);
}
