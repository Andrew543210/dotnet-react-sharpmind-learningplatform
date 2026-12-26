using System.Text.Json;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Tests;

// Each case breaks one rule of a complete programme and expects the message that names it.
public sealed class CurriculumTests
{
    private static readonly Curriculum Valid = JsonSerializer.Deserialize<CourseSeed>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "react-state-forms.json")), Curriculum.JsonOptions)!.Content;

    private const string Incomplete = "Неповна структура";
    private const string Structure = "некоректну структуру";
    private const string QuestionLimits = "Питання потребує тексту";
    private const string Goals = "передумови";
    private const string ModuleParts = "урок від 1200 символів і практична робота від 300";
    private const string Answers = "4 різних відповідей";

    private static Curriculum Module(Func<CourseModule, CourseModule> change) =>
        Valid with { Modules = [change(Valid.Modules[0]), .. Valid.Modules[1..]] };
    private static Curriculum Question(Func<Question, Question> change) =>
        Module(m => m with { Questions = [change(m.Questions[0]), .. m.Questions[1..]] });
    private static Curriculum Final(Question[] questions) => Valid with { FinalQuestions = questions };

    private static readonly Dictionary<string, (Func<Curriculum> Build, string Message)> Cases = new()
    {
        ["no outcomes"] = (() => Valid with { Outcomes = null! }, Incomplete),
        ["no prerequisites"] = (() => Valid with { Prerequisites = null! }, Incomplete),
        ["no modules"] = (() => Valid with { Modules = null! }, Incomplete),
        ["no final test"] = (() => Valid with { FinalQuestions = null! }, Incomplete),
        ["thirteen outcomes"] = (() => Valid with { Outcomes = [.. Enumerable.Repeat("Outcome", 13)] }, Structure),
        ["a missing outcome"] = (() => Valid with { Outcomes = ["Outcome", null!] }, Structure),
        ["a long outcome"] = (() => Valid with { Outcomes = ["Outcome", new string('a', 501)] }, Structure),
        ["long prerequisites"] = (() => Valid with { Prerequisites = new string('a', 2001) }, Structure),
        ["twenty-one modules"] = (() => Valid with { Modules = [.. Enumerable.Range(0, 21).Select(i => Valid.Modules[0] with { Key = $"m{i}" })] }, Structure),
        ["a module without a title"] = (() => Module(m => m with { Title = null! }), Structure),
        ["a module without a lesson"] = (() => Module(m => m with { Lesson = null! }), Structure),
        ["a module without a practice"] = (() => Module(m => m with { Practice = null! }), Structure),
        ["a module without questions"] = (() => Module(m => m with { Questions = null! }), Structure),
        ["a key with a space"] = (() => Module(m => m with { Key = "bad key" }), Structure),
        ["a key with a line break"] = (() => Module(m => m with { Key = "intro\n" }), Structure),
        ["an empty key"] = (() => Module(m => m with { Key = "" }), Structure),
        ["a long key"] = (() => Module(m => m with { Key = new string('a', 61) }), Structure),
        ["the final key"] = (() => Module(m => m with { Key = Curriculum.FinalKey }), Structure),
        ["a long title"] = (() => Module(m => m with { Title = new string('a', 161) }), Structure),
        ["too few minutes"] = (() => Module(m => m with { Minutes = 19 }), Structure),
        ["too many minutes"] = (() => Module(m => m with { Minutes = 1201 }), Structure),
        ["a long lesson"] = (() => Module(m => m with { Lesson = new string('a', 40001) }), Structure),
        ["a long practice"] = (() => Module(m => m with { Practice = new string('a', 12001) }), Structure),
        ["a programme over the size limit"] = (() => Valid with { Modules = [.. Enumerable.Range(0, 12).Select(i => Valid.Modules[0] with { Key = $"m{i}", Lesson = new string('ї', 39000) })] }, "завелика"),
        ["a repeated key"] = (() => Valid with { Modules = [Valid.Modules[0], Valid.Modules[0]] }, "унікальними"),
        ["eleven questions"] = (() => Final([.. Valid.FinalQuestions, Valid.FinalQuestions[0] with { Id = "extra" }]), QuestionLimits),
        ["a repeated question id"] = (() => Final([.. Valid.FinalQuestions[..9], Valid.FinalQuestions[0]]), QuestionLimits),
        ["a question without text"] = (() => Question(q => q with { Text = null! }), QuestionLimits),
        ["three options"] = (() => Question(q => q with { Options = q.Options[..3] }), QuestionLimits),
        ["no explanation"] = (() => Question(q => q with { Explanation = null! }), QuestionLimits),
        ["a blank id"] = (() => Question(q => q with { Id = " " }), QuestionLimits),
        ["a long id"] = (() => Question(q => q with { Id = new string('a', 61) }), QuestionLimits),
        ["a long question"] = (() => Question(q => q with { Text = new string('a', 1001) }), QuestionLimits),
        ["a long explanation"] = (() => Question(q => q with { Explanation = new string('a', 2001) }), QuestionLimits),
        ["a missing option"] = (() => Question(q => q with { Options = ["a", "b", "c", null!] }), QuestionLimits),
        ["a long option"] = (() => Question(q => q with { Options = ["a", "b", "c", new string('d', 1001)] }), QuestionLimits),
        ["an answer below the options"] = (() => Question(q => q with { Correct = -1 }), QuestionLimits),
        ["an answer above the options"] = (() => Question(q => q with { Correct = 4 }), QuestionLimits),
        ["one outcome"] = (() => Valid with { Outcomes = ["Outcome"] }, Goals),
        ["a blank outcome"] = (() => Valid with { Outcomes = ["Outcome", " "] }, Goals),
        ["blank prerequisites"] = (() => Valid with { Prerequisites = " " }, Goals),
        ["one module"] = (() => Valid with { Modules = Valid.Modules[..1] }, "від 2 до 20 модулів"),
        ["a blank title"] = (() => Module(m => m with { Title = " " }), ModuleParts),
        ["a blank title by its name"] = (() => Module(m => m with { Title = " " }), "Модуль «без назви»"),
        ["a named module with a blank lesson"] = (() => Module(m => m with { Title = "Стан", Lesson = new string(' ', 1200) }), "Модуль «Стан»"),
        ["a short lesson"] = (() => Module(m => m with { Lesson = new string('a', 1199) }), ModuleParts),
        ["a blank practice"] = (() => Module(m => m with { Practice = " " }), ModuleParts),
        ["a short practice"] = (() => Module(m => m with { Practice = new string('a', 299) }), ModuleParts),
        ["nine module questions"] = (() => Module(m => m with { Questions = m.Questions[..9] }), "рівно 10"),
        ["nine final questions"] = (() => Final(Valid.FinalQuestions[..9]), "рівно 10"),
        ["a blank question"] = (() => Question(q => q with { Text = " " }), Answers),
        ["a blank explanation"] = (() => Question(q => q with { Explanation = " " }), Answers),
        ["a blank option"] = (() => Question(q => q with { Options = ["a", "b", "c", " "] }), Answers),
        ["repeated options"] = (() => Question(q => q with { Options = ["a", "b", "c", "a"] }), Answers),
        ["a repeated question"] = (() => Final([Valid.FinalQuestions[0], .. Valid.FinalQuestions[1..].Select(q => q with { Text = Valid.FinalQuestions[0].Text })]), "не можуть повторюватися"),
    };

    public static TheoryData<string> Names() => [.. Cases.Keys];

    [Theory, MemberData(nameof(Names))]
    public void EachBrokenRuleIsNamed(string name)
    {
        var (build, message) = Cases[name];
        Assert.Contains(message, build().Validate());
    }

    [Fact]
    public void ADraftMayBeUnfinishedButNotOverTheLimits()
    {
        Assert.Null(Valid.Validate());
        var draft = Valid with { Outcomes = [], Prerequisites = "", Modules = [Valid.Modules[0] with { Lesson = "", Practice = "", Questions = [] }], FinalQuestions = [] };
        Assert.Null(draft.CheckDraft());
        Assert.NotNull(draft.Validate());
        Assert.NotNull((draft with { Prerequisites = new string('a', 2001) }).CheckDraft());
    }

    [Fact]
    public void KeysAndStoredProgrammesAreReadStrictly()
    {
        Assert.False(Curriculum.IsModuleKey(null));
        Assert.True(Curriculum.IsModuleKey("state-2"));
        Assert.Equal(Valid.ToJson(), Curriculum.FromJson(Valid.ToJson()).ToJson());
        Assert.Throws<InvalidOperationException>(() => Curriculum.FromJson("null"));
        Assert.Equal(0, LearningRules.Progress([], 100));
    }
}
