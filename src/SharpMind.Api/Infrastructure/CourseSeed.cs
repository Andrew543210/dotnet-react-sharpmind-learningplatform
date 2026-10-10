using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed record CourseSeed(string Slug, string Title, string Description, string Topic, string Level, Curriculum Content);
