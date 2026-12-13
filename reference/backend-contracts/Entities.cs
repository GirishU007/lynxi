// backend-contracts/Entities.cs
// EF Core entity definitions matching the ERD in docs/02-technical-architecture.md, section 2.
// Reference only: not compiled yet. Move to Lynxi.Domain when the solution is created.
// Every clinical entity carries PracticeId for PostgreSQL row-level security.
namespace Lynxi.Contracts.Entities;

public class Practice
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string City { get; set; }
    public List<Clinician> Clinicians { get; } = [];
    public List<Child> Children { get; } = [];
}

public class Clinician
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public required string Name { get; set; }
    public ClinicianRole Role { get; set; }
}

public class Guardian
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Contact { get; set; }
}

public class CareLink
{
    public Guid Id { get; set; }
    public Guid ChildId { get; set; }
    public Guid GuardianId { get; set; }
    public required string Relation { get; set; }
}

public class Child
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid LeadClinicianId { get; set; }
    public required string FirstName { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public Eye AmblyopicEye { get; set; }
    public AmblyopiaCause Cause { get; set; }
    public bool WearsGlasses { get; set; }
    public TreatmentCourse? Course { get; set; }
    public List<PatchSession> Sessions { get; } = [];
    public List<DayReport> DayReports { get; } = [];
}

/// <summary>One course of treatment for a child: the aggregate that owns the lifecycle.</summary>
public class TreatmentCourse
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public TreatmentPhase Phase { get; set; } = TreatmentPhase.Patching;
    public DateOnly FirstVisitDate { get; set; }
    public DateOnly? CompletedDate { get; set; }
    /// <summary>Fixed at the first visit from the baseline acuity; null when acuity is not in tenths.</summary>
    public GameTier? GameTier { get; set; }
    public List<Prescription> Prescriptions { get; } = [];
    public List<Visit> Visits { get; } = [];
    public Consolidation? Consolidation { get; set; }
}

/// <summary>Insert-only. A regime change closes the current row (EndDate) and adds a new one.</summary>
public class Prescription
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ClinicianId { get; set; }
    public PatchingRegime Regime { get; set; }
    public PatchType PatchType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? MessageToFamily { get; set; }
    public Acknowledgement? Acknowledgement { get; set; }
}

public class Acknowledgement
{
    public Guid Id { get; set; }
    public Guid PrescriptionId { get; set; }
    public Guid GuardianId { get; set; }
    public DateTimeOffset ReadAt { get; set; }
}

public class Consolidation
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ClinicianId { get; set; }
    public ConsolidationFilter Filter { get; set; }
    public DateOnly StartDate { get; set; }
}

/// <summary>Insert-only. Every visit records acuity for the amblyopic eye; the first visit also records binocular tests.</summary>
public class Visit
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ClinicianId { get; set; }
    public VisitKind Kind { get; set; }
    public DateOnly VisitDate { get; set; }
    public List<AcuityMeasurement> Acuity { get; } = [];
    public BinocularTest? Binocular { get; set; }
}

public class AcuityMeasurement
{
    public Guid Id { get; set; }
    public Guid VisitId { get; set; }
    public Eye Eye { get; set; }
    /// <summary>Tenths, 1 to 10. Null when not measurable.</summary>
    public int? Tenths { get; set; }
    public AcuityTest Test { get; set; }
}

public class BinocularTest
{
    public Guid Id { get; set; }
    public Guid VisitId { get; set; }
    /// <summary>Lang test, shapes seen out of 3. Null when not done.</summary>
    public int? LangScore { get; set; }
    /// <summary>TNO result as written by the clinician. Notation to confirm with the SME (N12).</summary>
    public string? TnoResult { get; set; }
}

/// <summary>SME (Q5): created only by the app's timer. Id is generated on the phone so a retried sync is idempotent.</summary>
public class PatchSession
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public DateOnly Day { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public int Minutes { get; set; }
    public string? Activity { get; set; }
    public DateTimeOffset SyncedAt { get; set; }
}

public class DayReport
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public DateOnly Day { get; set; }
    public HardDayReason Reason { get; set; }
    public string? Note { get; set; }
    /// <summary>SME (Q4): true when a refusal armed the extra reward for that day.</summary>
    public bool BonusArmed { get; set; }
}

public class ClinicalNote
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid ClinicianId { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
    public required string Text { get; set; }
}

public class StickerAward
{
    public Guid Id { get; set; }
    public Guid ChildId { get; set; }
    public DateOnly Day { get; set; }
    public required string Sticker { get; set; }
    public bool IsBonus { get; set; }
}

public class RewardSettings
{
    public Guid ChildId { get; set; }
    public required string Treat { get; set; }
}

/// <summary>SME (Q16): an alert sent to the clinician's phone.</summary>
public class ClinicianAlert
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid ClinicianId { get; set; }
    public FlagCode Flag { get; set; }
    public DateTimeOffset SentAt { get; set; }
    public required string Channel { get; set; }
}

public class Reminder
{
    public Guid Id { get; set; }
    public Guid GuardianId { get; set; }
    public Guid ChildId { get; set; }
    public bool Enabled { get; set; }
    public TimeOnly AtTime { get; set; }
}

public class Consent
{
    public Guid Id { get; set; }
    public Guid GuardianId { get; set; }
    public Guid ChildId { get; set; }
    public required string Version { get; set; }
    public DateTimeOffset GivenAt { get; set; }
    public DateTimeOffset? WithdrawnAt { get; set; }
}

public class Invite
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public required string CodeHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}
