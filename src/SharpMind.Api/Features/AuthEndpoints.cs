using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;
using static SharpMind.Api.Features.Rule;

namespace SharpMind.Api.Features;

public static class AuthEndpoints
{
    private const string SignInRefused = "Невірні дані входу або вхід тимчасово недоступний.";
    private static readonly AppUser TimingUser = new();
    private static string? timingHash;

    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Accounts");
        auth.MapGet("/csrf", Csrf).AllowAnonymous();
        auth.MapGet("/me", Me).AllowAnonymous();
        auth.MapPost("/register", Register).AllowAnonymous().RequireRateLimiting(RateLimits.Auth);
        auth.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(RateLimits.Auth);
        auth.MapPost("/logout", Logout);
        auth.MapPost("/password", ChangePassword).RequireRateLimiting(RateLimits.Auth);
    }

    // The page compares the account with the one it shows: another tab may have signed in as somebody else.
    private static CsrfToken Csrf(IAntiforgery antiforgery, CurrentUser me, HttpContext context) =>
        new(antiforgery.GetAndStoreTokens(context).RequestToken, me.VisitorId);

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
        Require(result.Succeeded, TooPredictable(result) ?? "Не вдалося зареєструватися. Перевірте дані або скористайтеся входом.");
        await signIn.SignInAsync(user, isPersistent: false);
        return Profile(user);
    }

    private static async Task<UserProfile> Login(LoginRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            HashForTiming(users.PasswordHasher, request.Password);
            throw new RuleException(401, SignInRefused);
        }
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        // A blocked or locked account is refused before its password is checked; the same hashing work keeps the answer
        // time equal to a wrong password, so it does not reveal that the account exists.
        if (result.IsNotAllowed || result.IsLockedOut) HashForTiming(users.PasswordHasher, request.Password);
        Require(result.Succeeded, SignInRefused, 401);
        await signIn.SignInAsync(user, isPersistent: false);
        return Profile(user);
    }

    private static async Task<NoContent> Logout(ClaimsPrincipal principal, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        // A new stamp ends every copy of this session, so a cookie left on a shared computer stops working too.
        if (await users.GetUserAsync(principal) is { } user) await users.UpdateSecurityStampAsync(user);
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ChangePassword(PasswordRequest request, ClaimsPrincipal principal,
        UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(principal) ?? throw Missing();
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        Require(result.Succeeded, TooPredictable(result) ?? "Перевірте поточний пароль. Новий пароль має містити 15–128 символів.");
        await signIn.RefreshSignInAsync(user);
        return TypedResults.NoContent();
    }

    private static UserProfile Profile(AppUser u) => new(u.Id, u.FullName, u.Email, u.Role);

    // The only refusal with its own message: it says nothing about other accounts, and the person has to know what to change.
    private static string? TooPredictable(IdentityResult result) =>
        result.Errors.FirstOrDefault(e => e.Code == nameof(PasswordRules.TooPredictable))?.Description;

    private static void HashForTiming(IPasswordHasher<AppUser> hasher, string password)
    {
        timingHash ??= hasher.HashPassword(TimingUser, Guid.NewGuid().ToString());
        _ = hasher.VerifyHashedPassword(TimingUser, timingHash, password);
    }
}
