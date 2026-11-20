using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Set ConnectionStrings__Database.")));

var app = builder.Build();
if (DatabaseSetup.IsRequested(args))
{
    await DatabaseSetup.Run(app.Services, args);
    return 0;
}
await app.RunAsync();
return 0;
