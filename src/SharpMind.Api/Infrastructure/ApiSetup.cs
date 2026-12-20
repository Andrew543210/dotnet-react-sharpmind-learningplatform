using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using SharpMind.Api.Domain;
using SharpMind.Api.Features;

namespace SharpMind.Api.Infrastructure;

public static class ApiSetup
{
    // Development and the test host run over plain HTTP on one machine; everything else is treated as public.
    public static bool IsLocal(this IHostEnvironment environment) => environment.IsDevelopment() || environment.IsEnvironment("Testing");

    public static IServiceCollection AddSessions(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        // Session and CSRF cookies are encrypted with these keys, so they must survive a restart outside local runs.
        var protection = services.AddDataProtection().SetApplicationName("SharpMind");
        var keyPath = configuration["DataProtection:KeyPath"];
        if (!string.IsNullOrWhiteSpace(keyPath)) protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
        else if (Storage.NeedsDurablePaths(environment)) throw new InvalidOperationException("Set DataProtection__KeyPath to a durable, access-restricted directory.");
        services.AddIdentityCore<AppUser>(o =>
        {
            o.User.RequireUniqueEmail = true;
            // The e-mail is also the user name, and its form is already checked, so no letters are refused here.
            o.User.AllowedUserNameCharacters = "";
            o.Password.RequiredLength = 15;
            o.Password.RequireDigit = false;
            o.Password.RequireUppercase = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireNonAlphanumeric = false;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<AppDbContext>().AddSignInManager<AppSignInManager>()
            .AddClaimsPrincipalFactory<RoleClaimsFactory>().AddPasswordValidator<PasswordRules>();
        services.Configure<PasswordHasherOptions>(o => o.IterationCount = 220_000);
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        // Over HTTPS the __Host- prefix makes browsers refuse the cookie unless it is Secure, host-only and for the whole site.
        var (cookiePrefix, securePolicy) = environment.IsLocal() ? ("", CookieSecurePolicy.SameAsRequest) : ("__Host-", CookieSecurePolicy.Always);
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = cookiePrefix + "SharpMind.Session";
            o.Cookie.Path = "/";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = securePolicy;
            o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.SlidingExpiration = false;
            o.Events.OnRedirectToLogin = ctx => Results.Problem(statusCode: 401, title: "Сесія завершилась. Увійдіть до облікового запису.").ExecuteAsync(ctx.HttpContext);
            o.Events.OnRedirectToAccessDenied = ctx => Results.Problem(statusCode: 403, title: "Для цієї дії немає доступу.").ExecuteAsync(ctx.HttpContext);
        });
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        // Every endpoint needs a session unless it says otherwise, so a new one is never public by accident.
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-CSRF-TOKEN";
            o.Cookie.Name = cookiePrefix + "SharpMind.Csrf";
            o.Cookie.Path = "/";
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = securePolicy;
        });
        return services;
    }

    // Failures leave the endpoints as exceptions, a request that cannot be read included, and one handler answers them all.
    public static IServiceCollection AddProblemResponses(this IServiceCollection services)
    {
        services.AddExceptionHandler<FailureHandler>();
        services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
        return services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            if (ctx.ProblemDetails is HttpValidationProblemDetails) ctx.ProblemDetails.Title = "Перевірте заповнені поля.";
        });
    }

    // Client addresses and the scheme are taken only from the one proxy named in the configuration.
    public static WebApplicationBuilder AddTrustedProxy(this WebApplicationBuilder builder)
    {
        var address = builder.Configuration["ReverseProxy:Address"];
        if (string.IsNullOrWhiteSpace(address)) return builder;
        if (!IPAddress.TryParse(address, out var proxy)) throw new InvalidOperationException("ReverseProxy__Address must be the trusted proxy IP address.");
        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            o.KnownProxies.Add(proxy);
            o.ForwardLimit = 1;
        });
        return builder;
    }

    // Every API request that can change something must carry the token of this session.
    public static WebApplication UseCsrfProtection(this WebApplication app)
    {
        app.Use(async (ctx, next) =>
        {
            var method = ctx.Request.Method;
            var readOnly = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
            if (!readOnly && ctx.Request.Path.StartsWithSegments("/api"))
                await ctx.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(ctx);
            await next();
        });
        return app;
    }

    // Set as the response starts, because the exception handler clears the headers of a failed request.
    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        app.Use((ctx, next) =>
        {
            ctx.Response.OnStarting(() =>
            {
                var headers = ctx.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                if (ctx.Request.Path.StartsWithSegments("/api"))
                {
                    headers.CacheControl = "no-store";
                    headers["X-Robots-Tag"] = "noindex";
                }
                return Task.CompletedTask;
            });
            return next();
        });
        return app;
    }
}
