// backend-contracts/Dtos.cs
// Request and response records for the REST API and SignalR hub in docs/02-technical-architecture.md, section 3.
// The OpenAPI document generated from these is the source of the TypeScript client.
namespace Lynxi.Contracts;

// ---------- shared ----------

public record FlagDto(FlagCode Code, FlagSeverity Severity, string Label);

public record ControlDto(VisitKind Kind, DateOnly DueDate, ControlState State, DateOnly? VisitDate, int? AcuityTenths);

public record AcuityDto(DateOnly Date, Eye Eye, int? Tenths, AcuityTest Test);

public record PrescriptionDto(PatchingRegime Regime, int DailyMinutes, PatchType PatchType, DateOnly StartDate, DateOnly? EndDate);

public record PendingChangeDto(DateOnly SentDate, bool Acknowledged, PatchingRegime? Regime, string By, string? Message);

public record DayReportDto(DateOnly Day, HardDayReason Reason, string? Note, bool BonusArmed);

public record SessionDto(Guid Id, DateOnly Day, DateTimeOffset StartedAt, int Minutes, string? Activity);

// ---------- clinician (web) ----------

/// <summary>One row of the clinician's list. Also the payload of the ChildUpdated SignalR event.</summary>
public record ChildSummaryDto(
    Guid Id,
    string FirstName,
    string LastName,
    int AgeYears,
    AmblyopiaCause Cause,
    ChildStatus Status,
    IReadOnlyList<FlagDto> Flags,
    TreatmentPhase Phase,
    PatchingRegime? Regime,
    ConsolidationFilter? Filter,
    int? WindowAdherencePercent,
    int? Adherence28Percent,
    DateOnly? LastSessionDay,
    ControlDto? NextControl);

public record ChildDetailDto(
    ChildSummaryDto Summary,
    Eye AmblyopicEye,
    bool WearsGlasses,
    string GuardianName,
    string GuardianRelation,
    string LeadClinicianName,
    DateOnly FirstVisitDate,
    int? LangScore,
    string? TnoResult,
    GameTier? GameTier,
    PrescriptionDto? CurrentPrescription,
    IReadOnlyList<PrescriptionDto> EarlierPrescriptions,
    PendingChangeDto? PendingChange,
    IReadOnlyList<ControlDto> Controls,
    IReadOnlyList<AcuityDto> Acuity,
    IReadOnlyList<DailyMinutesDto> Last28Days,
    IReadOnlyList<DayReportDto> DayReports,
    IReadOnlyList<NoteDto> Notes);

public record DailyMinutesDto(DateOnly Day, int LoggedMinutes, int PrescribedMinutes);

public record NoteDto(DateTimeOffset WrittenAt, string Author, string Text);

/// <summary>SME (Q17): accepted from orthoptists and ophthalmologists alike.</summary>
public record ChangeRegimeRequest(PatchingRegime Regime, string? MessageToFamily);

/// <summary>SME: AcuityTenths or NotMeasurable must be supplied for the amblyopic eye. Binocular fields apply to the first visit.</summary>
public record RecordVisitRequest(VisitKind Kind, int? AcuityTenths, bool NotMeasurable, AcuityTest Test, int? LangScore, string? TnoResult);

public record StartConsolidationRequest(ConsolidationFilter Filter);

public record AddNoteRequest(string Text);

public record InviteFamilyRequest(string ChildFirstName, DateOnly DateOfBirth, Eye AmblyopicEye, AmblyopiaCause Cause);

public record InviteDto(string Code, DateTimeOffset ExpiresAt);

public record ClinicianAlertDto(Guid ChildId, string ChildFirstName, FlagCode Flag, DateTimeOffset SentAt);

// ---------- guardian (mobile) ----------

/// <summary>Everything the parent app's Today, Rewards, Progress and Care screens need. Never contains acuity.</summary>
public record ParentTodayDto(
    Guid ChildId,
    string FirstName,
    TreatmentPhase Phase,
    Eye EyeToCover,
    PrescriptionDto? Prescription,
    ConsolidationFilter? Filter,
    int LoggedMinutesToday,
    bool GoalMetToday,
    IReadOnlyList<SessionDto> SessionsToday,
    int? WindowAdherencePercent,
    int? Adherence28Percent,
    int StreakDays,
    IReadOnlyList<DailyMinutesDto> Last28Days,
    IReadOnlyList<ControlDto> Controls,
    PendingChangeDto? PendingChange,
    RewardsDto Rewards,
    string LeadClinicianName);

public record RewardsDto(string Treat, IReadOnlyList<string> Stickers, bool OpenedToday, bool BonusArmedToday);

/// <summary>Sessions captured by the timer, possibly offline. Ids are generated on the phone; duplicates are ignored.</summary>
public record SyncSessionsRequest(IReadOnlyList<TimerSessionInput> Sessions);

public record TimerSessionInput(Guid Id, DateTimeOffset StartedAt, DateTimeOffset StoppedAt, string? Activity);

public record ReportHardDayRequest(HardDayReason Reason, string? Note);

/// <summary>SME (Q4): SkinTips is filled for a skin report; BonusArmed is true for a refusal.</summary>
public record HardDayResponse(IReadOnlyList<string> SkinTips, bool BonusArmed);

public record GiftResponse(IReadOnlyList<string> NewStickers, string Treat);

// ---------- errors ----------

/// <summary>Body of an HTTP 422, carried in ProblemDetails extensions.</summary>
public record RuleViolationDto(RuleViolation Code, string Message);
