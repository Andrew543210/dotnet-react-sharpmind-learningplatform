using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<AppUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(120);
            e.Property(x => x.Role).HasMaxLength(20);
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_User_Role", OneOf("Role", AppRoles.All)));
        });
    }

    private static string OneOf(string column, string[] values) => $"\"{column}\" IN ({string.Join(",", values.Select(v => $"'{v}'"))})";
}
