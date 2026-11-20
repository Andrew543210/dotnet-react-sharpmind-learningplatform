using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Authorize(Roles = AppRoles.Student), Route("api/learning/{courseId:int}")]
public sealed class LearningController(AppDbContext db, LearningService learning) : ApiController
{
    private async Task<(Enrollment Enrollment, Curriculum Content)> Access(int courseId, bool locked = false)
    {
        var enrollment = locked ? await db.LockEnrollment(courseId, UserId)
            : await db.Enrollments.SingleOrDefaultAsync(e => e.CourseId == courseId && e.StudentId == UserId, Aborted);
        if (enrollment?.Status != EnrollmentStatus.Approved) throw Missing();
        await db.Entry(enrollment).Reference(e => e.Course).LoadAsync(Aborted);
        return (enrollment, Curriculum.FromJson(enrollment.Course.CurriculumJson));
    }

    [HttpGet("modules/{key}")]
    public async Task<ModulePage> Module(int courseId, string key)
    {
        var (enrollment, content) = await Access(courseId);
        var module = content.FindModule(key) ?? throw Missing();
        var media = await db.CourseMedia.Where(m => m.CourseId == courseId && m.ModuleKey == key).OrderBy(m => m.CreatedAt)
            .Select(MediaItem.Selector).ToListAsync(Aborted);
        return new(module.Key, module.Title, module.Minutes, module.Lesson, module.Practice, new(courseId, enrollment.Course.Title),
            ModuleOutline.Of(content), LearningRules.Public, await learning.Status(enrollment.Id, content, Aborted, key), media);
    }

    [HttpPost("modules/{key}/complete")]
    public async Task<IActionResult> Complete(int courseId, string key)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Access(courseId, locked: true);
        Require(content.FindModule(key) is not null, "Модуль не знайдено.", 404);
        if (!await db.LessonCompletions.AnyAsync(x => x.EnrollmentId == enrollment.Id && x.ModuleKey == key, Aborted))
            db.LessonCompletions.Add(new LessonCompletion { EnrollmentId = enrollment.Id, ModuleKey = key });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpGet("quizzes/{key}")]
    public async Task<QuizPage> Quiz(int courseId, string key)
    {
        var (enrollment, content) = await Access(courseId);
        var questions = Questions(content, key);
        var status = await learning.Status(enrollment.Id, content, Aborted);
        RequireUnlocked(key, status);
        return new(key, LearningRules.PassScore(key), LearningRules.DailyAttempts(key), LearningRules.QuizCooldownSeconds,
            questions.Select(q => new QuizQuestion(q.Id, q.Text, Shuffled(q.Options))), status.Attempts.Where(a => a.AssessmentKey == key));
    }

    [HttpPost("quizzes/{key}")]
    public async Task<QuizResult> SubmitQuiz(int courseId, string key, QuizRequest request)
    {
        Require(request.RequestId != Guid.Empty, "Потрібен ідентифікатор спроби.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Access(courseId, locked: true);
        var questions = Questions(content, key);
        var score = LearningRules.Score(questions, request.Answers) ?? throw new RuleException(400, "Дайте одну відповідь на кожне питання тесту.");
        var existing = await db.QuizAttempts.FindAsync(request.RequestId);
        if (existing is not null)
        {
            Require(existing.EnrollmentId == enrollment.Id && existing.AssessmentKey == key && SameAnswers(existing.AnswersJson, request.Answers),
                "Ідентифікатор спроби вже використано.", 409);
            return Result(questions, request.Answers, existing.Score, key);
        }
        var status = await learning.Status(enrollment.Id, content, Aborted);
        RequireUnlocked(key, status);
        Require(LearningRules.CheckAttempt(key, status.Attempts.Where(a => a.AssessmentKey == key).Select(a => (a.Score, a.SubmittedAt)).ToArray(), Now));
        db.QuizAttempts.Add(new QuizAttempt
        {
            Id = request.RequestId,
            EnrollmentId = enrollment.Id,
            AssessmentKey = key,
            AnswersJson = JsonSerializer.Serialize(request.Answers),
            Score = score,
            SubmittedAt = Now
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result(questions, request.Answers, score, key);
    }

    [HttpPost("modules/{key}/submissions")]
    public async Task<CreatedGuid> SubmitPractice(int courseId, string key, SubmissionRequest request)
    {
        Require(request.RequestId != Guid.Empty && request.Answer.Trim().Length >= 80, "Додайте код, пояснення й перевірки (від 80 символів).");
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Access(courseId, locked: true);
        Require(content.FindModule(key) is not null, "Модуль не знайдено.", 404);
        var existing = await db.Submissions.FindAsync(request.RequestId);
        if (existing is not null)
        {
            Require(existing.EnrollmentId == enrollment.Id && existing.ModuleKey == key && existing.Answer == request.Answer, "Ідентифікатор роботи вже використано.", 409);
            return new(existing.Id);
        }
        Require(LearningRules.CheckSubmission(await db.Submissions.Where(s => s.EnrollmentId == enrollment.Id && s.ModuleKey == key).Select(s => s.Grade).ToListAsync(Aborted)));
        db.Submissions.Add(new Submission { Id = request.RequestId, EnrollmentId = enrollment.Id, ModuleKey = key, Answer = request.Answer, SubmittedAt = Now });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(request.RequestId);
    }

    [HttpPost("certificate")]
    public async Task<CreatedGuid> Certify(int courseId)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var (enrollment, content) = await Access(courseId, locked: true);
        var status = await learning.Status(enrollment.Id, content, Aborted);
        if (status.CertificateId is { } issued) return new(issued);
        Require(status.CanCertify, "Вимоги для сертифіката ще не виконано.", 409);
        await db.Entry(enrollment).Reference(e => e.Student).LoadAsync(Aborted);
        await db.Entry(enrollment.Course).Reference(c => c.Mentor).LoadAsync(Aborted);
        var certificate = new Certificate
        {
            EnrollmentId = enrollment.Id,
            FullName = enrollment.Student.FullName,
            CourseTitle = enrollment.Course.Title,
            MentorName = enrollment.Course.Mentor.FullName,
            FinalScore = status.FinalScore,
            IssuedAt = Now
        };
        db.Certificates.Add(certificate);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(certificate.Id);
    }

    private static Question[] Questions(Curriculum content, string key) => key == Curriculum.FinalKey ? content.FinalQuestions
        : content.FindModule(key)?.Questions ?? throw Missing();

    private static void RequireUnlocked(string key, LearningStatus status) =>
        Require(key != Curriculum.FinalKey || status.FinalUnlocked, "Спочатку завершіть усі модулі.", 409);

    // Every option keeps its number as the value, so the order shown says nothing about the correct one.
    private static QuizOption[] Shuffled(string[] options)
    {
        var shuffled = options.Select((text, index) => new QuizOption(index, text)).ToArray();
        RandomNumberGenerator.Shuffle(shuffled.AsSpan());
        return shuffled;
    }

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
