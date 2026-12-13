// src/api/tests/Lynxi.Api.Tests/DatabaseFixture.cs
// A real PostgreSQL (the same pgvector image as Docker Compose) started once for the database tests.
// Migrations run as the container's superuser, as in production; the tests then connect as the application role.
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Lynxi.Api.Tests;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string AppPassword = "test-only";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();

    public static readonly Guid PracticeA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid PracticeB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    public static readonly Guid GuardianLea = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000a1");
    public static readonly Guid GuardianNoah = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000a2");
    public static readonly Guid ChildLea = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000c1");
    public static readonly Guid ChildNoah = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000c2");
    public static readonly Guid ChildOther = Guid.Parse("bbbbbbbb-0000-0000-0000-0000000000c1");
    public static readonly Guid ClinicianA = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000d1");

    public string OwnerConnection => _container.GetConnectionString();

    public string AppConnection => new NpgsqlConnectionStringBuilder(OwnerConnection) { Username = Rls.AppRole, Password = AppPassword }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        await using (var owner = OwnerContext())
        {
            await owner.Database.MigrateAsync();
            await owner.Database.ExecuteSqlRawAsync($"ALTER ROLE {Rls.AppRole} LOGIN PASSWORD '{AppPassword}'");
            Seed(owner);
            await owner.SaveChangesAsync();
        }
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    /// <summary>A context on the owner connection. The container's owner is a superuser, so policies do not apply to it.</summary>
    public LynxiDbContext OwnerContext() => Context(OwnerConnection, new TenantContext());

    /// <summary>A context on the owner connection acting as a tenant: policies do not apply, EF's query filter does.</summary>
    public LynxiDbContext OwnerAs(TenantContext tenant) => Context(OwnerConnection, tenant);

    /// <summary>A context on the application role's connection, acting as the given tenant, with the interceptor the API uses.</summary>
    public LynxiDbContext AppContext(TenantContext tenant) => Context(AppConnection, tenant);

    /// <summary>An orthoptist or ophthalmologist of the practice.</summary>
    public static TenantContext Staff(Guid practiceId)
    {
        var t = new TenantContext();
        t.ActAsStaff(practiceId, "test-prescriber", prescriber: true);
        return t;
    }

    /// <summary>The practice admin: staff, but not a prescriber.</summary>
    public static TenantContext Admin(Guid practiceId)
    {
        var t = new TenantContext();
        t.ActAsStaff(practiceId, "test-admin", prescriber: false);
        return t;
    }

    public static TenantContext Parent(Guid practiceId, Guid guardianId)
    {
        var t = new TenantContext();
        t.ActAsParent(practiceId, guardianId, "test-parent");
        return t;
    }

    private static LynxiDbContext Context(string connection, TenantContext tenant) =>
        new(new DbContextOptionsBuilder<LynxiDbContext>()
            .UseNpgsql(connection)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new TenantTransactionInterceptor(tenant))
            .Options, tenant);

    /// <summary>Two practices. A has two families (Léa, Noah); B has one child. Every person is made up.</summary>
    private static void Seed(LynxiDbContext db)
    {
        var day = new DateOnly(2026, 11, 1);
        foreach (var (practice, name) in new[] { (PracticeA, "Practice A"), (PracticeB, "Practice B") })
        {
            db.Practices.Add(new Practice { Id = practice, Name = name, City = "Montpellier" });
            db.Clinicians.Add(new Clinician { Id = ClinicianOf(practice), PracticeId = practice, Name = "Dr " + name, Role = ClinicianRole.Ophthalmologist, Login = "dr@" + practice });
        }
        AddChild(db, PracticeA, ChildLea, "Léa", GuardianLea, day);
        AddChild(db, PracticeA, ChildNoah, "Noah", GuardianNoah, day);
        AddChild(db, PracticeB, ChildOther, "Other", Guid.Parse("bbbbbbbb-0000-0000-0000-0000000000a1"), day);
    }

    private static Guid ClinicianOf(Guid practice) => practice == PracticeA
        ? Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000d1")
        : Guid.Parse("bbbbbbbb-0000-0000-0000-0000000000d1");

    private static void AddChild(LynxiDbContext db, Guid practice, Guid child, string name, Guid guardian, DateOnly day)
    {
        var clinician = ClinicianOf(practice);
        var course = Guid.NewGuid();
        var visit = Guid.NewGuid();
        db.Children.Add(new Child { Id = child, PracticeId = practice, LeadClinicianId = clinician, FirstName = name, LastName = "Test", DateOfBirth = new DateOnly(2021, 1, 1), AmblyopicEye = Eye.Left });
        db.Guardians.Add(new Guardian { Id = guardian, PracticeId = practice, Name = "Parent of " + name, Login = "parent@" + child });
        db.CareLinks.Add(new CareLink { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, GuardianId = guardian, Relation = "Mother" });
        db.TreatmentCourses.Add(new TreatmentCourse { Id = course, PracticeId = practice, ChildId = child, FirstVisitDate = day });
        db.Prescriptions.Add(new Prescription { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, CourseId = course, ClinicianId = clinician, Regime = PatchingRegime.SixHours, StartDate = day });
        db.Visits.Add(new Visit { Id = visit, PracticeId = practice, ChildId = child, CourseId = course, ClinicianId = clinician, Kind = VisitKind.First, VisitDate = day });
        db.AcuityMeasurements.Add(new AcuityMeasurement { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = visit, Eye = Eye.Left, Tenths = 4 });
        db.BinocularTests.Add(new BinocularTest { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = visit, LangScore = 2 });
        db.ClinicalNotes.Add(new ClinicalNote { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, ClinicianId = clinician, WrittenAt = DateTimeOffset.UtcNow, Text = "4/10 at the first visit." });
        db.PatchSessions.Add(new PatchSession { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, Day = day, StartedAt = DateTimeOffset.UtcNow, Minutes = 120, SyncedAt = DateTimeOffset.UtcNow });
        db.FamilyInstructions.Add(new FamilyInstruction { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, ClinicianId = clinician, Kind = InstructionKind.RegimeChange, Regime = PatchingRegime.SixHours, Message = "Keep going.", SentDay = day, SentAt = DateTimeOffset.UtcNow });
        db.ClinicianAlerts.Add(new ClinicianAlert { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, ClinicianId = clinician, Flag = FlagCode.NoLogs, RaisedAt = DateTimeOffset.UtcNow });
        db.Invites.Add(new Invite { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, CodeHash = "hash-" + child, ExpiresAt = DateTimeOffset.UtcNow.AddDays(7) });
        db.AuditEntries.Add(new AuditEntry { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, Actor = "seed", Action = "FirstVisit", OccurredAt = DateTimeOffset.UtcNow });
    }
}
