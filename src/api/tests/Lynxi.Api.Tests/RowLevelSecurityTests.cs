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

[Collection(DatabaseCollection.Name)]
public class RowLevelSecurityTests(DatabaseFixture fixture)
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
        var update = await Assert.ThrowsAsync<PostgresException>(() => As(lea, db => db.Database.ExecuteSqlRawAsync("UPDATE prescriptions SET regime = 'DayAndNight'", Ct)));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, update.SqlState);
        Assert.Equal(0, await As(lea, db => db.Database.ExecuteSqlRawAsync("UPDATE prescriptions SET end_date = '2026-12-01'", Ct))); // the one writable column: no row is visible to a parent for update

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

    [Fact(DisplayName = "EF's own query filter also limits a query to the current practice, context by context")]
    public async Task QueryFilterIsTheSecondLine()
    {
        // On the owner's connection (a superuser) policies do not apply, so only the filter is at work.
        await using var none = fixture.OwnerAs(new TenantContext());
        Assert.Equal(0, await none.Children.CountAsync(Ct));
        Assert.Equal(3, await none.Children.IgnoreQueryFilters().CountAsync(Ct));
        await using var a = fixture.OwnerAs(Staff(PracticeA));
        Assert.Equal(2, await a.Children.CountAsync(Ct));
        await using var b = fixture.OwnerAs(Staff(PracticeB));
        Assert.Equal(["Other"], await b.Children.Select(c => c.FirstName).ToListAsync(Ct));
    }

    [Fact(DisplayName = "rule 3: a parent can mark an instruction as read and change nothing else in it")]
    public async Task ParentCanOnlyAcknowledge()
    {
        var lea = Parent(PracticeA, GuardianLea);
        foreach (var sql in new[] { "UPDATE family_instructions SET regime = 'SixHours'", "UPDATE family_instructions SET message = 'forged'", "UPDATE family_instructions SET sent_day = '2030-01-01'" })
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(() => As(lea, db => db.Database.ExecuteSqlRawAsync(sql, Ct)));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
        }
        var read = await As(lea, db => db.FamilyInstructions.IgnoreQueryFilters().ExecuteUpdateAsync(u => u.SetProperty(i => i.ReadAt, DateTimeOffset.UtcNow).SetProperty(i => i.ReadByGuardianId, GuardianLea), Ct));
        Assert.Equal(1, read); // their own child's instruction only
    }

    [Fact(DisplayName = "rule 3: the practice admin reads the plan but cannot write it; a prescriber can")]
    public async Task OnlyPrescribersWriteThePlan()
    {
        const string insert = "INSERT INTO prescriptions (id, practice_id, child_id, course_id, clinician_id, regime, patch_type, start_date, end_date) SELECT gen_random_uuid(), practice_id, child_id, course_id, clinician_id, 'AllDay', patch_type, '2026-10-01', '2026-11-01' FROM prescriptions WHERE child_id = {0} LIMIT 1";
        Assert.Equal(2, await As(Admin(PracticeA), db => db.Prescriptions.CountAsync(Ct)));
        var ex = await Assert.ThrowsAsync<PostgresException>(() => As(Admin(PracticeA), db => db.Database.ExecuteSqlRawAsync(insert, [ChildNoah], Ct)));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
        Assert.Equal(1, await As(Staff(PracticeA), db => db.Database.ExecuteSqlRawAsync(insert, [ChildNoah], Ct)));

        // Even a prescriber can only close a prescription, never rewrite it.
        ex = await Assert.ThrowsAsync<PostgresException>(() => As(Staff(PracticeA), db => db.Database.ExecuteSqlRawAsync("UPDATE prescriptions SET regime = 'DayAndNight'", Ct)));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Theory(DisplayName = "the application deletes nothing but a timer session: no child, course, result, note or audit row")]
    [InlineData("children")]
    [InlineData("treatment_courses")]
    [InlineData("prescriptions")]
    [InlineData("visits")]
    [InlineData("acuity_measurements")]
    [InlineData("clinical_notes")]
    [InlineData("audit_entries")]
    public async Task StaffCannotDelete(string table)
    {
#pragma warning disable EF1002, EF1003 // the table name comes from the fixed list above
        var ex = await Assert.ThrowsAsync<PostgresException>(() => As(Staff(PracticeA), db => db.Database.ExecuteSqlRawAsync("DELETE FROM " + table, Ct)));
#pragma warning restore EF1002, EF1003
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact(DisplayName = "a row cannot point at another practice's child, nor be moved to another practice")]
    public async Task NoCrossPracticeReferences()
    {
        var fk = await Assert.ThrowsAsync<DbUpdateException>(() => As(Staff(PracticeA), async db =>
        {
            db.ClinicalNotes.Add(new ClinicalNote { Id = Guid.NewGuid(), PracticeId = PracticeA, ChildId = ChildOther, ClinicianId = ClinicianA, WrittenAt = DateTimeOffset.UtcNow, Text = "x" });
            return await db.SaveChangesAsync(Ct);
        }));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ((PostgresException)fk.InnerException!).SqlState);

        var moved = await Assert.ThrowsAsync<PostgresException>(() => As(Staff(PracticeA), db => db.Database.ExecuteSqlRawAsync("UPDATE children SET practice_id = {0}", [PracticeB], Ct)));
        Assert.Contains(moved.SqlState, new[] { PostgresErrorCodes.InsufficientPrivilege, PostgresErrorCodes.ForeignKeyViolation });
    }

    [Fact(DisplayName = "a parent cannot act in another guardian's name, and a session must be 1 to 1 440 minutes")]
    public async Task ParentWritesAreBound()
    {
        var lea = Parent(PracticeA, GuardianLea);
        Consent ConsentBy(Guid guardian) => new() { Id = Guid.NewGuid(), PracticeId = PracticeA, ChildId = ChildLea, GuardianId = guardian, Version = "v1", GivenAt = DateTimeOffset.UtcNow };
        Assert.Equal(1, await As(lea, async db => { db.Consents.Add(ConsentBy(GuardianLea)); return await db.SaveChangesAsync(Ct); }));
        await Assert.ThrowsAsync<DbUpdateException>(() => As(lea, async db => { db.Consents.Add(ConsentBy(GuardianNoah)); return await db.SaveChangesAsync(Ct); }));

        var check = await Assert.ThrowsAsync<DbUpdateException>(() => As(lea, async db =>
        {
            db.PatchSessions.Add(new PatchSession { Id = Guid.NewGuid(), PracticeId = PracticeA, ChildId = ChildLea, Day = new DateOnly(2026, 11, 3), StartedAt = DateTimeOffset.UtcNow, Minutes = -500000, SyncedAt = DateTimeOffset.UtcNow });
            return await db.SaveChangesAsync(Ct);
        }));
        Assert.Equal(PostgresErrorCodes.CheckViolation, ((PostgresException)check.InnerException!).SqlState);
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
