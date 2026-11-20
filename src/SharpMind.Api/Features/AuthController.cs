using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SharpMind.Api.Domain;
using SharpMind.Api.Infrastructure;

namespace SharpMind.Api.Features;

[Route("api/auth")]
public sealed class AuthController(UserManager<AppUser> users, SignInManager<AppUser> signIn) : ApiController
{
    private const string SignInRefused = "Невірні дані входу або вхід тимчасово недоступний.";
    private static readonly AppUser TimingUser = new();
    private static readonly string TimingHash = new PasswordHasher<AppUser>().HashPassword(TimingUser, Guid.NewGuid().ToString());

    [AllowAnonymous, HttpGet("csrf")]
    public CsrfToken Csrf(IAntiforgery antiforgery) => new(antiforgery.GetAndStoreTokens(HttpContext).RequestToken);

    [AllowAnonymous, HttpGet("me")]
    public async Task<UserProfile?> Me() => User.Identity?.IsAuthenticated != true ? null : Profile(await users.GetUserAsync(User) ?? throw Missing());

    [AllowAnonymous, HttpPost("register"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<UserProfile> Register(RegisterRequest request)
    {
        Require(User.Identity?.IsAuthenticated != true, "Спершу вийдіть з поточного облікового запису.", 409);
        Require(request.FullName.Trim().Length >= 2, "Укажіть повне ім’я.");
        var email = request.Email.Trim();
        var user = new AppUser { UserName = email, Email = email, FullName = request.FullName.Trim() };
        var result = await users.CreateAsync(user, request.Password);
        Require(result.Succeeded, "Не вдалося зареєструватися. Перевірте дані або скористайтеся входом.");
        await signIn.SignInAsync(user, isPersistent: false);
        return Profile(user);
    }

    [AllowAnonymous, HttpPost("login"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<UserProfile> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            HashForTiming(request.Password);
            throw new RuleException(401, SignInRefused);
        }
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        // A blocked or locked account is refused before its password is checked; the same hashing work keeps the answer
        // time equal to a wrong password, so it does not reveal that the account exists.
        if (result.IsNotAllowed || result.IsLockedOut) HashForTiming(request.Password);
        Require(result.Succeeded, SignInRefused, 401);
        await signIn.SignInAsync(user, isPersistent: false);
        return Profile(user);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        // A new stamp ends every copy of this session, so a cookie left on a shared computer stops working too.
        if (await users.GetUserAsync(User) is { } user) await users.UpdateSecurityStampAsync(user);
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpPost("password"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<IActionResult> Password(PasswordRequest request)
    {
        var user = await users.GetUserAsync(User) ?? throw Missing();
        Require((await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword)).Succeeded,
            "Перевірте поточний пароль. Новий пароль має містити 15–128 символів.");
        await signIn.RefreshSignInAsync(user);
        return NoContent();
    }

    private static UserProfile Profile(AppUser u) => new(u.Id, u.FullName, u.Email, u.Role);
    private static void HashForTiming(string password) => _ = new PasswordHasher<AppUser>().VerifyHashedPassword(TimingUser, TimingHash, password);
}
