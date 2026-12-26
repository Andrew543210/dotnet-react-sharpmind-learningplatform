using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Features;
using SharpMind.Api.Infrastructure;

if (args.Contains("--healthcheck")) return await Health.Probe();

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1_048_576);
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Set ConnectionStrings__Database.")));
builder.Services.AddSessions(builder.Configuration, builder.Environment);
builder.Services.AddStorage(builder.Configuration, builder.Environment);
builder.Services.AddValidation();
builder.Services.AddProblemResponses();
builder.Services.AddOpenApi();
builder.Services.AddScoped<LearningService>();
builder.Services.AddSingleton<PageTemplate>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHsts(o => o.MaxAge = TimeSpan.FromDays(365));
// Only the public page and its assets are compressed; answers of the API may hold secrets and stay as they are.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ["text/html", "text/css", "text/javascript", "image/svg+xml"];
});
builder.AddTrustedProxy();
builder.Services.AddAppRateLimits(builder.Configuration);

var app = builder.Build();
if (DatabaseSetup.IsRequested(args))
{
    await DatabaseSetup.Run(app.Services, app.Configuration, app.Environment, args);
    return 0;
}
// Does nothing unless a trusted proxy is configured.
app.UseForwardedHeaders();
if (!app.Environment.IsLocal())
{
    app.UseHsts();
    app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api/health"), branch => branch.UseHttpsRedirection());
}
app.UseSecurityHeaders();
app.UseExceptionHandler();
if (!app.Environment.IsLocal() && app.Configuration["AllowedHosts"] is null or "*")
    app.Logger.AnyHostAllowed();
app.UseResponseCompression();
// Built assets carry a content hash and never change.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl =
        ctx.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "public, max-age=3600"
});
// After the files, or the fallback for a missing file would answer for every file there is.
app.UseRouting();
// A client over its limit is refused before its session costs a query.
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseCsrfProtection();
app.MapApi();
app.MapPages();
// The description of the API is for its developers: /openapi/v1.json.
if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
await app.RunAsync();
return 0;
