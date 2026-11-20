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
builder.Services.AddControllers(o =>
{
    o.ModelMetadataDetailsProviders.Add(new ValidationMessages());
    o.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(name => $"Заповніть поле «{name}».");
}).ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ValidationMessages.Problem);
builder.Services.AddScoped<LearningService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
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
app.UseProblemResponses();
// The page must be checked on every visit so a release reaches people at once; built assets carry a content hash and never change.
var pageFiles = new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = ctx.File.Name == "index.html" ? "no-cache"
        : ctx.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "public, max-age=3600"
};
if (!app.Environment.IsLocal() && app.Configuration["AllowedHosts"] is null or "*")
    app.Logger.AnyHostAllowed();
app.UseDefaultFiles();
app.UseStaticFiles(pageFiles);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseCsrfProtection();
app.MapControllers();
app.MapGet("/api/health/ready", Health.Ready).AllowAnonymous();
// Unknown API addresses answer as API errors; only page addresses fall back to the React app.
app.MapFallback("/api/{**path}", () => Results.Problem(statusCode: 404, title: "Адресу API не знайдено.")).AllowAnonymous();
app.MapFallbackToFile("index.html", pageFiles).AllowAnonymous();
await app.RunAsync();
return 0;

public partial class Program;
