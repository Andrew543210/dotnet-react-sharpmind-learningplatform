namespace SharpMind.Api.Domain;

public static class AppRoles
{
    public const string Student = "Student";
    public const string Mentor = "Mentor";
    public const string Admin = "Admin";
    public static readonly string[] All = [Student, Mentor, Admin];
}

public static class CourseTopics
{
    public const string Programming = "Programming";
    public const string WebDevelopment = "WebDevelopment";
    public const string DataScience = "DataScience";
    public const string DevOps = "DevOps";
    public static readonly string[] All = [Programming, WebDevelopment, DataScience, DevOps];
}

public static class CourseLevels
{
    public const string Beginner = "Beginner";
    public const string Intermediate = "Intermediate";
    public const string Advanced = "Advanced";
    public static readonly string[] All = [Beginner, Intermediate, Advanced];
}
