using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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
            o.Password.RequiredLength = 15;
            o.Password.RequireDigit = false;
            o.Password.RequireUppercase = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireNonAlphanumeric = false;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<AppDbContext>().AddSignInManager<AppSignInManager>()
            .AddClaimsPrincipalFactory<RoleClaimsFactory>();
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
        // Every endpoint needs a session unless it says otherwise, so a new action without attributes is never public by accident.
        services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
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

    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        app.Use((ctx, next) =>
        {
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.Headers.CacheControl = "no-store";
            return next();
        });
        return app;
    }

    // Turns every failure into a problem response in Ukrainian; unexpected ones are logged with their trace identifier.
    public static WebApplication UseProblemResponses(this WebApplication app)
    {
        var logger = app.Logger;
        app.Use(async (ctx, next) =>
        {
            try { await next(); }
            // Once the body has started (a file download), a problem response can no longer be written; the connection is cut instead.
            catch (Exception ex) when (ctx.Response.HasStarted)
            {
                if (!ctx.RequestAborted.IsCancellationRequested) logger.ResponseFailed(ex, ctx.TraceIdentifier);
                ctx.Abort();
            }
            catch (RuleException ex) { await Results.Problem(ex.Message, statusCode: ex.Status, title: ex.Message).ExecuteAsync(ctx); }
            catch (AntiforgeryValidationException) { await Results.Problem(statusCode: 400, title: "Оновіть сторінку та повторіть дію.").ExecuteAsync(ctx); }
            catch (BadHttpRequestException ex) { await Results.Problem(statusCode: ex.StatusCode, title: "Некоректний або завеликий запит.").ExecuteAsync(ctx); }
            catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested) { ctx.Response.StatusCode = 499; }
            catch (DbUpdateConcurrencyException) { await Results.Problem(statusCode: 409, title: "Дані змінилися. Оновіть сторінку.").ExecuteAsync(ctx); }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            { await Results.Problem(statusCode: 409, title: "Такий запис уже існує. Оновіть сторінку.").ExecuteAsync(ctx); }
            catch (Exception ex)
            {
                logger.RequestFailed(ex, ctx.TraceIdentifier);
                await Results.Problem(statusCode: 500, title: "Не вдалося виконати запит. Спробуйте ще раз.",
                    extensions: new Dictionary<string, object?> { ["traceId"] = ctx.TraceIdentifier }).ExecuteAsync(ctx);
            }
        });
        return app;
    }
}
