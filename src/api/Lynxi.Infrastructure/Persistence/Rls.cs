// src/api/Lynxi.Infrastructure/Persistence/Rls.cs
// SQL for row-level security, called from migrations (ADR 0006). Every new table needs one of these calls
// or an entry in Unprotected; a test fails otherwise.
namespace Lynxi.Infrastructure.Persistence;

public static class Rls
{
    /// <summary>The role the API connects as. It cannot bypass policies and owns nothing.</summary>
    public const string AppRole = "lynxi_app";

    /// <summary>Tables that hold no practice data and so carry no policy. The application role has no rights on them.</summary>
    public static readonly IReadOnlySet<string> Unprotected = new HashSet<string> { "__EFMigrationsHistory" };

    /// <summary>Creates the application role if the database does not have it yet, and the functions policies read the session through.</summary>
    public const string Setup = """
        DO $$ BEGIN
          IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'lynxi_app') THEN CREATE ROLE lynxi_app NOLOGIN NOBYPASSRLS; END IF;
        END $$;
        GRANT USAGE ON SCHEMA public TO lynxi_app;
        CREATE FUNCTION app_practice_id() RETURNS uuid LANGUAGE sql STABLE AS $$ SELECT nullif(current_setting('app.practice_id', true), '')::uuid $$;
        CREATE FUNCTION app_guardian_id() RETURNS uuid LANGUAGE sql STABLE AS $$ SELECT nullif(current_setting('app.guardian_id', true), '')::uuid $$;
        CREATE FUNCTION app_role() RETURNS text LANGUAGE sql STABLE AS $$ SELECT coalesce(nullif(current_setting('app.role', true), ''), 'none') $$;
        """;

    /// <summary>Must run after care_links exists. True when the current guardian holds a care link for the child.</summary>
    public const string SeesChildFunction = """
        CREATE FUNCTION app_sees_child(child uuid) RETURNS boolean LANGUAGE sql STABLE AS
        $$ SELECT EXISTS (SELECT 1 FROM care_links c WHERE c.child_id = child AND c.guardian_id = app_guardian_id()) $$;
        """;

    /// <summary>Turns row-level security on, forced, with no policy yet: nobody but a superuser sees a row until a policy is added.</summary>
    public static string Enable(string table) =>
        $"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY; ALTER TABLE {table} FORCE ROW LEVEL SECURITY;";

    /// <summary>Any member of staff of the row's practice (prescriber or practice admin) may run the given commands, for example "SELECT, INSERT".</summary>
    public static string Staff(string table, string commands, string practiceColumn = "practice_id") =>
        $"GRANT {commands} ON {table} TO {AppRole}; " + Policies(table, "staff", commands, $"app_role() IN ('staff', 'prescriber') AND {practiceColumn} = app_practice_id()");

    /// <summary>Only an orthoptist or ophthalmologist of the row's practice may run the given commands (rule 3, SME Q17). A practice admin cannot.</summary>
    public static string Prescriber(string table, string commands, string practiceColumn = "practice_id") =>
        $"GRANT {commands} ON {table} TO {AppRole}; " + Policies(table, "prescriber", commands, $"app_role() = 'prescriber' AND {practiceColumn} = app_practice_id()");

    /// <summary>Narrows UPDATE on a table to the named columns; every other column becomes read-only for the application role.</summary>
    public static string UpdateOnly(string table, string columns) =>
        $"REVOKE UPDATE ON {table} FROM {AppRole}; GRANT UPDATE ({columns}) ON {table} TO {AppRole};";

    /// <summary>A parent may run the given commands on rows of their practice that satisfy the condition (by default: about a child they care for).</summary>
    public static string Parent(string table, string commands, string condition = "app_sees_child(child_id)", string practiceColumn = "practice_id") =>
        $"GRANT {commands} ON {table} TO {AppRole}; " + Policies(table, "parent", commands, $"app_role() = 'parent' AND {practiceColumn} = app_practice_id() AND {condition}");

    private static string Policies(string table, string who, string commands, string condition) =>
        string.Concat(commands.Split(',', StringSplitOptions.TrimEntries).Select(command =>
        {
            var name = $"{who}_{command.ToLowerInvariant()}";
            var clause = command switch
            {
                "INSERT" => $"WITH CHECK ({condition})",
                "UPDATE" => $"USING ({condition}) WITH CHECK ({condition})",
                _ => $"USING ({condition})",
            };
            return $"CREATE POLICY {name} ON {table} FOR {command} TO {AppRole} {clause}; ";
        }));
}
