// src/api/Lynxi.Infrastructure/Persistence/TenantContext.cs
// Who the current request acts for, and how that reaches PostgreSQL (ADR 0006).
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Lynxi.Infrastructure.Persistence;

/// <summary>Who the current unit of work acts for. One per request; empty until the API fills it from a validated token.</summary>
public sealed class TenantContext
{
    public const string StaffRole = "staff";
    public const string PrescriberRole = "prescriber";
    public const string ParentRole = "parent";
    public const string NoRole = "none";

    public Guid? PracticeId { get; private set; }
    public Guid? GuardianId { get; private set; }
    public string Role { get; private set; } = NoRole;
    public string? UserId { get; private set; }

    /// <summary>Acts as a member of staff of one practice. Only an orthoptist or ophthalmologist is a prescriber; the database refuses plan changes from anyone else.</summary>
    public void ActAsStaff(Guid practiceId, string userId, bool prescriber) => (PracticeId, GuardianId, Role, UserId) = (practiceId, null, prescriber ? PrescriberRole : StaffRole, userId);

    /// <summary>Acts as one guardian, limited to the children they hold a care link for.</summary>
    public void ActAsParent(Guid practiceId, Guid guardianId, string userId) => (PracticeId, GuardianId, Role, UserId) = (practiceId, guardianId, ParentRole, userId);
}

/// <summary>
/// Sets the row-level security settings at the start of every transaction, scoped to that transaction,
/// so a pooled connection never carries one request's identity into the next. Outside a transaction no setting exists and policies return no rows.
/// </summary>
public sealed class TenantTransactionInterceptor(TenantContext tenant) : DbTransactionInterceptor
{
    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        using var command = Build(connection, result);
        command.ExecuteNonQuery();
        return result;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData, DbTransaction result, CancellationToken cancellationToken = default)
    {
        await using var command = Build(connection, result);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return result;
    }

    private DbCommand Build(DbConnection connection, DbTransaction transaction)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "SELECT set_config('app.practice_id', @practice, true), set_config('app.guardian_id', @guardian, true), " +
            "set_config('app.role', @role, true), set_config('app.user_id', @user, true)";
        Add(command, "practice", tenant.PracticeId?.ToString() ?? "");
        Add(command, "guardian", tenant.GuardianId?.ToString() ?? "");
        Add(command, "role", tenant.Role);
        Add(command, "user", tenant.UserId ?? "");
        return command;
    }

    private static void Add(DbCommand command, string name, string value)
    {
        var p = command.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        command.Parameters.Add(p);
    }
}
