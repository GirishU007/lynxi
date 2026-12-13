using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lynxi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2Api : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "devices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    platform = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    language = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    registered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_devices", x => x.id);
                    table.ForeignKey(
                        name: "fk_devices_guardians_practice_id_guardian_id",
                        columns: x => new { x.practice_id, x.guardian_id },
                        principalTable: "guardians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_devices_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_family_instructions_child_id_sent_at",
                table: "family_instructions",
                columns: new[] { "child_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "ix_clinician_alerts_clinician_id_raised_at",
                table: "clinician_alerts",
                columns: new[] { "clinician_id", "raised_at" });

            migrationBuilder.CreateIndex(
                name: "ix_devices_practice_id_guardian_id",
                table: "devices",
                columns: new[] { "practice_id", "guardian_id" });

            migrationBuilder.CreateIndex(
                name: "ix_devices_token",
                table: "devices",
                column: "token",
                unique: true);

            // Hand-written from here: who may touch a device token, and the three look-ups the API makes before it knows its practice.
            migrationBuilder.Sql(Rls.Enable("devices"));
            migrationBuilder.Sql(Rls.Staff("devices", "SELECT")); // a clinician's change sends the family a notification
            migrationBuilder.Sql(Rls.Parent("devices", "SELECT, INSERT, DELETE", "guardian_id = app_guardian_id()"));
            migrationBuilder.Sql(DirectoryFunctions.Create);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(DirectoryFunctions.Drop);
            migrationBuilder.Sql($"REVOKE ALL ON devices FROM {Rls.AppRole};");

            migrationBuilder.DropTable(
                name: "devices");

            migrationBuilder.DropIndex(
                name: "ix_family_instructions_child_id_sent_at",
                table: "family_instructions");

            migrationBuilder.DropIndex(
                name: "ix_clinician_alerts_clinician_id_raised_at",
                table: "clinician_alerts");
        }
    }
}
