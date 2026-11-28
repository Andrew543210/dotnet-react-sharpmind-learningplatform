using System.Text.RegularExpressions;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed record CourseSeed(string Slug, string Title, string Description, string Topic, string Level, Curriculum Content)
{
    // An imported course passes the same rules as one saved in the studio, so it can be edited and published later.
    public string? Error()
    {
        if (Slug is null || Slug.Length > 100 || !Regex.IsMatch(Slug, Course.SlugPattern, RegexOptions.NonBacktracking)) return "slug must be lowercase words joined by hyphens, up to 100 characters.";
        if (Title?.Trim().Length is not (>= 5 and <= 160)) return "title must have 5–160 characters.";
        if (Description?.Trim().Length is not (>= 40 and <= 2400)) return "description must have 40–2400 characters.";
        if (!CourseTopics.All.Contains(Topic)) return $"topic must be one of {string.Join(", ", CourseTopics.All)}.";
        if (!CourseLevels.All.Contains(Level)) return $"level must be one of {string.Join(", ", CourseLevels.All)}.";
        return Content is null ? "content is missing." : Content.Validate();
    }

    public Course ToCourse(string mentorId)
    {
        var course = new Course { Slug = Slug, Title = Title, Description = Description, Topic = Topic, Level = Level, MentorId = mentorId, IsPublished = true };
        course.SetCurriculum(Content);
        return course;
    }
}
