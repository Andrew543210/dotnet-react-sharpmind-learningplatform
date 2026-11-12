namespace SharpMind.Api.Domain;

public static class AppRoles
{
    public const string Student = "Student";
    public const string Mentor = "Mentor";
    public const string Admin = "Admin";
    public static readonly string[] All = [Student, Mentor, Admin];
}
