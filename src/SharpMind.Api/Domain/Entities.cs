using Microsoft.AspNetCore.Identity;

namespace SharpMind.Api.Domain;

public sealed class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public string Role { get; set; } = AppRoles.Student;
    public bool IsDisabled { get; set; }
}

public sealed class Course
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Topic { get; set; } = CourseTopics.Programming;
    public string Level { get; set; } = CourseLevels.Beginner;
    public string MentorId { get; set; } = "";
    public AppUser Mentor { get; set; } = null!;
    public string CurriculumJson { get; private set; } = "{}";
    public bool IsPublished { get; set; }
    public bool IsArchived { get; set; }
    public int Version { get; set; } = 1;

    public void SetCurriculum(Curriculum content)
    {
        CurriculumJson = content.ToJson();
    }
}

public sealed class Enrollment
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string StudentId { get; set; } = "";
    public AppUser Student { get; set; } = null!;
    public string Status { get; set; } = EnrollmentStatus.Pending;
    public string DecisionReason { get; set; } = "";
    public DateTime RequestedAt { get; set; }
}
