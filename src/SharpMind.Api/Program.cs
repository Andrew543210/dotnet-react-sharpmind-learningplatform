using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Features;
using SharpMind.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1_048_576);
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Set ConnectionStrings__Database.")));
builder.Services.AddSessions(builder.Environment);
builder.Services.AddValidation();
builder.Services.AddProblemResponses();

var app = builder.Build();
if (DatabaseSetup.IsRequested(args))
{
    await DatabaseSetup.Run(app.Services, args);
    return 0;
}
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseCsrfProtection();
app.MapApi();
await app.RunAsync();
return 0;
