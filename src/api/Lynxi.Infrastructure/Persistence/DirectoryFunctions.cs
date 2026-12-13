// src/api/Lynxi.Infrastructure/Persistence/DirectoryFunctions.cs
// The three questions the API must ask before it knows which practice it acts for, when row-level security shows it nothing:
// "who is this sign-in name?", "is this invitation code good?" and "which practices exist?" (for the background job).
// Each is a SECURITY DEFINER function: it runs with its owner's rights and returns only what is named here.
// The owner must be able to bypass row-level security (a superuser in Docker Compose and in tests); see ADR 0006.
using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Lynxi.Infrastructure.Persistence;

/// <summary>A sign-in name matched to a clinician or guardian row. Role is the clinician's role, or "Parent".</summary>
public sealed record ResolvedLogin(bool IsClinician, Guid Id, Guid PracticeId, string Role, string Name, string PracticeName, string TimeZone);

public sealed record PracticeRef(Guid Id, string TimeZone);

public static class DirectoryFunctions
{
    public const string Create = $$"""
        CREATE FUNCTION app_resolve_login(p_login text)
        RETURNS TABLE (is_clinician boolean, id uuid, practice_id uuid, role text, name text, practice_name text, time_zone text)
        LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
          SELECT true, c.id, c.practice_id, c.role::text, c.name::text, p.name::text, p.time_zone::text FROM clinicians c JOIN practices p ON p.id = c.practice_id WHERE c.login = p_login
          UNION ALL
          SELECT false, g.id, g.practice_id, 'Parent', g.name::text, p.name::text, p.time_zone::text FROM guardians g JOIN practices p ON p.id = g.practice_id WHERE g.login = p_login
        $$;

        CREATE FUNCTION app_practices() RETURNS TABLE (id uuid, time_zone text)
        LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$ SELECT p.id, p.time_zone::text FROM practices p $$;

        -- A phone that changes hands: forgets whoever registered this push token before, so the next sign-in can register it.
        CREATE FUNCTION app_release_device(p_token text) RETURNS void
        LANGUAGE sql SECURITY DEFINER SET search_path = public, pg_temp AS $$ DELETE FROM devices WHERE token = p_token $$;

        -- Links a signed-in person to a child with a one-time code. Returns the child's id, or null when the code is unknown, used or expired,
        -- or when the sign-in name already belongs to a clinician or to a guardian of another practice.
        CREATE FUNCTION app_redeem_invite(p_code_hash text, p_login text, p_name text, p_relation text, p_now timestamptz) RETURNS uuid
        LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
        DECLARE inv invites%ROWTYPE; g_id uuid; g_practice uuid;
        BEGIN
          SELECT * INTO inv FROM invites WHERE code_hash = p_code_hash AND used_at IS NULL AND expires_at > p_now FOR UPDATE;
          IF NOT FOUND THEN RETURN NULL; END IF;
          IF EXISTS (SELECT 1 FROM clinicians WHERE login = p_login) THEN RETURN NULL; END IF;
          IF EXISTS (SELECT 1 FROM care_links WHERE child_id = inv.child_id) THEN RETURN NULL; END IF; -- one guardian account per child in this version
          SELECT id, practice_id INTO g_id, g_practice FROM guardians WHERE login = p_login;
          IF g_id IS NULL THEN
            g_id := gen_random_uuid();
            INSERT INTO guardians (id, practice_id, name, login) VALUES (g_id, inv.practice_id, p_name, p_login);
          ELSIF g_practice <> inv.practice_id THEN
            RETURN NULL;
          END IF;
          INSERT INTO care_links (id, practice_id, child_id, guardian_id, relation) VALUES (gen_random_uuid(), inv.practice_id, inv.child_id, g_id, p_relation);
          UPDATE invites SET used_at = p_now WHERE id = inv.id;
          INSERT INTO audit_entries (id, practice_id, child_id, actor, action, occurred_at, data)
            VALUES (gen_random_uuid(), inv.practice_id, inv.child_id, p_login, 'InviteRedeemed', p_now, '{}');
          RETURN inv.child_id;
        END $$;

        REVOKE ALL ON FUNCTION app_resolve_login(text), app_practices(), app_release_device(text), app_redeem_invite(text, text, text, text, timestamptz) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app_resolve_login(text), app_practices(), app_release_device(text), app_redeem_invite(text, text, text, text, timestamptz) TO {{Rls.AppRole}};
        """;

    public const string Drop = "DROP FUNCTION app_release_device(text); DROP FUNCTION app_redeem_invite(text, text, text, text, timestamptz); DROP FUNCTION app_practices(); DROP FUNCTION app_resolve_login(text);";

    /// <summary>Finds the clinician or guardian with this sign-in name, in any practice. Null when nobody has it.</summary>
    public static async Task<ResolvedLogin?> ResolveLoginAsync(this LynxiDbContext db, string login, CancellationToken ct)
    {
        await using var command = await CommandAsync(db, "SELECT * FROM app_resolve_login(@login)", ct, ("login", login));
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new ResolvedLogin(reader.GetBoolean(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6))
            : null;
    }

    public static async Task<IReadOnlyList<PracticeRef>> PracticesAsync(this LynxiDbContext db, CancellationToken ct)
    {
        await using var command = await CommandAsync(db, "SELECT * FROM app_practices()", ct);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var list = new List<PracticeRef>();
        while (await reader.ReadAsync(ct)) list.Add(new PracticeRef(reader.GetGuid(0), reader.GetString(1)));
        return list;
    }

    /// <summary>Redeems a one-time invitation. Returns the child's id, or null when the code or the sign-in name is refused.</summary>
    public static async Task<Guid?> RedeemInviteAsync(this LynxiDbContext db, string codeHash, string login, string name, string relation, DateTimeOffset now, CancellationToken ct)
    {
        await using var command = await CommandAsync(db, "SELECT app_redeem_invite(@hash, @login, @name, @relation, @now)", ct,
            ("hash", codeHash), ("login", login), ("name", name), ("relation", relation), ("now", now.ToUniversalTime()));
        return await command.ExecuteScalarAsync(ct) as Guid?;
    }

    /// <summary>Removes a push token whoever registered it, so a shared or handed-on phone follows the person now signed in.</summary>
    public static async Task ReleaseDeviceAsync(this LynxiDbContext db, string token, CancellationToken ct)
    {
        await using var command = await CommandAsync(db, "SELECT app_release_device(@token)", ct, ("token", token));
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<NpgsqlCommand> CommandAsync(LynxiDbContext db, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);
        var command = new NpgsqlCommand(sql, connection, (NpgsqlTransaction?)db.Database.CurrentTransaction?.GetDbTransaction());
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return command;
    }
}
