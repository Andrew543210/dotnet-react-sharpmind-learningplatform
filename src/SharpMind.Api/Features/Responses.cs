namespace SharpMind.Api.Features;

public sealed record PagedList<T>(int Total, int Page, IReadOnlyList<T> Items);
public sealed record CreatedNumber(int Id);
public sealed record CreatedGuid(Guid Id);

public sealed record CsrfToken(string? Token);
public sealed record UserProfile(string Id, string FullName, string? Email, string Role);
