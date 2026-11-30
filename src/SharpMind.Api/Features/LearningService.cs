using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

public sealed class LearningService(AppDbContext db)
{
    public async Task<LearningStatus> Status(int enrollmentId, Curriculum content, string? historyFor = null, CancellationToken cancellationToken = default) =>
        (await Statuses([(enrollmentId, content)], historyFor, cancellationToken))[enrollmentId];

    // Loads progress for several enrollments with a fixed number of queries. Only the scores are read; the texts of
    // submitted work are loaded just for the module named in historyFor, where the lesson page shows them.
    public async Task<Dictionary<int, LearningStatus>> Statuses(IReadOnlyCollection<(int EnrollmentId, Curriculum Content)> items,
        string? historyFor = null, CancellationToken cancellationToken = default)
    {
        var ids = items.Select(x => x.EnrollmentId).ToArray();
        var read = (await db.LessonCompletions.Where(x => ids.Contains(x.EnrollmentId)).Select(x => new { x.EnrollmentId, x.ModuleKey }).ToListAsync(cancellationToken))
            .ToLookup(x => x.EnrollmentId, x => x.ModuleKey);
        var attempts = (await db.QuizAttempts.Where(x => ids.Contains(x.EnrollmentId)).OrderByDescending(x => x.SubmittedAt)
            .Select(x => new { x.EnrollmentId, Summary = new AttemptSummary(x.Id, x.AssessmentKey, x.Score, x.SubmittedAt) }).ToListAsync(cancellationToken))
            .ToLookup(x => x.EnrollmentId, x => x.Summary);
        var grades = (await db.Submissions.Where(x => ids.Contains(x.EnrollmentId) && x.Grade != null)
            .GroupBy(x => new { x.EnrollmentId, x.ModuleKey }).Select(g => new { g.Key.EnrollmentId, g.Key.ModuleKey, Grade = g.Max(x => x.Grade!.Value) })
            .ToListAsync(cancellationToken)).ToLookup(x => x.EnrollmentId);
        var history = historyFor is null ? [] : (await db.Submissions.Where(x => ids.Contains(x.EnrollmentId) && x.ModuleKey == historyFor)
            .OrderByDescending(x => x.SubmittedAt)
            .Select(x => new { x.EnrollmentId, x.Id, x.ModuleKey, x.Answer, x.Grade, x.Feedback, x.RubricJson, x.SubmittedAt }).ToListAsync(cancellationToken))
            .Select(x => (x.EnrollmentId, Summary: new SubmissionSummary(x.Id, x.ModuleKey, x.Answer, x.Grade, x.Feedback, Rubric(x.RubricJson), x.SubmittedAt)))
            .ToList();
        var certificates = await db.Certificates.Where(x => ids.Contains(x.EnrollmentId)).ToDictionaryAsync(x => x.EnrollmentId, x => x.Id, cancellationToken);
        return items.ToDictionary(x => x.EnrollmentId, x => Build(x.Content, read[x.EnrollmentId].ToHashSet(), attempts[x.EnrollmentId].ToArray(),
            grades[x.EnrollmentId].ToDictionary(g => g.ModuleKey, g => g.Grade),
            history.Where(h => h.EnrollmentId == x.EnrollmentId).Select(h => h.Summary).ToArray(),
            certificates.TryGetValue(x.EnrollmentId, out var certificate) ? certificate : null));
    }

    public static int[] Rubric(string json) => JsonSerializer.Deserialize<int[]>(json) ?? [];

    private static LearningStatus Build(Curriculum content, HashSet<string> read, AttemptSummary[] attempts, Dictionary<string, int> grades,
        SubmissionSummary[] history, Guid? certificate)
    {
        var modules = content.Modules.Select(m => new ModuleStatus(m.Key, read.Contains(m.Key),
            attempts.Where(a => a.AssessmentKey == m.Key).Select(a => a.Score).DefaultIfEmpty(0).Max(),
            grades.GetValueOrDefault(m.Key))).ToArray();
        var final = attempts.Where(a => a.AssessmentKey == Curriculum.FinalKey).Select(a => a.Score).DefaultIfEmpty(0).Max();
        var unlocked = LearningRules.ModulesComplete(modules);
        return new(modules, final, unlocked, unlocked && final >= LearningRules.FinalPass,
            LearningRules.Progress(modules, final), certificate, attempts, history);
    }
}
