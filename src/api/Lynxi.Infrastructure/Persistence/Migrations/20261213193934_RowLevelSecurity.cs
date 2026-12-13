// src/api/Lynxi.Infrastructure/Persistence/Migrations/20261213193934_RowLevelSecurity.cs
// Hand-written. Turns row-level security on for every table and states, table by table, what staff and parents may do (ADR 0006).
// The parent role gets no policy on acuity, binocular tests, clinical notes, alerts, invites or the audit table: it cannot read them at all.
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lynxi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RowLevelSecurity : Migration
    {
        private const string All = "SELECT, INSERT, UPDATE, DELETE";

        private static readonly string[] Tables =
        [
            "practices", "clinicians", "guardians", "care_links", "children", "treatment_courses", "prescriptions",
            "family_instructions", "consolidations", "visits", "acuity_measurements", "binocular_tests", "patch_sessions",
            "day_reports", "clinical_notes", "sticker_awards", "reward_settings", "clinician_alerts", "reminders",
            "consents", "invites", "audit_entries",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS vector;"); // used by the parent assistant in Phase 5
            migrationBuilder.Sql(Rls.Setup);
            migrationBuilder.Sql(Rls.SeesChildFunction);
            foreach (var table in Tables) migrationBuilder.Sql(Rls.Enable(table));

            // The practice itself and the people in it.
            Sql(migrationBuilder, Rls.Staff("practices", "SELECT", practiceColumn: "id"), Rls.Parent("practices", "SELECT", "true", practiceColumn: "id"));
            Sql(migrationBuilder, Rls.Staff("clinicians", All), Rls.Parent("clinicians", "SELECT", "true"));
            Sql(migrationBuilder, Rls.Staff("guardians", All), Rls.Parent("guardians", "SELECT", "id = app_guardian_id()"));
            Sql(migrationBuilder, Rls.Staff("care_links", All), Rls.Parent("care_links", "SELECT", "guardian_id = app_guardian_id()"));
            Sql(migrationBuilder, Rls.Staff("children", All), Rls.Parent("children", "SELECT", "app_sees_child(id)"));

            // The plan: only staff write it (rule 3). Parents read it, and confirm an instruction.
            Sql(migrationBuilder, Rls.Staff("treatment_courses", All), Rls.Parent("treatment_courses", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("prescriptions", All), Rls.Parent("prescriptions", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("consolidations", All), Rls.Parent("consolidations", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("visits", "SELECT, INSERT"), Rls.Parent("visits", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("family_instructions", "SELECT, INSERT"), Rls.Parent("family_instructions", "SELECT, UPDATE"));

            // Clinical results and notes: staff only, insert-only (rule 4).
            Sql(migrationBuilder, Rls.Staff("acuity_measurements", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("binocular_tests", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("clinical_notes", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("clinician_alerts", "SELECT, INSERT, UPDATE"));
            Sql(migrationBuilder, Rls.Staff("invites", "SELECT, INSERT, UPDATE"));
            Sql(migrationBuilder, Rls.Staff("audit_entries", "SELECT, INSERT"));

            // What the family records: staff read it and cannot add patching time (SME Q5: timer only).
            Sql(migrationBuilder, Rls.Staff("patch_sessions", "SELECT"), Rls.Parent("patch_sessions", "SELECT, INSERT, DELETE"));
            Sql(migrationBuilder, Rls.Staff("day_reports", "SELECT"), Rls.Parent("day_reports", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("sticker_awards", "SELECT"), Rls.Parent("sticker_awards", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("reward_settings", "SELECT, INSERT"), Rls.Parent("reward_settings", "SELECT, INSERT, UPDATE"));
            Sql(migrationBuilder, Rls.Staff("reminders", "SELECT"), Rls.Parent("reminders", "SELECT, INSERT, UPDATE"));
            Sql(migrationBuilder, Rls.Staff("consents", "SELECT"), Rls.Parent("consents", "SELECT, INSERT, UPDATE"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables)
            {
                migrationBuilder.Sql($"""
                    DO $$ DECLARE p record; BEGIN
                      FOR p IN SELECT policyname FROM pg_policies WHERE schemaname = 'public' AND tablename = '{table}' LOOP
                        EXECUTE format('DROP POLICY %I ON {table}', p.policyname);
                      END LOOP;
                    END $$;
                    ALTER TABLE {table} NO FORCE ROW LEVEL SECURITY; ALTER TABLE {table} DISABLE ROW LEVEL SECURITY;
                    REVOKE ALL ON {table} FROM {Rls.AppRole};
                    """);
            }
            migrationBuilder.Sql("DROP FUNCTION app_sees_child(uuid); DROP FUNCTION app_role(); DROP FUNCTION app_guardian_id(); DROP FUNCTION app_practice_id();");
        }

        private static void Sql(MigrationBuilder migrationBuilder, params string[] statements)
        {
            foreach (var statement in statements) migrationBuilder.Sql(statement);
        }
    }
}
