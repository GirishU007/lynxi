// backend-contracts/Enums.cs
// Domain enums shared by the EF Core entities and the API DTOs.
// Stored as strings in PostgreSQL (HasConversion<string>()). Serialised as strings in JSON.
// Keep in step with REGIMES, CONTROLS and FILTERS in app/src/core/domain.js.
namespace Lynxi.Contracts;

/// <summary>SME: a prescription is one of four regimes. Daily minutes are in <see cref="DomainRules"/>.</summary>
public enum PatchingRegime
{
    SixHours,      // 6 hours a day
    SchoolHours,   // school hours, 8 hours
    AllDay,        // all day, off at night (assumed 12 hours)
    DayAndNight,   // 24 hours
}

/// <summary>SME: patching, then consolidation with a filter, then a final control closes the course.</summary>
public enum TreatmentPhase { Patching, Consolidation, Completed }

/// <summary>SME: first visit, controls at 10 days and 1, 2, 3 months, then a final control.</summary>
public enum VisitKind { First, Day10, Month1, Month2, Month3, Final }

/// <summary>SME: the filter placed on the glasses during consolidation.</summary>
public enum ConsolidationFilter { Ryser, PressOn }

/// <summary>Reasons a parent can give for a hard day. SME: Skin shows care tips; Refused arms the brave bonus.</summary>
public enum HardDayReason { Refused, Skin, Ill, Forgot, Other }

/// <summary>SME (Q17): both roles can prescribe and change a regime.</summary>
public enum ClinicianRole { Ophthalmologist, Orthoptist }

public enum Eye { Left, Right }

public enum AmblyopiaCause { Strabismic, Anisometropic, Mixed }

public enum PatchType { Adhesive, ClothOnGlasses, Silicone }

public enum AcuityTest { Symbols, Letters, PreferentialLooking }

/// <summary>SME (Q3): tier from the baseline acuity of the amblyopic eye. A = 1 to 2/10, B = 3 to 5/10, C = 6/10 and more.</summary>
public enum GameTier { A, B, C }

/// <summary>Status shown on the clinician's list. Evaluation order is in docs/01-functional-specifications.md, section 2.5.</summary>
public enum ChildStatus { Attention, Watch, OnTrack, New, Consolidation, Completed }

public enum FlagSeverity { High, Medium }

public enum FlagCode { NoLogs, LowAdherence, OverTime, Skin, Unacknowledged, ControlOverdue }

public enum ControlState { Done, Due, Overdue, Upcoming }

/// <summary>Machine-readable reason returned with HTTP 422 when a domain rule refuses a request.</summary>
public enum RuleViolation
{
    NotInPatchingPhase,
    SameRegime,
    UnknownRegime,
    InvalidSessionMinutes,
    SessionNotToday,
    AcuityRequired,
    ControlAlreadyRecorded,
    NotInConsolidationPhase,
    FinalControlMissing,
    GiftNotAvailable,
}
