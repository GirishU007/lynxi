// src/api/Lynxi.Domain/TreatmentSnapshot.cs
// The facts about one child's treatment that the rules need, and nothing else: no names, no notes, no storage.
// It plays the part of the prototype's "patient" object; the API builds one from the database before asking a rule.
namespace Lynxi.Domain;

/// <summary>A regime in force from StartDate up to, not including, EndDate. EndDate is null for the current one.</summary>
public sealed record PrescriptionPeriod(PatchingRegime Regime, DateOnly StartDate, DateOnly? EndDate = null);

/// <summary>Minutes recorded by the timer on one day. SME (Q1): several per day add up.</summary>
public sealed record LoggedSession(DateOnly Day, int Minutes);

public sealed record HardDay(DateOnly Day, HardDayReason Reason);

/// <summary>The latest instruction sent to the family and whether they have confirmed reading it.</summary>
public sealed record PendingInstruction(DateOnly SentDay, bool Acknowledged);

public sealed record RecordedVisit(VisitKind Kind, DateOnly Day);

/// <summary>An acuity result in tenths; null when not measurable.</summary>
public sealed record AcuityReading(DateOnly Day, Eye Eye, int? Tenths);

public sealed record ConsolidationStart(ConsolidationFilter Filter, DateOnly StartDay);

public sealed record TreatmentSnapshot
{
    public required DateOnly FirstVisitDate { get; init; }
    public required Eye AmblyopicEye { get; init; }
    public PrescriptionPeriod? Current { get; init; }
    public IReadOnlyList<PrescriptionPeriod> Earlier { get; init; } = [];
    public ConsolidationStart? Consolidation { get; init; }
    public DateOnly? CompletedDate { get; init; }
    public IReadOnlyList<LoggedSession> Sessions { get; init; } = [];
    public IReadOnlyList<HardDay> DayReports { get; init; } = [];
    public PendingInstruction? Pending { get; init; }
    public IReadOnlyList<RecordedVisit> Visits { get; init; } = [];
    public IReadOnlyList<AcuityReading> Acuity { get; init; } = [];
}
