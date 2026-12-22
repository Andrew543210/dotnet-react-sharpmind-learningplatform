using System.Linq.Expressions;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Features;

public sealed record PagedList<T>(int Total, int Page, IReadOnlyList<T> Items);
public sealed record CreatedNumber(int Id);
public sealed record CreatedGuid(Guid Id);

public sealed record CsrfToken(string? Token);
public sealed record UserProfile(string Id, string FullName, string? Email, string Role);
public sealed record UserAccount(string Id, string FullName, string? Email, string Role, bool IsDisabled);
public sealed record MentorOption(string Id, string FullName);

public sealed record CourseCard(int Id, string Slug, string Title, string Description, string Topic, string Level,
    string MentorName, int ModuleCount, int Minutes, bool IsPublished, bool IsArchived, int Version);
public sealed record ModuleOutline(string Key, string Title, int Minutes)
{
    public static IEnumerable<ModuleOutline> Of(Curriculum content) => content.Modules.Select(m => new ModuleOutline(m.Key, m.Title, m.Minutes));
}
public sealed record EnrollmentState(int Id, string Status, string DecisionReason);
public sealed record EnrollmentCreated(int Id, string Status);
public sealed record CourseDetails(CourseCard Course, string[] Outcomes, string Prerequisites, IEnumerable<ModuleOutline> Modules,
    EnrollmentState? Enrollment, LearningStatus? Status, PassRules Rules);
public sealed record ProgressSummary(int Progress, Guid? CertificateId);
public sealed record MyCourse(CourseCard Course, string EnrollmentStatus, string DecisionReason, ProgressSummary? Status);
public sealed record RankingRow(int Rank, string Alias, bool IsMe, int Points);

public sealed record AttemptSummary(Guid Id, string AssessmentKey, int Score, DateTime SubmittedAt);
public sealed record SubmissionSummary(Guid Id, string ModuleKey, string Answer, int? Grade, string Feedback, int[] Rubric, DateTime SubmittedAt);
public sealed record LearningStatus(ModuleStatus[] Modules, int FinalScore, bool FinalUnlocked, bool CanCertify,
    int Progress, Guid? CertificateId, AttemptSummary[] Attempts, SubmissionSummary[] Submissions);
public sealed record CourseReference(int Id, string Title);
public sealed record MediaItem(Guid Id, string ModuleKey, string Title, string ContentType, string Transcript, long Length, bool HasCaptions)
{
    public static readonly Expression<Func<CourseMedia, MediaItem>> Selector = m =>
        new MediaItem(m.Id, m.ModuleKey, m.Title, m.ContentType, m.Transcript, m.Length, m.Captions != "");
}
// The outline and rules let the lesson page render from one request instead of also loading course details.
public sealed record ModulePage(string Key, string Title, int Minutes, string Lesson, string Practice, CourseReference Course,
    IEnumerable<ModuleOutline> Modules, PassRules Rules, LearningStatus Status, IReadOnlyList<MediaItem> Media);
public sealed record QuizOption(int Value, string Text);
public sealed record QuizQuestion(string Id, string Text, IEnumerable<QuizOption> Options);
public sealed record QuizPage(string Key, int PassScore, int DailyAttempts, int CooldownSeconds,
    IEnumerable<QuizQuestion> Questions, IEnumerable<AttemptSummary> Attempts);
public sealed record AnswerReview(string Id, string Text, int Selected, int Correct, string[] Options, string Explanation);
public sealed record QuizResult(int Score, bool Passed, IReadOnlyList<AnswerReview> Feedback);
public sealed record CertificateView(Guid Id, string FullName, string CourseTitle, string MentorName, int FinalScore, DateTime IssuedAt);

public sealed record StaffCourse(int Id, string Title, bool IsPublished, bool IsArchived, int Version, string MentorName,
    int Students, int Pending, int Certificates);
public sealed record EditableCourse(int Id, string Slug, string Title, string Description, string Topic, string Level,
    bool IsPublished, bool IsArchived, int Version, string MentorId, Curriculum Content, bool ContentLocked);
public sealed record StaffEnrollment(int Id, int CourseId, string CourseTitle, string StudentName, string Status, string DecisionReason, DateTime RequestedAt);
public sealed record StaffSubmission(Guid Id, string ModuleKey, string Answer, int? Grade, string Feedback, int[] Rubric, DateTime SubmittedAt,
    int CourseId, string CourseTitle, string StudentName);
public sealed record UploadedMedia(Guid Id, string Title, string ContentType, long Length, string ModuleKey);
public sealed record TicketView(Guid Id, string Subject, string Message, string Reply, DateTime CreatedAt, DateTime? ResolvedAt, string UserName);
