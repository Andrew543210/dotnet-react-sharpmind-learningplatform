using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class LearningEndpoints
{
    public static void MapLearning(this IEndpointRouteBuilder api)
    {
        var learning = api.MapGroup("/learning/{courseId:int}").WithTags("Learning").RequireRole(AppRoles.Student);
        learning.MapGet("/modules/{key}", Module);
        learning.MapPost("/modules/{key}/complete", Complete);
        learning.MapPost("/modules/{key}/submissions", SubmitPractice);
        learning.MapGet("/quizzes/{key}", Quiz);
        learning.MapPost("/quizzes/{key}", SubmitQuiz);
        learning.MapPost("/certificate", Certify);
    }

    private static async Task<ModulePage> Module(int courseId, string key,
        CurrentUser me, AppDbContext db, LearningService learning, CancellationToken aborted)
    {
        var (enrollment, content) = await Open(db, await FindEnrollment(db, me, courseId, aborted), aborted);
        var module = content.FindModule(key) ?? throw Missing();
        var media = await db.CourseMedia.Where(m => m.CourseId == courseId && m.ModuleKey == key).OrderBy(m => m.CreatedAt)
            .Select(MediaItem.Selector).ToListAsync(aborted);
        return new(module.Key, module.Title, module.Lesson, module.Practice, new(courseId, enrollment.Course.Title),
            ModuleOutline.Of(content), LearningRules.Public, await learning.Status(enrollment.Id, content, key, aborted), media);
    }

    private static async Task<NoContent> Complete(int courseId, string key, CurrentUser me, AppDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Open(db, await db.LockEnrollment(courseId, me.Id));
        Require(content.FindModule(key) is not null, "Модуль не знайдено.", 404);
        if (!await db.LessonCompletions.AnyAsync(x => x.EnrollmentId == enrollment.Id && x.ModuleKey == key))
            db.LessonCompletions.Add(new LessonCompletion { EnrollmentId = enrollment.Id, ModuleKey = key });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return TypedResults.NoContent();
    }

    private static async Task<QuizPage> Quiz(int courseId, string key,
        CurrentUser me, AppDbContext db, LearningService learning, CancellationToken aborted)
    {
        var (enrollment, content) = await Open(db, await FindEnrollment(db, me, courseId, aborted), aborted);
        var questions = Questions(content, key, enrollment.Id);
        var status = await learning.Status(enrollment.Id, content, cancellationToken: aborted);
        RequireUnlocked(key, status);
        return new(key, LearningRules.PassScore(key), LearningRules.DailyAttempts(key), LearningRules.QuizCooldownSeconds,
            questions.Select(q => new QuizQuestion(q.Id, q.Text, q.Options)), status.Attempts.Where(a => a.AssessmentKey == key));
    }

    private static async Task<QuizResult> SubmitQuiz(int courseId, string key, QuizRequest request,
        CurrentUser me, AppDbContext db, LearningService learning, TimeProvider clock)
    {
        Require(request.RequestId != Guid.Empty, "Потрібен ідентифікатор спроби.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Open(db, await db.LockEnrollment(courseId, me.Id));
        var questions = Questions(content, key, enrollment.Id);
        var score = LearningRules.Score(questions, request.Answers) ?? throw new RuleException(400, "Дайте одну відповідь на кожне питання тесту.");
        var existing = await db.QuizAttempts.FindAsync(request.RequestId);
        if (existing is not null)
        {
            Require(existing.EnrollmentId == enrollment.Id && existing.AssessmentKey == key && SameAnswers(existing.AnswersJson, request.Answers),
                "Ідентифікатор спроби вже використано.", 409);
            return Result(questions, request.Answers, existing.Score, key);
        }
        var status = await learning.Status(enrollment.Id, content);
        RequireUnlocked(key, status);
        var now = clock.UtcNow();
        Require(LearningRules.CheckAttempt(key, status.Attempts.Where(a => a.AssessmentKey == key).Select(a => (a.Score, a.SubmittedAt)).ToArray(), now));
        db.QuizAttempts.Add(new QuizAttempt
        {
            Id = request.RequestId,
            EnrollmentId = enrollment.Id,
            AssessmentKey = key,
            AnswersJson = JsonSerializer.Serialize(request.Answers),
            Score = score,
            SubmittedAt = now
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result(questions, request.Answers, score, key);
    }

    private static async Task<CreatedGuid> SubmitPractice(int courseId, string key, SubmissionRequest request, CurrentUser me, AppDbContext db, TimeProvider clock)
    {
        Require(request.RequestId != Guid.Empty && request.Answer.Trim().Length >= 80, "Додайте код, пояснення й перевірки (від 80 символів).");
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Open(db, await db.LockEnrollment(courseId, me.Id));
        Require(content.FindModule(key) is not null, "Модуль не знайдено.", 404);
        var existing = await db.Submissions.FindAsync(request.RequestId);
        if (existing is not null)
        {
            Require(existing.EnrollmentId == enrollment.Id && existing.ModuleKey == key && existing.Answer == request.Answer, "Ідентифікатор роботи вже використано.", 409);
            return new(existing.Id);
        }
        Require(LearningRules.CheckSubmission(await db.Submissions
            .Where(s => s.EnrollmentId == enrollment.Id && s.ModuleKey == key).Select(s => s.Grade).ToListAsync()));
        db.Submissions.Add(new Submission
        {
            Id = request.RequestId,
            EnrollmentId = enrollment.Id,
            ModuleKey = key,
            Answer = request.Answer,
            SubmittedAt = clock.UtcNow()
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(request.RequestId);
    }

    private static async Task<CreatedGuid> Certify(int courseId, CurrentUser me, AppDbContext db, LearningService learning, TimeProvider clock)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Open(db, await db.LockEnrollment(courseId, me.Id));
        var status = await learning.Status(enrollment.Id, content);
        if (status.CertificateId is { } issued) return new(issued);
        Require(status.CanCertify, "Вимоги для сертифіката ще не виконано.", 409);
        await db.Entry(enrollment).Reference(e => e.Student).LoadAsync();
        await db.Entry(enrollment.Course).Reference(c => c.Mentor).LoadAsync();
        var certificate = new Certificate
        {
            EnrollmentId = enrollment.Id,
            FullName = enrollment.Student.FullName,
            CourseTitle = enrollment.Course.Title,
            MentorName = enrollment.Course.Mentor.FullName,
            FinalScore = status.FinalScore,
            IssuedAt = clock.UtcNow()
        };
        db.Certificates.Add(certificate);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(certificate.Id);
    }

    private static Task<Enrollment?> FindEnrollment(AppDbContext db, CurrentUser me, int courseId, CancellationToken aborted) =>
        db.Enrollments.SingleOrDefaultAsync(e => e.CourseId == courseId && e.StudentId == me.Id, aborted);

    // Only an approved student gets the programme; for anyone else it does not exist.
    private static async Task<(Enrollment Enrollment, Curriculum Content)> Open(AppDbContext db, Enrollment? enrollment, CancellationToken aborted = default)
    {
        if (enrollment?.Status != EnrollmentStatus.Approved) throw Missing();
        await db.Entry(enrollment).Reference(e => e.Course).LoadAsync(aborted);
        return (enrollment, Curriculum.FromJson(enrollment.Course.CurriculumJson));
    }

    private static Question[] Questions(Curriculum content, string key, int enrollmentId)
    {
        var questions = key == Curriculum.FinalKey ? content.FinalQuestions : content.FindModule(key)?.Questions ?? throw Missing();
        return [.. questions.Select(q => q.ShownTo(enrollmentId))];
    }

    private static void RequireUnlocked(string key, LearningStatus status) =>
        Require(key != Curriculum.FinalKey || status.FinalUnlocked, "Спочатку завершіть усі модулі.", 409);

    private static bool SameAnswers(string storedJson, Dictionary<string, int> answers)
    {
        var stored = JsonSerializer.Deserialize<Dictionary<string, int>>(storedJson)!;
        return stored.Count == answers.Count && !stored.Except(answers).Any();
    }

    // Correct options and explanations are revealed only after a passing attempt. Returning them after a
    // failed attempt would let the next attempt copy the key and make the pass threshold meaningless.
    private static QuizResult Result(Question[] questions, Dictionary<string, int> answers, int score, string key)
    {
        var passed = score >= LearningRules.PassScore(key);
        return new(score, passed, passed
            ? questions.Select(q => new AnswerReview(q.Id, q.Text, answers[q.Id], q.Correct, q.Options, q.Explanation)).ToArray()
            : []);
    }
}
