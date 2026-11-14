using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<AppUser>(options)
{
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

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
        builder.Entity<Course>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Slug).HasMaxLength(100);
            e.Property(x => x.Title).HasMaxLength(160);
            e.Property(x => x.Description).HasMaxLength(2400);
            e.Property(x => x.Topic).HasMaxLength(30);
            e.Property(x => x.Level).HasMaxLength(30);
            e.Property(x => x.CurriculumJson).HasColumnType("jsonb");
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne(x => x.Mentor).WithMany().HasForeignKey(x => x.MentorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Enrollment>(e =>
        {
            e.HasIndex(x => new { x.CourseId, x.StudentId }).IsUnique();
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.DecisionReason).HasMaxLength(1000);
            e.ToTable(t => t.HasCheckConstraint("CK_Enrollment_Status", OneOf("Status", EnrollmentStatus.All)));
        });
    }

    private static string OneOf(string column, string[] values) => $"\"{column}\" IN ({string.Join(",", values.Select(v => $"'{v}'"))})";
}
