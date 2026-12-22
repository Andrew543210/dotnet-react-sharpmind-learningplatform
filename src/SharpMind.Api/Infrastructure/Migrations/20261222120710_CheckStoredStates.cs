using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SharpMind.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CheckStoredStates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rows written before these rules existed are brought in line first, so no stored data blocks the update.
            migrationBuilder.Sql("""
                UPDATE "Courses" SET "IsPublished" = false WHERE "IsPublished" AND "IsArchived";
                UPDATE "Submissions" SET "GradedAt" = "SubmittedAt" WHERE "Grade" IS NOT NULL AND "GradedAt" IS NULL;
                UPDATE "Submissions" SET "GradedAt" = NULL WHERE "Grade" IS NULL AND "GradedAt" IS NOT NULL;
                UPDATE "SupportTickets" SET "ResolvedAt" = NULL WHERE "Reply" = '' AND "ResolvedAt" IS NOT NULL;
                UPDATE "SupportTickets" SET "ResolvedAt" = "CreatedAt" WHERE "Reply" <> '' AND "ResolvedAt" IS NULL;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ticket_ResolvedWithReply",
                table: "SupportTickets",
                sql: "(\"ResolvedAt\" IS NULL) = (\"Reply\" = '')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Submission_GradedTogether",
                table: "Submissions",
                sql: "(\"Grade\" IS NULL) = (\"GradedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Course_Level",
                table: "Courses",
                sql: "\"Level\" IN ('Beginner','Intermediate','Advanced')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Course_PublishedOrArchived",
                table: "Courses",
                sql: "NOT (\"IsPublished\" AND \"IsArchived\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Course_Summary",
                table: "Courses",
                sql: "\"ModuleCount\" >= 0 AND \"Minutes\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Course_Topic",
                table: "Courses",
                sql: "\"Topic\" IN ('Programming','WebDevelopment','DataScience','DevOps')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Media_ContentType",
                table: "CourseMedia",
                sql: "\"ContentType\" IN ('image/png','image/jpeg','image/webp','video/mp4','video/webm')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Certificate_Score",
                table: "Certificates",
                sql: "\"FinalScore\" BETWEEN 0 AND 100");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ticket_ResolvedWithReply",
                table: "SupportTickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Submission_GradedTogether",
                table: "Submissions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Course_Level",
                table: "Courses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Course_PublishedOrArchived",
                table: "Courses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Course_Summary",
                table: "Courses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Course_Topic",
                table: "Courses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Media_ContentType",
                table: "CourseMedia");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Certificate_Score",
                table: "Certificates");
        }
    }
}
