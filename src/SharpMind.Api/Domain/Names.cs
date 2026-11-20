using System.Linq.Expressions;

namespace SharpMind.Api.Domain;

public static class AppRoles
{
    public const string Student = "Student";
    public const string Mentor = "Mentor";
    public const string Admin = "Admin";
    public const string Staff = Mentor + "," + Admin;
    public const string Pattern = "^(" + Student + "|" + Mentor + "|" + Admin + ")$";
    public static readonly string[] All = [Student, Mentor, Admin];
    public static bool IsStaff(string role) => role is Mentor or Admin;
    // Only active staff may own, publish or restore a course.
    public static readonly Expression<Func<AppUser, bool>> ActiveStaff = u => !u.IsDisabled && (u.Role == Mentor || u.Role == Admin);
}

public static class EnrollmentStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string DecisionPattern = "^(" + Approved + "|" + Rejected + ")$";
    public static readonly string[] All = [Pending, Approved, Rejected];
}

public static class CourseTopics
{
    public const string Programming = "Programming";
    public const string WebDevelopment = "WebDevelopment";
    public const string DataScience = "DataScience";
    public const string DevOps = "DevOps";
    public const string Pattern = "^(" + Programming + "|" + WebDevelopment + "|" + DataScience + "|" + DevOps + ")$";
    public static readonly string[] All = [Programming, WebDevelopment, DataScience, DevOps];
}

public static class CourseLevels
{
    public const string Beginner = "Beginner";
    public const string Intermediate = "Intermediate";
    public const string Advanced = "Advanced";
    public const string Pattern = "^(" + Beginner + "|" + Intermediate + "|" + Advanced + ")$";
    public static readonly string[] All = [Beginner, Intermediate, Advanced];
}
