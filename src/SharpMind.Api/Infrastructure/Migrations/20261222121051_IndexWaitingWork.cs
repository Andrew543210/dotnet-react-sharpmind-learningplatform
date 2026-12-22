using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SharpMind.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IndexWaitingWork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Submissions_Queue",
                table: "Submissions",
                column: "SubmittedAt",
                filter: "\"Grade\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_Ungraded",
                table: "Submissions",
                columns: new[] { "EnrollmentId", "ModuleKey" },
                unique: true,
                filter: "\"Grade\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_Pending",
                table: "Enrollments",
                columns: new[] { "CourseId", "RequestedAt" },
                filter: "\"Status\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Submissions_Queue",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_Submissions_Ungraded",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_Pending",
                table: "Enrollments");
        }
    }
}
