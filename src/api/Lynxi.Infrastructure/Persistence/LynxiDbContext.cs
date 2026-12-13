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
        b.Entity<AuditEntry>().HasIndex(x => new { x.PracticeId, x.OccurredAt });

        b.Entity<Child>().HasOne<Clinician>().WithMany().HasForeignKey(x => x.LeadClinicianId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CareLink>().HasOne<Guardian>().WithMany().HasForeignKey(x => x.GuardianId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Prescription>().HasOne<TreatmentCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Consolidation>().HasOne<TreatmentCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Visit>().HasOne<TreatmentCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<AcuityMeasurement>().HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<BinocularTest>().HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Cascade);

        foreach (var entity in b.Model.GetEntityTypes().Where(e => typeof(IPracticeOwned).IsAssignableFrom(e.ClrType)).ToList())
        {
            var builder = b.Entity(entity.ClrType);
            builder.HasOne(typeof(Practice)).WithMany().HasForeignKey(nameof(IPracticeOwned.PracticeId)).OnDelete(DeleteBehavior.Cascade);
            if (entity.ClrType != typeof(Child) && entity.FindProperty("ChildId") is { } childId)
                builder.HasOne(typeof(Child)).WithMany().HasForeignKey(childId.Name).OnDelete(DeleteBehavior.Cascade);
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
