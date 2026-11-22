namespace SharpMind.Api.Features;

public sealed record CsrfToken(string? Token);
public sealed record UserProfile(string Id, string FullName, string? Email, string Role);
