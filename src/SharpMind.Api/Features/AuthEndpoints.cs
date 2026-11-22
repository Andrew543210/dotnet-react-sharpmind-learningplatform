using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using SharpMind.Api.Domain;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/csrf", Csrf).AllowAnonymous();
        auth.MapGet("/me", Me).AllowAnonymous();
    }

    private static CsrfToken Csrf(IAntiforgery antiforgery, HttpContext context) => new(antiforgery.GetAndStoreTokens(context).RequestToken);

    private static async Task<Results<Ok<UserProfile>, NoContent>> Me(ClaimsPrincipal principal, UserManager<AppUser> users)
    {
        if (principal.Identity?.IsAuthenticated != true) return TypedResults.NoContent();
        return TypedResults.Ok(Profile(await users.GetUserAsync(principal) ?? throw Missing()));
    }

    private static UserProfile Profile(AppUser u) => new(u.Id, u.FullName, u.Email, u.Role);
}
