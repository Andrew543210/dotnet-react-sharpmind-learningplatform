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
        auth.MapPost("/register", Register).AllowAnonymous();
    }

    private static CsrfToken Csrf(IAntiforgery antiforgery, HttpContext context) => new(antiforgery.GetAndStoreTokens(context).RequestToken);

    private static async Task<Results<Ok<UserProfile>, NoContent>> Me(ClaimsPrincipal principal, UserManager<AppUser> users)
    {
        if (principal.Identity?.IsAuthenticated != true) return TypedResults.NoContent();
        return TypedResults.Ok(Profile(await users.GetUserAsync(principal) ?? throw Missing()));
    }

    private static async Task<UserProfile> Register(RegisterRequest request, CurrentUser me, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        Require(me.VisitorId is null, "Спершу вийдіть з поточного облікового запису.", 409);
        Require(request.FullName.Trim().Length >= 2, "Укажіть повне ім’я.");
        var email = request.Email.Trim();
        var user = new AppUser { UserName = email, Email = email, FullName = request.FullName.Trim() };
        var result = await users.CreateAsync(user, request.Password);
        Require(result.Succeeded, "Не вдалося зареєструватися. Перевірте дані або скористайтеся входом.");
        await signIn.SignInAsync(user, isPersistent: false);
        return Profile(user);
    }

    private static UserProfile Profile(AppUser u) => new(u.Id, u.FullName, u.Email, u.Role);
}
