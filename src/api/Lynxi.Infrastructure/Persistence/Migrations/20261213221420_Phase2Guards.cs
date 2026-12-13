using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lynxi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2Guards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_sticker_awards_child_id_day_is_bonus",
                table: "sticker_awards",
                columns: new[] { "child_id", "day", "is_bonus" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prescriptions_course_id",
                table: "prescriptions",
                column: "course_id",
                unique: true,
                filter: "end_date IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sticker_awards_child_id_day_is_bonus",
                table: "sticker_awards");

            migrationBuilder.DropIndex(
                name: "ix_prescriptions_course_id",
                table: "prescriptions");
        }
    }
}
