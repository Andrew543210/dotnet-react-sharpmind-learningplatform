namespace SharpMind.Api.Features;

public sealed record CsrfToken(string? Token);
public sealed record UserProfile(string Id, string FullName, string? Email, string Role);

public sealed record CourseCard(int Id, string Slug, string Title, string Description, string Topic, string Level,
    string MentorName, int ModuleCount, int Minutes, bool IsPublished, bool IsArchived, int Version);
public sealed record EnrollmentCreated(int Id, string Status);

public sealed record StaffEnrollment(int Id, int CourseId, string CourseTitle, string StudentName, string Status, string DecisionReason, DateTime RequestedAt);
