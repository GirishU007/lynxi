using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lynxi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "practices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    city = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    time_zone = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_practices", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "clinicians",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    login = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clinicians", x => x.id);
                    table.UniqueConstraint("ak_clinicians_practice_id_id", x => new { x.practice_id, x.id });
                    table.ForeignKey(
                        name: "fk_clinicians_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "guardians",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    login = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_guardians", x => x.id);
                    table.UniqueConstraint("ak_guardians_practice_id_id", x => new { x.practice_id, x.id });
                    table.ForeignKey(
                        name: "fk_guardians_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "children",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_name = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    last_name = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    amblyopic_eye = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    cause = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    wears_glasses = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_children", x => x.id);
                    table.UniqueConstraint("ak_children_practice_id_id", x => new { x.practice_id, x.id });
                    table.ForeignKey(
                        name: "fk_children_clinicians_practice_id_lead_clinician_id",
                        columns: x => new { x.practice_id, x.lead_clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_children_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    action = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    data = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_entries_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_audit_entries_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "care_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relation = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_care_links", x => x.id);
                    table.ForeignKey(
                        name: "fk_care_links_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_care_links_guardians_practice_id_guardian_id",
                        columns: x => new { x.practice_id, x.guardian_id },
                        principalTable: "guardians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_care_links_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "clinical_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clinical_notes", x => x.id);
                    table.ForeignKey(
                        name: "fk_clinical_notes_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_clinical_notes_clinicians_practice_id_clinician_id",
                        columns: x => new { x.practice_id, x.clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_clinical_notes_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "clinician_alerts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    flag = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    raised_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clinician_alerts", x => x.id);
                    table.ForeignKey(
                        name: "fk_clinician_alerts_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_clinician_alerts_clinicians_practice_id_clinician_id",
                        columns: x => new { x.practice_id, x.clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_clinician_alerts_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "consents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    given_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    withdrawn_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consents", x => x.id);
                    table.ForeignKey(
                        name: "fk_consents_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_consents_guardians_practice_id_guardian_id",
                        columns: x => new { x.practice_id, x.guardian_id },
                        principalTable: "guardians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_consents_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "day_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    bonus_armed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_day_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_day_reports_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_day_reports_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "family_instructions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    regime = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    filter = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    sent_day = table.Column<DateOnly>(type: "date", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    read_by_guardian_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_family_instructions", x => x.id);
                    table.ForeignKey(
                        name: "fk_family_instructions_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_family_instructions_clinicians_practice_id_clinician_id",
                        columns: x => new { x.practice_id, x.clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_family_instructions_guardians_practice_id_read_by_guardian_",
                        columns: x => new { x.practice_id, x.read_by_guardian_id },
                        principalTable: "guardians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_family_instructions_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invites",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_hash = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invites", x => x.id);
                    table.ForeignKey(
                        name: "fk_invites_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invites_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "patch_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    minutes = table.Column<int>(type: "integer", nullable: false),
                    activity = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    synced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_patch_sessions", x => x.id);
                    table.CheckConstraint("ck_patch_sessions_minutes", "minutes BETWEEN 1 AND 1440");
                    table.ForeignKey(
                        name: "fk_patch_sessions_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_patch_sessions_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reminders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    at_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reminders", x => x.id);
                    table.ForeignKey(
                        name: "fk_reminders_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reminders_guardians_practice_id_guardian_id",
                        columns: x => new { x.practice_id, x.guardian_id },
                        principalTable: "guardians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reminders_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reward_settings",
                columns: table => new
                {
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    treat = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reward_settings", x => x.child_id);
                    table.ForeignKey(
                        name: "fk_reward_settings_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reward_settings_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sticker_awards",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    sticker = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    is_bonus = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sticker_awards", x => x.id);
                    table.ForeignKey(
                        name: "fk_sticker_awards_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sticker_awards_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "treatment_courses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    phase = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    first_visit_date = table.Column<DateOnly>(type: "date", nullable: false),
                    completed_date = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_treatment_courses", x => x.id);
                    table.UniqueConstraint("ak_treatment_courses_practice_id_id", x => new { x.practice_id, x.id });
                    table.ForeignKey(
                        name: "fk_treatment_courses_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_treatment_courses_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "consolidations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    filter = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consolidations", x => x.id);
                    table.ForeignKey(
                        name: "fk_consolidations_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_consolidations_clinicians_practice_id_clinician_id",
                        columns: x => new { x.practice_id, x.clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_consolidations_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_consolidations_treatment_courses_practice_id_course_id",
                        columns: x => new { x.practice_id, x.course_id },
                        principalTable: "treatment_courses",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prescriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    regime = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    patch_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prescriptions", x => x.id);
                    table.ForeignKey(
                        name: "fk_prescriptions_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prescriptions_clinicians_practice_id_clinician_id",
                        columns: x => new { x.practice_id, x.clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prescriptions_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prescriptions_treatment_courses_practice_id_course_id",
                        columns: x => new { x.practice_id, x.course_id },
                        principalTable: "treatment_courses",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    visit_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_visits", x => x.id);
                    table.UniqueConstraint("ak_visits_practice_id_id", x => new { x.practice_id, x.id });
                    table.ForeignKey(
                        name: "fk_visits_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_visits_clinicians_practice_id_clinician_id",
                        columns: x => new { x.practice_id, x.clinician_id },
                        principalTable: "clinicians",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_visits_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_visits_treatment_courses_practice_id_course_id",
                        columns: x => new { x.practice_id, x.course_id },
                        principalTable: "treatment_courses",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "acuity_measurements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    eye = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    tenths = table.Column<int>(type: "integer", nullable: true),
                    test = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acuity_measurements", x => x.id);
                    table.CheckConstraint("ck_acuity_measurements_tenths", "tenths BETWEEN 1 AND 10");
                    table.ForeignKey(
                        name: "fk_acuity_measurements_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_acuity_measurements_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_acuity_measurements_visits_practice_id_visit_id",
                        columns: x => new { x.practice_id, x.visit_id },
                        principalTable: "visits",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "binocular_tests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    practice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lang_score = table.Column<int>(type: "integer", nullable: true),
                    tno_result = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_binocular_tests", x => x.id);
                    table.CheckConstraint("ck_binocular_tests_lang_score", "lang_score BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "fk_binocular_tests_children_practice_id_child_id",
                        columns: x => new { x.practice_id, x.child_id },
                        principalTable: "children",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_binocular_tests_practices_practice_id",
                        column: x => x.practice_id,
                        principalTable: "practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_binocular_tests_visits_practice_id_visit_id",
                        columns: x => new { x.practice_id, x.visit_id },
                        principalTable: "visits",
                        principalColumns: new[] { "practice_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_acuity_measurements_practice_id_child_id",
                table: "acuity_measurements",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_acuity_measurements_practice_id_visit_id",
                table: "acuity_measurements",
                columns: new[] { "practice_id", "visit_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_practice_id_child_id",
                table: "audit_entries",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_practice_id_occurred_at",
                table: "audit_entries",
                columns: new[] { "practice_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_binocular_tests_practice_id_child_id",
                table: "binocular_tests",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_binocular_tests_practice_id_visit_id",
                table: "binocular_tests",
                columns: new[] { "practice_id", "visit_id" });

            migrationBuilder.CreateIndex(
                name: "ix_care_links_guardian_id_child_id",
                table: "care_links",
                columns: new[] { "guardian_id", "child_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_care_links_practice_id_child_id",
                table: "care_links",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_care_links_practice_id_guardian_id",
                table: "care_links",
                columns: new[] { "practice_id", "guardian_id" });

            migrationBuilder.CreateIndex(
                name: "ix_children_practice_id_lead_clinician_id",
                table: "children",
                columns: new[] { "practice_id", "lead_clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_clinical_notes_practice_id_child_id",
                table: "clinical_notes",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_clinical_notes_practice_id_clinician_id",
                table: "clinical_notes",
                columns: new[] { "practice_id", "clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_clinician_alerts_practice_id_child_id",
                table: "clinician_alerts",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_clinician_alerts_practice_id_clinician_id",
                table: "clinician_alerts",
                columns: new[] { "practice_id", "clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_clinicians_login",
                table: "clinicians",
                column: "login",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_consents_practice_id_child_id",
                table: "consents",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_consents_practice_id_guardian_id",
                table: "consents",
                columns: new[] { "practice_id", "guardian_id" });

            migrationBuilder.CreateIndex(
                name: "ix_consolidations_course_id",
                table: "consolidations",
                column: "course_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_consolidations_practice_id_child_id",
                table: "consolidations",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_consolidations_practice_id_clinician_id",
                table: "consolidations",
                columns: new[] { "practice_id", "clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_consolidations_practice_id_course_id",
                table: "consolidations",
                columns: new[] { "practice_id", "course_id" });

            migrationBuilder.CreateIndex(
                name: "ix_day_reports_child_id_day",
                table: "day_reports",
                columns: new[] { "child_id", "day" });

            migrationBuilder.CreateIndex(
                name: "ix_day_reports_practice_id_child_id",
                table: "day_reports",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_family_instructions_practice_id_child_id",
                table: "family_instructions",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_family_instructions_practice_id_clinician_id",
                table: "family_instructions",
                columns: new[] { "practice_id", "clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_family_instructions_practice_id_read_by_guardian_id",
                table: "family_instructions",
                columns: new[] { "practice_id", "read_by_guardian_id" });

            migrationBuilder.CreateIndex(
                name: "ix_guardians_login",
                table: "guardians",
                column: "login",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invites_code_hash",
                table: "invites",
                column: "code_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invites_practice_id_child_id",
                table: "invites",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_patch_sessions_child_id_day",
                table: "patch_sessions",
                columns: new[] { "child_id", "day" });

            migrationBuilder.CreateIndex(
                name: "ix_patch_sessions_practice_id_child_id",
                table: "patch_sessions",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prescriptions_practice_id_child_id",
                table: "prescriptions",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prescriptions_practice_id_clinician_id",
                table: "prescriptions",
                columns: new[] { "practice_id", "clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prescriptions_practice_id_course_id",
                table: "prescriptions",
                columns: new[] { "practice_id", "course_id" });

            migrationBuilder.CreateIndex(
                name: "ix_reminders_practice_id_child_id",
                table: "reminders",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_reminders_practice_id_guardian_id",
                table: "reminders",
                columns: new[] { "practice_id", "guardian_id" });

            migrationBuilder.CreateIndex(
                name: "ix_reward_settings_practice_id_child_id",
                table: "reward_settings",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sticker_awards_child_id_day",
                table: "sticker_awards",
                columns: new[] { "child_id", "day" });

            migrationBuilder.CreateIndex(
                name: "ix_sticker_awards_practice_id_child_id",
                table: "sticker_awards",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_treatment_courses_child_id",
                table: "treatment_courses",
                column: "child_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_treatment_courses_practice_id_child_id",
                table: "treatment_courses",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_visits_course_id_kind",
                table: "visits",
                columns: new[] { "course_id", "kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_visits_practice_id_child_id",
                table: "visits",
                columns: new[] { "practice_id", "child_id" });

            migrationBuilder.CreateIndex(
                name: "ix_visits_practice_id_clinician_id",
                table: "visits",
                columns: new[] { "practice_id", "clinician_id" });

            migrationBuilder.CreateIndex(
                name: "ix_visits_practice_id_course_id",
                table: "visits",
                columns: new[] { "practice_id", "course_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acuity_measurements");

            migrationBuilder.DropTable(
                name: "audit_entries");

            migrationBuilder.DropTable(
                name: "binocular_tests");

            migrationBuilder.DropTable(
                name: "care_links");

            migrationBuilder.DropTable(
                name: "clinical_notes");

            migrationBuilder.DropTable(
                name: "clinician_alerts");

            migrationBuilder.DropTable(
                name: "consents");

            migrationBuilder.DropTable(
                name: "consolidations");

            migrationBuilder.DropTable(
                name: "day_reports");

            migrationBuilder.DropTable(
                name: "family_instructions");

            migrationBuilder.DropTable(
                name: "invites");

            migrationBuilder.DropTable(
                name: "patch_sessions");

            migrationBuilder.DropTable(
                name: "prescriptions");

            migrationBuilder.DropTable(
                name: "reminders");

            migrationBuilder.DropTable(
                name: "reward_settings");

            migrationBuilder.DropTable(
                name: "sticker_awards");

            migrationBuilder.DropTable(
                name: "visits");

            migrationBuilder.DropTable(
                name: "guardians");

            migrationBuilder.DropTable(
                name: "treatment_courses");

            migrationBuilder.DropTable(
                name: "children");

            migrationBuilder.DropTable(
                name: "clinicians");

            migrationBuilder.DropTable(
                name: "practices");
        }
    }
}
