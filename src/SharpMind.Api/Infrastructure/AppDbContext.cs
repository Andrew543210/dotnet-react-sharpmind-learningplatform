using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SharpMind.Api.Domain;

namespace SharpMind.Api.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<AppUser>(options)
{
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<LessonCompletion> LessonCompletions => Set<LessonCompletion>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<CourseMedia> CourseMedia => Set<CourseMedia>();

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
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Course_Topic", OneOf("Topic", CourseTopics.All));
                t.HasCheckConstraint("CK_Course_Level", OneOf("Level", CourseLevels.All));
                t.HasCheckConstraint("CK_Course_PublishedOrArchived", "NOT (\"IsPublished\" AND \"IsArchived\")");
                t.HasCheckConstraint("CK_Course_Summary", "\"ModuleCount\" >= 0 AND \"Minutes\" >= 0");
            });
        });
        builder.Entity<Enrollment>(e =>
        {
            e.HasIndex(x => new { x.CourseId, x.StudentId }).IsUnique();
            e.HasIndex(x => new { x.CourseId, x.RequestedAt }, "IX_Enrollments_Pending").HasFilter("\"Status\" = 'Pending'");
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.DecisionReason).HasMaxLength(1000);
            e.ToTable(t => t.HasCheckConstraint("CK_Enrollment_Status", OneOf("Status", EnrollmentStatus.All)));
        });
        builder.Entity<LessonCompletion>(e =>
        {
            e.HasIndex(x => new { x.EnrollmentId, x.ModuleKey }).IsUnique();
            e.Property(x => x.ModuleKey).HasMaxLength(60);
        });
        builder.Entity<QuizAttempt>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.EnrollmentId, x.AssessmentKey, x.SubmittedAt });
            e.Property(x => x.AssessmentKey).HasMaxLength(60);
            e.Property(x => x.AnswersJson).HasColumnType("jsonb");
            e.ToTable(t => t.HasCheckConstraint("CK_Quiz_Score", "\"Score\" BETWEEN 0 AND 100"));
        });
        builder.Entity<Submission>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.EnrollmentId, x.ModuleKey, x.SubmittedAt });
            // A module waits for at most one check, even if a request slips past the enrollment lock.
            e.HasIndex(x => new { x.EnrollmentId, x.ModuleKey }, "IX_Submissions_Ungraded").IsUnique().HasFilter("\"Grade\" IS NULL");
            e.HasIndex(x => x.SubmittedAt, "IX_Submissions_Queue").HasFilter("\"Grade\" IS NULL");
            e.Property(x => x.ModuleKey).HasMaxLength(60);
            e.Property(x => x.Answer).HasMaxLength(20000);
            e.Property(x => x.Feedback).HasMaxLength(3000);
            e.Property(x => x.RubricJson).HasColumnType("jsonb");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Submission_Grade", "\"Grade\" IS NULL OR \"Grade\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_Submission_GradedTogether", "(\"Grade\" IS NULL) = (\"GradedAt\" IS NULL)");
            });
        });
        builder.Entity<Certificate>(e =>
        {
            e.HasIndex(x => x.EnrollmentId).IsUnique();
            // A public certificate outlives any later cleanup of the enrollment it was issued for.
            e.HasOne(x => x.Enrollment).WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.FullName).HasMaxLength(120);
            e.Property(x => x.CourseTitle).HasMaxLength(160);
            e.Property(x => x.MentorName).HasMaxLength(120);
            e.ToTable(t => t.HasCheckConstraint("CK_Certificate_Score", "\"FinalScore\" BETWEEN 0 AND 100"));
        });
        builder.Entity<SupportTicket>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Subject).HasMaxLength(120);
            e.Property(x => x.Message).HasMaxLength(4000);
            e.Property(x => x.Reply).HasMaxLength(4000);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Ticket_ResolvedWithReply", "(\"ResolvedAt\" IS NULL) = (\"Reply\" = '')"));
        });
        builder.Entity<CourseMedia>(e =>
        {
            e.HasIndex(x => new { x.CourseId, x.ModuleKey });
            e.Property(x => x.ModuleKey).HasMaxLength(60);
            e.Property(x => x.Title).HasMaxLength(160);
            e.Property(x => x.ContentType).HasMaxLength(40);
            e.Property(x => x.Transcript).HasMaxLength(MediaRules.MaxTranscriptLength);
            e.Property(x => x.Captions).HasMaxLength(MediaRules.MaxCaptionsLength);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Media_Length", $"\"Length\" > 0 AND \"Length\" <= {MediaRules.MaxVideoBytes}");
                t.HasCheckConstraint("CK_Media_ContentType", OneOf("ContentType", MediaRules.ContentTypes));
            });
        });
    }

    private static string OneOf(string column, string[] values) => $"\"{column}\" IN ({string.Join(",", values.Select(v => $"'{v}'"))})";

    // Approved students depend on the programme and media of a course, so both stay as they are from then on.
    public Task<bool> HasStudents(int courseId, CancellationToken cancellationToken) =>
        Enrollments.AnyAsync(e => e.CourseId == courseId && e.Status == EnrollmentStatus.Approved, cancellationToken);

    // Every mutation for a learner takes the same row lock. This serializes retries,
    // grading and certificate issuance without a distributed lock or lost updates.
    public Task<Enrollment?> LockEnrollment(int courseId, string userId) => InTransaction(Enrollments
        .FromSqlInterpolated($"SELECT * FROM \"Enrollments\" WHERE \"CourseId\" = {courseId} AND \"StudentId\" = {userId} FOR UPDATE"))
        .SingleOrDefaultAsync();
    public Task<Course?> LockCourse(int id) => InTransaction(Courses
        .FromSqlInterpolated($"SELECT * FROM \"Courses\" WHERE \"Id\" = {id} FOR UPDATE")).SingleOrDefaultAsync();
    // Serializes the requests of one person, such as their support tickets, so a per-person limit is counted once.
    public Task LockUser(string id) => InTransaction(Database)
        .ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {id} FOR UPDATE");

    // Without a transaction the row lock ends with the statement itself, so the caller would believe it holds a lock it does not.
    private T InTransaction<T>(T query) => Database.CurrentTransaction is not null ? query
        : throw new InvalidOperationException("Row locks need an open transaction.");
}
