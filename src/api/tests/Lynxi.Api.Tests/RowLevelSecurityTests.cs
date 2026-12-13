// src/api/tests/Lynxi.Api.Tests/RowLevelSecurityTests.cs
// Proves ADR 0006 against a real PostgreSQL: one practice cannot read another, a parent sees only their own child,
// a parent can never read acuity or notes, nobody but a clinician can change the plan, and the audit table is append-only.
// Queries use IgnoreQueryFilters or raw SQL on purpose, so they test the database policies and not EF's own filter.
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Lynxi.Api.Tests.DatabaseFixture;

namespace Lynxi.Api.Tests;

public class RowLevelSecurityTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> As<T>(TenantContext tenant, Func<LynxiDbContext, Task<T>> work)
    {
        await using var db = fixture.AppContext(tenant);
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var result = await work(db);
        await tx.CommitAsync(Ct);
        return result;
    }

    [Fact(DisplayName = "staff see their own practice and nothing of another")]
    public async Task StaffAreLimitedToTheirPractice()
    {
        var names = await As(Staff(PracticeA), db => db.Children.IgnoreQueryFilters().Select(c => c.FirstName).OrderBy(n => n).ToListAsync(Ct));
        Assert.Equal(["Léa", "Noah"], names);

        var other = await As(Staff(PracticeB), db => db.Children.IgnoreQueryFilters().Select(c => c.FirstName).ToListAsync(Ct));
        Assert.Equal(["Other"], other);

        Assert.Equal(1, await As(Staff(PracticeB), db => db.AcuityMeasurements.IgnoreQueryFilters().CountAsync(Ct)));
        Assert.Equal(1, await As(Staff(PracticeB), db => db.Practices.CountAsync(Ct)));
    }

    [Fact(DisplayName = "staff cannot write a row into another practice")]
    public async Task StaffCannotWriteAcrossPractices()
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => As(Staff(PracticeB), async db =>
        {
            db.ClinicalNotes.Add(new ClinicalNote { Id = Guid.NewGuid(), PracticeId = PracticeA, ChildId = ChildLea, ClinicianId = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000d1"), WrittenAt = DateTimeOffset.UtcNow, Text = "x" });
            return await db.SaveChangesAsync(Ct);
        }));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ((PostgresException)ex.InnerException!).SqlState);
    }

    [Fact(DisplayName = "with no identity set, the application role sees no rows at all")]
    public async Task NoIdentityMeansNoRows()
    {
        Assert.Equal(0, await As(new TenantContext(), db => db.Children.IgnoreQueryFilters().CountAsync(Ct)));
        Assert.Equal(0, await As(new TenantContext(), db => db.Practices.CountAsync(Ct)));

        // And outside any transaction, where the interceptor never ran.
        await using var db = fixture.AppContext(Staff(PracticeA));
        Assert.Equal(0, await db.Children.IgnoreQueryFilters().CountAsync(Ct));
    }

    [Fact(DisplayName = "a parent sees their own child and no other, even in the same practice")]
    public async Task ParentSeesOnlyTheirChild()
    {
        var lea = Parent(PracticeA, GuardianLea);
        Assert.Equal(["Léa"], await As(lea, db => db.Children.IgnoreQueryFilters().Select(c => c.FirstName).ToListAsync(Ct)));
        Assert.Equal([ChildLea], await As(lea, db => db.PatchSessions.IgnoreQueryFilters().Select(s => s.ChildId).Distinct().ToListAsync(Ct)));
        Assert.Equal([ChildLea], await As(lea, db => db.Prescriptions.IgnoreQueryFilters().Select(s => s.ChildId).ToListAsync(Ct)));
        Assert.Equal(1, await As(lea, db => db.Visits.IgnoreQueryFilters().CountAsync(Ct))); // the date of the visit, not its results
        Assert.Equal(1, await As(lea, db => db.Guardians.IgnoreQueryFilters().CountAsync(Ct))); // themselves only
    }

    [Theory(DisplayName = "rule 4: a parent can read no acuity, binocular test, note, alert, invite or audit row")]
    [InlineData("acuity_measurements")]
    [InlineData("binocular_tests")]
    [InlineData("clinical_notes")]
    [InlineData("clinician_alerts")]
    [InlineData("invites")]
    [InlineData("audit_entries")]
    public async Task ParentReadsNoClinicalResults(string table)
    {
        // The table name comes from the fixed list above, never from input.
#pragma warning disable EF1002, EF1003
        var count = await As(Parent(PracticeA, GuardianLea), db => db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM " + table).SingleAsync(Ct));
#pragma warning restore EF1002, EF1003
        Assert.Equal(0, count);
    }

    [Fact(DisplayName = "rule 3: a parent cannot change the plan")]
    public async Task ParentCannotChangeThePlan()
    {
        var lea = Parent(PracticeA, GuardianLea);
        var changed = await As(lea, db => db.Database.ExecuteSqlRawAsync("UPDATE prescriptions SET regime = 'DayAndNight'", Ct));
        Assert.Equal(0, changed);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => As(lea, db => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO prescriptions (id, practice_id, child_id, course_id, clinician_id, regime, patch_type, start_date) SELECT gen_random_uuid(), practice_id, child_id, course_id, clinician_id, 'AllDay', patch_type, start_date FROM prescriptions", Ct)));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact(DisplayName = "SME Q5: a parent records a session for their own child only; staff cannot add patching time")]
    public async Task OnlyTheFamilyRecordsSessions()
    {
        PatchSession Session(Guid child) => new() { Id = Guid.NewGuid(), PracticeId = PracticeA, ChildId = child, Day = new DateOnly(2026, 11, 2), StartedAt = DateTimeOffset.UtcNow, Minutes = 30, SyncedAt = DateTimeOffset.UtcNow };

        Assert.Equal(1, await As(Parent(PracticeA, GuardianLea), async db => { db.PatchSessions.Add(Session(ChildLea)); return await db.SaveChangesAsync(Ct); }));

        await Assert.ThrowsAsync<DbUpdateException>(() => As(Parent(PracticeA, GuardianLea), async db => { db.PatchSessions.Add(Session(ChildNoah)); return await db.SaveChangesAsync(Ct); }));
        await Assert.ThrowsAsync<DbUpdateException>(() => As(Staff(PracticeA), async db => { db.PatchSessions.Add(Session(ChildLea)); return await db.SaveChangesAsync(Ct); }));
    }

    [Fact(DisplayName = "the audit table is append-only for the application role")]
    public async Task AuditIsAppendOnly()
    {
        var staff = Staff(PracticeA);
        Assert.Equal(1, await As(staff, async db =>
        {
            db.AuditEntries.Add(new AuditEntry { Id = Guid.NewGuid(), PracticeId = PracticeA, Actor = "test", Action = "RegimeChanged", OccurredAt = DateTimeOffset.UtcNow });
            return await db.SaveChangesAsync(Ct);
        }));
        foreach (var sql in new[] { "UPDATE audit_entries SET action = 'x'", "DELETE FROM audit_entries" })
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(() => As(staff, db => db.Database.ExecuteSqlRawAsync(sql, Ct)));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
        }
    }

    [Fact(DisplayName = "EF's own query filter also limits a query to the current practice")]
    public async Task QueryFilterIsTheSecondLine()
    {
        await using var owner = fixture.OwnerContext(); // superuser: policies do not apply, so only the filter is at work
        Assert.Equal(0, await owner.Children.CountAsync(Ct));
        Assert.Equal(3, await owner.Children.IgnoreQueryFilters().CountAsync(Ct));
    }

    [Fact(DisplayName = "every table has forced row-level security and a policy, or is on the written allow-list")]
    public async Task EveryTableIsProtected()
    {
        await using var owner = fixture.OwnerContext();
        var unprotected = await owner.Database.SqlQueryRaw<string>("""
            SELECT c.relname AS "Value" FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND c.relkind = 'r'
              AND NOT (c.relrowsecurity AND c.relforcerowsecurity AND EXISTS (SELECT 1 FROM pg_policies p WHERE p.schemaname = 'public' AND p.tablename = c.relname))
            """).ToListAsync(Ct);
        Assert.Equal(Rls.Unprotected.Order(), unprotected.Order());

        var appIsPlain = await owner.Database.SqlQueryRaw<bool>($"SELECT (NOT rolsuper AND NOT rolbypassrls) AS \"Value\" FROM pg_roles WHERE rolname = '{Rls.AppRole}'").SingleAsync(Ct);
        Assert.True(appIsPlain);
    }
}
