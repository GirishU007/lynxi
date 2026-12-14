// src/api/Lynxi.Api/Features/Contracts.cs
// Response records shared by several endpoints. They grew out of reference/backend-contracts/Dtos.cs with three changes (ADR 0007):
// codes and numbers instead of sentences, a parent-side set with no acuity anywhere in it, and no game tier (not shown in this build).
// Each request record lives beside its endpoint.
using Lynxi.Domain;

namespace Lynxi.Api.Features;

/// <summary>A reason for the clinician to look at a child. The apps word the sentence from the code and the numbers.</summary>
public record FlagDto(FlagCode Code, FlagSeverity Severity, int? Days, int? Percent, int? Minutes, DateOnly? Day, VisitKind? Control);

/// <summary>ClinicianComment is the short practical line the clinician writes for the family with the prescription, for example when to change the patch.</summary>
public record PrescriptionDto(PatchingRegime Regime, int DailyMinutes, PatchType PatchType, DateOnly StartDate, DateOnly? EndDate, string? ClinicianComment);

/// <summary>The latest message the family is asked to confirm: a regime change or the start of consolidation.</summary>
public record InstructionDto(InstructionKind Kind, DateOnly SentDay, bool Acknowledged, DateTimeOffset? ReadAt, PatchingRegime? Regime, ConsolidationFilter? Filter, string ClinicianName, string? Message);

public record ConsolidationDto(ConsolidationFilter Filter, DateOnly StartDate);

public record DailyMinutesDto(DateOnly Day, int LoggedMinutes, int PrescribedMinutes);

public record DayReportDto(DateOnly Day, HardDayReason Reason, string? Note, bool BonusArmed);

// ---------- clinician ----------

/// <summary>A planned control with its state. Acuity is that of the amblyopic eye at the visit; null with NotMeasurable true when it could not be measured.</summary>
public record ControlDto(VisitKind Kind, DateOnly DueDate, ControlState State, DateOnly? VisitDate, int? AcuityTenths, bool NotMeasurable);

public record VisitDto(VisitKind Kind, DateOnly Date, string ClinicianName, int? AcuityTenths, bool NotMeasurable, AcuityTest? Test);

public record AcuityDto(DateOnly Date, Eye Eye, int? Tenths, AcuityTest Test);

public record NoteDto(DateTimeOffset WrittenAt, string Author, string Text);

/// <summary>One line of the file's history, from the audit table: who did what, when. Data holds codes and ids only.</summary>
public record FileEventDto(DateTimeOffset At, string Actor, string Action, string Data);

/// <summary>One row of the clinician's list.</summary>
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
    ControlDto? NextControl,
    Guid LeadClinicianId,
    string LeadClinicianName);

/// <summary>Decision (13 Dec 2026): time the family sent in two or more days after the day it is for, so the clinician can weigh it.</summary>
public record LateSyncDto(DateOnly Day, int Minutes, DateOnly SyncedDay);

public record ChildDetailDto(
    ChildSummaryDto Summary,
    DateOnly Today,
    DateOnly DateOfBirth,
    Eye AmblyopicEye,
    bool WearsGlasses,
    string? GuardianName,
    string? GuardianRelation,
    DateOnly FirstVisitDate,
    int? LangScore,
    string? TnoResult,
    PrescriptionDto? CurrentPrescription,
    IReadOnlyList<PrescriptionDto> EarlierPrescriptions,
    InstructionDto? Instruction,
    ConsolidationDto? Consolidation,
    DateOnly? CompletedDate,
    IReadOnlyList<ControlDto> Controls,
    IReadOnlyList<VisitDto> Visits,
    IReadOnlyList<AcuityDto> Acuity,
    IReadOnlyList<DailyMinutesDto> Last28Days,
    int StreakDays,
    IReadOnlyList<LateSyncDto> LateSynced,
    IReadOnlyList<DayReportDto> DayReports,
    IReadOnlyList<NoteDto> Notes,
    IReadOnlyList<FileEventDto> History);

// ---------- parent: nothing below may carry acuity or a test result (rule 4); a test reads the OpenAPI document to check ----------

public record ParentControlDto(VisitKind Kind, DateOnly DueDate, ControlState State, DateOnly? VisitDate);

public record SessionDto(Guid Id, DateOnly Day, DateTimeOffset StartedAt, int Minutes, string? Activity);

public record RewardsDto(string Treat, IReadOnlyList<string> Stickers, bool OpenedToday, bool BonusArmedToday);

public record ReminderDto(bool Enabled, TimeOnly AtTime);

/// <summary>Everything the parent app's Today, Rewards, Progress and Care screens need.</summary>
public record ParentTodayDto(
    Guid ChildId,
    string FirstName,
    DateOnly Today,
    /// <summary>The practice's IANA time zone, for example "Europe/Paris": the phone needs it to agree with the server on which day a minute belongs to.</summary>
    string TimeZone,
    TreatmentPhase Phase,
    Eye EyeToCover,
    PrescriptionDto? Prescription,
    ConsolidationDto? Consolidation,
    int DailyMinutes,
    int LoggedMinutesToday,
    bool GoalMetToday,
    IReadOnlyList<SessionDto> SessionsToday,
    int? WindowAdherencePercent,
    int? Adherence28Percent,
    int StreakDays,
    IReadOnlyList<DailyMinutesDto> Last28Days,
    IReadOnlyList<ParentControlDto> Controls,
    InstructionDto? Instruction,
    RewardsDto Rewards,
    ReminderDto? Reminder,
    string LeadClinicianName,
    string PracticeName);
