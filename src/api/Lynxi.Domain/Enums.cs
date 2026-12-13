// src/api/Lynxi.Domain/Enums.cs
// Domain enums, from reference/backend-contracts/Enums.cs. Stored and serialised as strings.
namespace Lynxi.Domain;

/// <summary>SME: a prescription is one of four regimes. Daily minutes are in <see cref="Regimes"/>.</summary>
public enum PatchingRegime
{
    SixHours,
    SchoolHours,
    AllDay,
    DayAndNight,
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
public enum ClinicianRole { Ophthalmologist, Orthoptist, PracticeAdmin }

public enum Eye { Left, Right }

public enum AmblyopiaCause { Strabismic, Anisometropic, Mixed }

public enum PatchType { Adhesive, ClothOnGlasses, Silicone }

public enum AcuityTest { Symbols, Letters, PreferentialLooking }

/// <summary>SME (Q3): tier from the baseline acuity of the amblyopic eye. Computed and tested, shown nowhere in this build.</summary>
public enum GameTier { A, B, C }

/// <summary>Status on the clinician's list. Evaluation order: docs/01-functional-specifications.md, section 2.5.</summary>
public enum ChildStatus { Attention, Watch, OnTrack, New, Consolidation, Completed }

public enum FlagSeverity { High, Medium }

public enum FlagCode { NoLogs, LowAdherence, OverTime, Skin, Unacknowledged, ControlOverdue }

public enum ControlState { Done, Due, Overdue, Upcoming }

/// <summary>What a clinician's instruction to the family is about.</summary>
public enum InstructionKind { RegimeChange, ConsolidationStart }

/// <summary>SME (Q4): the three skin-care tips, in Chrysanthi's order. The apps hold the wording; the repair cream is named without a brand until N5 is signed off.</summary>
public enum SkinTip { PatchSize, RepairCream, SiliconePatch }

/// <summary>Machine-readable reason returned with HTTP 422 when a domain rule refuses a request.</summary>
public enum RuleViolation
{
    NotInPatchingPhase,
    SameRegime,
    UnknownRegime,
    UnknownFilter,
    InvalidSessionMinutes,
    SessionTooLong,
    SessionNotToday,
    SessionOutOfRange,
    SessionOverlaps,
    AcuityRequired,
    ControlAlreadyRecorded,
    NotInConsolidationPhase,
    FinalControlMissing,
    GiftNotAvailable,
    InviteNotValid,
}
