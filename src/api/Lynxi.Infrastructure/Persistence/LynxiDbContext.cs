// src/api/Lynxi.Infrastructure/Persistence/LynxiDbContext.cs
// EF Core model for PostgreSQL. Snake-case names, enums as strings, and a query filter per practice
// as the second line of defence behind the row-level security policies (ADR 0006).
using System.Linq.Expressions;
using Lynxi.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Lynxi.Infrastructure.Persistence;

public class LynxiDbContext(DbContextOptions<LynxiDbContext> options, TenantContext tenant) : DbContext(options)
{
    /// <summary>The practice every query is limited to. Guid.Empty matches nothing.</summary>
    public Guid CurrentPracticeId => tenant.PracticeId ?? Guid.Empty;

    public DbSet<Practice> Practices => Set<Practice>();
    public DbSet<Clinician> Clinicians => Set<Clinician>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<CareLink> CareLinks => Set<CareLink>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<TreatmentCourse> TreatmentCourses => Set<TreatmentCourse>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<FamilyInstruction> FamilyInstructions => Set<FamilyInstruction>();
    public DbSet<Consolidation> Consolidations => Set<Consolidation>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<AcuityMeasurement> AcuityMeasurements => Set<AcuityMeasurement>();
    public DbSet<BinocularTest> BinocularTests => Set<BinocularTest>();
    public DbSet<PatchSession> PatchSessions => Set<PatchSession>();
    public DbSet<DayReport> DayReports => Set<DayReport>();
    public DbSet<ClinicalNote> ClinicalNotes => Set<ClinicalNote>();
    public DbSet<StickerAward> StickerAwards => Set<StickerAward>();
    public DbSet<RewardSettings> RewardSettings => Set<RewardSettings>();
    public DbSet<ClinicianAlert> ClinicianAlerts => Set<ClinicianAlert>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<Invite> Invites => Set<Invite>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enums are stored as their names so the database stays readable.
        foreach (var enumType in typeof(Practice).Assembly.GetTypes().Where(t => t.IsEnum))
            configurationBuilder.Properties(enumType).HaveConversion(typeof(EnumToStringConverter<>).MakeGenericType(enumType)).HaveMaxLength(32);
        configurationBuilder.Properties<string>().HaveMaxLength(2000);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<RewardSettings>().HasKey(x => x.ChildId);
        b.Entity<AuditEntry>().Property(x => x.Data).HasColumnType("jsonb");

        b.Entity<Clinician>().HasIndex(x => x.Login).IsUnique();
        b.Entity<Guardian>().HasIndex(x => x.Login).IsUnique();
        b.Entity<CareLink>().HasIndex(x => new { x.GuardianId, x.ChildId }).IsUnique();
        b.Entity<TreatmentCourse>().HasIndex(x => x.ChildId).IsUnique();
        b.Entity<Consolidation>().HasIndex(x => x.CourseId).IsUnique();
        b.Entity<Visit>().HasIndex(x => new { x.CourseId, x.Kind }).IsUnique(); // a control cannot be recorded twice (W4)
        b.Entity<PatchSession>().HasIndex(x => new { x.ChildId, x.Day });
        b.Entity<DayReport>().HasIndex(x => new { x.ChildId, x.Day });
        b.Entity<StickerAward>().HasIndex(x => new { x.ChildId, x.Day });
        b.Entity<Invite>().HasIndex(x => x.CodeHash).IsUnique();
        b.Entity<Device>().HasIndex(x => x.Token).IsUnique();
        b.Entity<Prescription>().HasIndex(x => x.CourseId).HasFilter("end_date IS NULL").IsUnique(); // one open plan per child, whatever two clinicians click at once
        b.Entity<StickerAward>().HasIndex(x => new { x.ChildId, x.Day, x.IsBonus }).IsUnique(); // the gift opens once a day
        b.Entity<FamilyInstruction>().HasIndex(x => new { x.ChildId, x.SentAt });
        b.Entity<ClinicianAlert>().HasIndex(x => new { x.ClinicianId, x.RaisedAt });
        b.Entity<AuditEntry>().HasIndex(x => new { x.PracticeId, x.OccurredAt });

        b.Entity<PatchSession>().ToTable(t => t.HasCheckConstraint("ck_patch_sessions_minutes", "minutes BETWEEN 1 AND 1440"));
        b.Entity<AcuityMeasurement>().ToTable(t => t.HasCheckConstraint("ck_acuity_measurements_tenths", "tenths BETWEEN 1 AND 10"));
        b.Entity<BinocularTest>().ToTable(t => t.HasCheckConstraint("ck_binocular_tests_lang_score", "lang_score BETWEEN 0 AND 3"));

        // Every reference to a person, course or visit is a composite key that includes practice_id, so a row can never
        // point at another practice's child, clinician or guardian (row-level security does not apply to foreign-key checks).
        // Nothing cascades: deleting a child cannot take audit entries, notes or results with it.
        var references = new (string Property, Type Principal)[]
        {
            ("ChildId", typeof(Child)), ("LeadClinicianId", typeof(Clinician)), ("ClinicianId", typeof(Clinician)),
            ("GuardianId", typeof(Guardian)), ("ReadByGuardianId", typeof(Guardian)), ("CourseId", typeof(TreatmentCourse)), ("VisitId", typeof(Visit)),
        };
        foreach (var entity in b.Model.GetEntityTypes().Where(e => typeof(IPracticeOwned).IsAssignableFrom(e.ClrType)).ToList())
        {
            var builder = b.Entity(entity.ClrType);
            builder.HasOne(typeof(Practice)).WithMany().HasForeignKey(nameof(IPracticeOwned.PracticeId)).OnDelete(DeleteBehavior.Restrict);
            foreach (var (property, principal) in references)
            {
                if (entity.FindProperty(property) is null) continue;
                builder.HasOne(principal).WithMany()
                    .HasForeignKey(nameof(IPracticeOwned.PracticeId), property)
                    .HasPrincipalKey(nameof(IPracticeOwned.PracticeId), "Id")
                    .OnDelete(DeleteBehavior.Restrict);
            }
            builder.HasQueryFilter(PracticeFilter(entity.ClrType));
        }
    }

    /// <summary>Builds "row => row.PracticeId == this.CurrentPracticeId" for an entity type.</summary>
    private LambdaExpression PracticeFilter(Type entityType)
    {
        var row = Expression.Parameter(entityType, "row");
        var body = Expression.Equal(
            Expression.Property(row, nameof(IPracticeOwned.PracticeId)),
            Expression.Property(Expression.Constant(this), nameof(CurrentPracticeId)));
        return Expression.Lambda(body, row);
    }
}

/// <summary>Lets "dotnet ef" build the model without starting the API. It never opens the connection when adding a migration.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<LynxiDbContext>
{
    public LynxiDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("LYNXI_OWNER_CONNECTION") ?? "Host=localhost;Database=lynxi";
        var options = new DbContextOptionsBuilder<LynxiDbContext>().UseNpgsql(connection).UseSnakeCaseNamingConvention().Options;
        return new LynxiDbContext(options, new TenantContext());
    }
}
