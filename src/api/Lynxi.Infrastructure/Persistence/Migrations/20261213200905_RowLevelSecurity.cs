// src/api/Lynxi.Infrastructure/Persistence/Migrations/20261213200905_RowLevelSecurity.cs
// Hand-written. Turns row-level security on for every table and states, table by table, who may do what (ADR 0006).
// Three kinds of caller: "prescriber" (orthoptist, ophthalmologist), "staff" (any member of the practice, including the admin) and "parent".
// - Only a prescriber writes the plan and the clinical record (rule 3, SME Q17).
// - A parent has no policy on acuity, binocular tests, clinical notes, alerts, invites or the audit table: it cannot read them at all (rule 4).
// - Nothing is deleted by the application except a parent's own timer session. Updates are limited to named columns.
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lynxi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RowLevelSecurity : Migration
    {
        private const string OwnChildAndSelf = "app_sees_child(child_id) AND guardian_id = app_guardian_id()";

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
            Sql(migrationBuilder, Rls.Staff("clinicians", "SELECT, INSERT, UPDATE"), Rls.Parent("clinicians", "SELECT", "true"));
            Sql(migrationBuilder, Rls.Staff("guardians", "SELECT, INSERT, UPDATE"), Rls.Parent("guardians", "SELECT", "id = app_guardian_id()"));
            Sql(migrationBuilder, Rls.Staff("care_links", "SELECT, INSERT"), Rls.Parent("care_links", "SELECT", "guardian_id = app_guardian_id()"));
            Sql(migrationBuilder, Rls.Staff("children", "SELECT, INSERT, UPDATE"), Rls.Parent("children", "SELECT", "app_sees_child(id)"));

            // The plan: written by prescribers only, read by all staff and by the family.
            Sql(migrationBuilder, Rls.Staff("treatment_courses", "SELECT"), Rls.Prescriber("treatment_courses", "INSERT, UPDATE"), Rls.UpdateOnly("treatment_courses", "phase, completed_date"), Rls.Parent("treatment_courses", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("prescriptions", "SELECT"), Rls.Prescriber("prescriptions", "INSERT, UPDATE"), Rls.UpdateOnly("prescriptions", "end_date"), Rls.Parent("prescriptions", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("consolidations", "SELECT"), Rls.Prescriber("consolidations", "INSERT"), Rls.Parent("consolidations", "SELECT"));
            Sql(migrationBuilder, Rls.Staff("visits", "SELECT"), Rls.Prescriber("visits", "INSERT"), Rls.Parent("visits", "SELECT"));

            // An instruction is written once by a prescriber; the family can only mark it as read.
            Sql(migrationBuilder, Rls.Staff("family_instructions", "SELECT"), Rls.Prescriber("family_instructions", "INSERT"), Rls.Parent("family_instructions", "SELECT, UPDATE"), Rls.UpdateOnly("family_instructions", "read_at, read_by_guardian_id"));

            // Clinical results and notes: insert-only, never visible to a parent.
            Sql(migrationBuilder, Rls.Staff("acuity_measurements", "SELECT"), Rls.Prescriber("acuity_measurements", "INSERT"));
            Sql(migrationBuilder, Rls.Staff("binocular_tests", "SELECT"), Rls.Prescriber("binocular_tests", "INSERT"));
            Sql(migrationBuilder, Rls.Staff("clinical_notes", "SELECT"), Rls.Prescriber("clinical_notes", "INSERT"));
            Sql(migrationBuilder, Rls.Staff("clinician_alerts", "SELECT, INSERT, UPDATE"), Rls.UpdateOnly("clinician_alerts", "read_at"));
            Sql(migrationBuilder, Rls.Staff("invites", "SELECT, INSERT, UPDATE"), Rls.UpdateOnly("invites", "used_at"));
            Sql(migrationBuilder, Rls.Staff("audit_entries", "SELECT, INSERT"));

            // What the family records: staff read it and cannot add patching time (SME Q5: timer only).
            Sql(migrationBuilder, Rls.Staff("patch_sessions", "SELECT"), Rls.Parent("patch_sessions", "SELECT, INSERT, DELETE"));
            Sql(migrationBuilder, Rls.Staff("day_reports", "SELECT"), Rls.Parent("day_reports", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("sticker_awards", "SELECT"), Rls.Parent("sticker_awards", "SELECT, INSERT"));
            Sql(migrationBuilder, Rls.Staff("reward_settings", "SELECT, INSERT"), Rls.Parent("reward_settings", "SELECT, INSERT, UPDATE"), Rls.UpdateOnly("reward_settings", "treat"));
            Sql(migrationBuilder, Rls.Staff("reminders", "SELECT"), Rls.Parent("reminders", "SELECT, INSERT, UPDATE", OwnChildAndSelf), Rls.UpdateOnly("reminders", "enabled, at_time"));
            Sql(migrationBuilder, Rls.Staff("consents", "SELECT"), Rls.Parent("consents", "SELECT, INSERT, UPDATE", OwnChildAndSelf), Rls.UpdateOnly("consents", "withdrawn_at"));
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
