using System.Security.Claims;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Features;

// The person behind a request. An endpoint asks for it as a parameter; the visitor of a public page has no id.
public sealed record CurrentUser(string? VisitorId, bool IsAdmin)
{
    public string Id => VisitorId ?? throw new RuleException(401, "Увійдіть до облікового запису.");

    public static ValueTask<CurrentUser> BindAsync(HttpContext context) =>
        ValueTask.FromResult(new CurrentUser(context.User.FindFirstValue(ClaimTypes.NameIdentifier), context.User.IsInRole(AppRoles.Admin)));
}
