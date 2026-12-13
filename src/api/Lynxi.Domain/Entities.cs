// src/api/Lynxi.Domain/Entities.cs
// Stored entities, from reference/backend-contracts/Entities.cs and the diagram in docs/02-technical-architecture.md, section 2.
// Changes from the reference (docs/03-build-plan.md, F5 and F6): every row carries PracticeId, and ChildId where it concerns a child,
// so row-level security can test them directly; Child has a last name; FamilyInstruction replaces Acknowledgement.
// Adherence, streak, flags, status and control states are never stored: Lynxi.Domain computes them.
namespace Lynxi.Domain.Entities;

/// <summary>Marks a row that belongs to one practice. Every such table has a row-level security policy (ADR 0006).</summary>
public interface IPracticeOwned
{
    Guid PracticeId { get; }
}

public class Practice
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string City { get; set; }
    /// <summary>IANA time zone that defines the practice's calendar day (ADR 0005).</summary>
    public string TimeZone { get; set; } = "Europe/Paris";
}

public class Clinician : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public required string Name { get; set; }
    public ClinicianRole Role { get; set; }
    /// <summary>The sign-in name in Keycloak. Links a token to this row.</summary>
    public required string Login { get; set; }
}

public class Guardian : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public required string Name { get; set; }
    /// <summary>The sign-in name in Keycloak. Links a token to this row.</summary>
    public required string Login { get; set; }
}

public class CareLink : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid GuardianId { get; set; }
    public required string Relation { get; set; }
}

public class Child : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid LeadClinicianId { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public Eye AmblyopicEye { get; set; }
    public AmblyopiaCause Cause { get; set; }
    public bool WearsGlasses { get; set; }
}

/// <summary>One course of treatment for a child: the aggregate that owns the lifecycle.</summary>
public class TreatmentCourse : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public TreatmentPhase Phase { get; set; } = TreatmentPhase.Patching;
    public DateOnly FirstVisitDate { get; set; }
    public DateOnly? CompletedDate { get; set; }
}

/// <summary>A regime change closes the current row (EndDate) and adds a new one; nothing else is ever edited.</summary>
public class Prescription : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ClinicianId { get; set; }
    public PatchingRegime Regime { get; set; }
    public PatchType PatchType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }
}

/// <summary>A message from the clinician that the family is asked to confirm: a regime change or the start of consolidation.</summary>
public class FamilyInstruction : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid ClinicianId { get; set; }
    public InstructionKind Kind { get; set; }
    public PatchingRegime? Regime { get; set; }
    public ConsolidationFilter? Filter { get; set; }
    public string? Message { get; set; }
    public DateOnly SentDay { get; set; }
    public DateTimeOffset SentAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Guid? ReadByGuardianId { get; set; }
}

public class Consolidation : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ClinicianId { get; set; }
    public ConsolidationFilter Filter { get; set; }
    public DateOnly StartDate { get; set; }
}

/// <summary>Insert-only. Holds the date and kind only, so a parent may read it; results are in AcuityMeasurement and BinocularTest.</summary>
public class Visit : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ClinicianId { get; set; }
    public VisitKind Kind { get; set; }
    public DateOnly VisitDate { get; set; }
}

/// <summary>Never readable by the parent role (rule 4).</summary>
public class AcuityMeasurement : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid VisitId { get; set; }
    public Eye Eye { get; set; }
    /// <summary>Tenths, 1 to 10. Null when not measurable.</summary>
    public int? Tenths { get; set; }
    public AcuityTest Test { get; set; }
}

/// <summary>Never readable by the parent role.</summary>
public class BinocularTest : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid VisitId { get; set; }
    /// <summary>Lang test, out of 3. Null when not done.</summary>
    public int? LangScore { get; set; }
    /// <summary>TNO result as the clinician writes it. Notation to confirm (N12).</summary>
    public string? TnoResult { get; set; }
}

/// <summary>SME (Q5): created only by the app's timer. Id comes from the phone so a retried sync is idempotent.</summary>
public class PatchSession : IPracticeOwned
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

public class DayReport : IPracticeOwned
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

/// <summary>Never readable by the parent role: a note can quote an acuity result.</summary>
public class ClinicalNote : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid ClinicianId { get; set; }
    public DateTimeOffset WrittenAt { get; set; }
    public required string Text { get; set; }
}

public class StickerAward : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public DateOnly Day { get; set; }
    public required string Sticker { get; set; }
    public bool IsBonus { get; set; }
}

public class RewardSettings : IPracticeOwned
{
    public Guid ChildId { get; set; }
    public Guid PracticeId { get; set; }
    public required string Treat { get; set; }
}

/// <summary>SME (Q16): an alert for the clinician. In this build it feeds the bell on the dashboard.</summary>
public class ClinicianAlert : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid ClinicianId { get; set; }
    public FlagCode Flag { get; set; }
    public DateTimeOffset RaisedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

public class Reminder : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid GuardianId { get; set; }
    public bool Enabled { get; set; }
    public TimeOnly AtTime { get; set; }
}

public class Consent : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public Guid GuardianId { get; set; }
    public required string Version { get; set; }
    public DateTimeOffset GivenAt { get; set; }
    public DateTimeOffset? WithdrawnAt { get; set; }
}

public class Invite : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid ChildId { get; set; }
    public required string CodeHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

/// <summary>A phone that receives push notifications for one guardian. The token comes from Expo; it identifies an app install, not a person.</summary>
public class Device : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid GuardianId { get; set; }
    public required string Token { get; set; }
    /// <summary>"ios" or "android".</summary>
    public required string Platform { get; set; }
    /// <summary>"fr" or "en": the language of the notification text.</summary>
    public required string Language { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }
}

/// <summary>Append-only record of every regime change, control, consolidation start and completion. The application role can insert and read, never change.</summary>
public class AuditEntry : IPracticeOwned
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid? ChildId { get; set; }
    public required string Actor { get; set; }
    public required string Action { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>Details as JSON. Ids and codes only.</summary>
    public string Data { get; set; } = "{}";
}
