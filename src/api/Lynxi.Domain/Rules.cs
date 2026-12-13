// src/api/Lynxi.Domain/Rules.cs
// The business rules, ported function by function from reference/prototype/app/src/core/domain.js.
// Pure functions over a TreatmentSnapshot: no clock, no storage, no network. The numbers must match the prototype exactly.
namespace Lynxi.Domain;

public static class Adherence
{
    /// <summary>Minutes prescribed for a day. Zero outside the patching phase (before the first prescription, or from the start of consolidation).</summary>
    public static int PrescribedMinutes(TreatmentSnapshot p, DateOnly day)
    {
        if (p.Consolidation is not null && day >= p.Consolidation.StartDay) return 0;
        if (p.Current is not null && day >= p.Current.StartDate) return Regimes.DailyMinutes(p.Current.Regime);
        for (var i = p.Earlier.Count - 1; i >= 0; i--)
        {
            var h = p.Earlier[i];
            if (day >= h.StartDate && h.EndDate is { } end && day < end) return Regimes.DailyMinutes(h.Regime);
        }
        return 0;
    }

    /// <summary>Minutes recorded for a day across all sessions. SME (Q1): split sessions count in full.</summary>
    public static int LoggedMinutes(TreatmentSnapshot p, DateOnly day)
    {
        var total = 0;
        foreach (var s in p.Sessions) if (s.Day == day) total += s.Minutes;
        return total;
    }

    /// <summary>Day adherence as a whole percentage, capped at 100 (Assumption, Q10). Null when nothing is prescribed.</summary>
    public static int? DayPercent(TreatmentSnapshot p, DateOnly day)
    {
        var rx = PrescribedMinutes(p, day);
        if (rx == 0) return null;
        return Rounding.HalfUp((double)Math.Min(LoggedMinutes(p, day), rx) / rx * 100);
    }

    /// <summary>True when the day's recorded time reaches the prescribed time. This is also when the timer alarm fires (SME Q15).</summary>
    public static bool GoalMet(TreatmentSnapshot p, DateOnly day)
    {
        var rx = PrescribedMinutes(p, day);
        return rx > 0 && LoggedMinutes(p, day) >= rx;
    }

    /// <summary>
    /// Adherence over the last n completed days, today excluded. Each day is capped at its prescribed minutes,
    /// so one long day cannot hide a missed day. Null when nothing was prescribed in the window.
    /// </summary>
    public static int? WindowPercent(TreatmentSnapshot p, DateOnly today, int days)
    {
        int logged = 0, rx = 0;
        for (var i = 1; i <= days; i++)
        {
            var day = today.AddDays(-i);
            var prescribed = PrescribedMinutes(p, day);
            rx += prescribed;
            logged += Math.Min(LoggedMinutes(p, day), prescribed);
        }
        return rx > 0 ? Rounding.HalfUp((double)logged / rx * 100) : null;
    }

    /// <summary>Adherence over the clinical window (SME Q14: 5 days).</summary>
    public static int? WindowPercent(TreatmentSnapshot p, DateOnly today) => WindowPercent(p, today, DomainRules.AdherenceWindowDays);

    /// <summary>Consecutive goal-met days ending yesterday, plus today if today's goal is already met.</summary>
    public static int Streak(TreatmentSnapshot p, DateOnly today)
    {
        var n = GoalMet(p, today) ? 1 : 0;
        for (var i = 1; i < 400; i++)
        {
            if (GoalMet(p, today.AddDays(-i))) n++;
            else break;
        }
        return n;
    }

    /// <summary>The most recent day with a session, or null.</summary>
    public static DateOnly? LastLogDay(TreatmentSnapshot p)
    {
        DateOnly? last = null;
        foreach (var s in p.Sessions) if (last is null || s.Day > last) last = s.Day;
        return last;
    }
}

/// <summary>One planned control: when it is due, the visit that recorded it if any, and where it stands today.</summary>
public sealed record ControlStatus(VisitKind Kind, DateOnly DueDate, RecordedVisit? Visit, ControlState State);

public static class Controls
{
    /// <summary>
    /// The four planned controls with their due dates and states. A control is Done when a visit is recorded for it,
    /// Overdue from 7 days late (SME N18), Due from 3 days before its date until then, otherwise Upcoming.
    /// </summary>
    public static IReadOnlyList<ControlStatus> Schedule(TreatmentSnapshot p, DateOnly today) =>
        DomainRules.ControlOffsets.Select(c =>
        {
            var due = p.FirstVisitDate.AddDays(c.Days);
            var done = p.Visits.LastOrDefault(v => v.Kind == c.Kind);
            var late = Days.Between(due, today);
            var state = done is not null ? ControlState.Done
                : late >= DomainRules.ControlOverdueDays ? ControlState.Overdue
                : late >= -DomainRules.ControlDueMarginDays ? ControlState.Due
                : ControlState.Upcoming;
            return new ControlStatus(c.Kind, due, done, state);
        }).ToList();

    /// <summary>The next control not yet recorded, or null when all four are done.</summary>
    public static ControlStatus? Next(TreatmentSnapshot p, DateOnly today) => Schedule(p, today).FirstOrDefault(c => c.Visit is null);
}

public static class GameTiers
{
    /// <summary>Game tier from the earliest acuity of the amblyopic eye, or null if it is not in tenths. Not shown anywhere in this build.</summary>
    public static GameTier? For(TreatmentSnapshot p)
    {
        AcuityReading? baseline = null;
        foreach (var a in p.Acuity)
            if (a.Eye == p.AmblyopicEye && (baseline is null || a.Day < baseline.Day)) baseline = a;
        return baseline?.Tenths is { } tenths ? DomainRules.TierForTenths(tenths) : null;
    }
}

/// <summary>
/// A reason for the clinician to look at a child. It carries the code and the numbers; each app words the sentence in its own language.
/// Days: silent days (NoLogs). Percent: window adherence (LowAdherence). Minutes: time past the alarm (OverTime).
/// Day: the day concerned (OverTime, Skin) or the due date (ControlOverdue). Control: which control (ControlOverdue).
/// </summary>
public sealed record Flag(FlagCode Code, FlagSeverity Severity, int? Days = null, int? Percent = null, int? Minutes = null, DateOnly? Day = null, VisitKind? Control = null);

public static class Flags
{
    /// <summary>Flags a clinician should see, in the prototype's order.</summary>
    public static IReadOnlyList<Flag> For(TreatmentSnapshot p, DateOnly today)
    {
        var flags = new List<Flag>();
        var phase = Treatment.Phase(p);
        if (phase == TreatmentPhase.Patching)
        {
            var daysOnRx = Days.Between(p.FirstVisitDate, today);
            var last = Adherence.LastLogDay(p);
            var silent = last is { } l ? Days.Between(l, today) - 1 : daysOnRx;
            if (daysOnRx >= DomainRules.NoLogDays && silent >= DomainRules.NoLogDays)
                flags.Add(new Flag(FlagCode.NoLogs, FlagSeverity.High, Days: silent));

            var adherence = Adherence.WindowPercent(p, today);
            if (adherence is { } a && daysOnRx >= DomainRules.AdherenceWindowDays && a < DomainRules.LowAdherencePercent && flags.Count == 0)
                flags.Add(new Flag(FlagCode.LowAdherence, FlagSeverity.High, Days: DomainRules.AdherenceWindowDays, Percent: a));

            for (var i = 1; i <= DomainRules.AdherenceWindowDays; i++)
            {
                var day = today.AddDays(-i);
                var prescribed = Adherence.PrescribedMinutes(p, day);
                var logged = Adherence.LoggedMinutes(p, day);
                if (prescribed > 0 && logged >= prescribed + DomainRules.OverTimeMinutes)
                {
                    flags.Add(new Flag(FlagCode.OverTime, FlagSeverity.Medium, Minutes: logged - prescribed, Day: day));
                    break;
                }
            }

            if (p.Pending is { Acknowledged: false } pending && Days.Between(pending.SentDay, today) >= DomainRules.UnacknowledgedDays)
                flags.Add(new Flag(FlagCode.Unacknowledged, FlagSeverity.Medium));
        }

        for (var i = p.DayReports.Count - 1; i >= 0; i--)
        {
            var report = p.DayReports[i];
            if (report.Reason == HardDayReason.Skin && Days.Between(report.Day, today) < DomainRules.SkinFlagDays)
            {
                flags.Add(new Flag(FlagCode.Skin, FlagSeverity.Medium, Day: report.Day));
                break;
            }
        }

        if (phase != TreatmentPhase.Completed)
        {
            foreach (var control in Controls.Schedule(p, today))
            {
                if (control.Visit is null && Days.Between(control.DueDate, today) >= DomainRules.ControlOverdueDays)
                {
                    flags.Add(new Flag(FlagCode.ControlOverdue, FlagSeverity.Medium, Day: control.DueDate, Control: control.Kind));
                    break;
                }
            }
        }
        return flags;
    }
}

public static class Status
{
    /// <summary>Status for the clinician's list. First match wins, in the order of the functional specifications, section 2.5.</summary>
    public static ChildStatus For(TreatmentSnapshot p, DateOnly today)
    {
        var phase = Treatment.Phase(p);
        if (phase == TreatmentPhase.Completed) return ChildStatus.Completed;
        var flags = Flags.For(p, today);
        if (flags.Any(f => f.Severity == FlagSeverity.High)) return ChildStatus.Attention;
        if (phase == TreatmentPhase.Consolidation) return flags.Count > 0 ? ChildStatus.Watch : ChildStatus.Consolidation;
        if (flags.Count > 0) return ChildStatus.Watch;
        if (Days.Between(p.FirstVisitDate, today) < DomainRules.AdherenceWindowDays) return ChildStatus.New;
        if (Adherence.WindowPercent(p, today) is { } a && a < DomainRules.OnTrackPercent) return ChildStatus.Watch;
        return ChildStatus.OnTrack;
    }
}

public static class Treatment
{
    /// <summary>Treatment phase: patching, consolidation or completed.</summary>
    public static TreatmentPhase Phase(TreatmentSnapshot p) =>
        p.CompletedDate is not null ? TreatmentPhase.Completed
        : p.Consolidation is not null ? TreatmentPhase.Consolidation
        : TreatmentPhase.Patching;

    /// <summary>Checks a timer session before saving: a whole number of minutes above zero, at most 24 hours. Returns the violation or null.</summary>
    public static RuleViolation? ValidateSession(double minutes)
    {
        if (!(minutes > 0) || Math.Round(minutes) != minutes) return RuleViolation.InvalidSessionMinutes;
        if (minutes > DomainRules.MaxSessionMinutes) return RuleViolation.SessionTooLong;
        return null;
    }

    /// <summary>Checks a regime change: one of the four regimes, during patching, different from the current one. Returns the violation or null.</summary>
    public static RuleViolation? ValidateRegimeChange(TreatmentSnapshot p, PatchingRegime regime)
    {
        if (!Enum.IsDefined(regime)) return RuleViolation.UnknownRegime;
        if (Phase(p) != TreatmentPhase.Patching) return RuleViolation.NotInPatchingPhase;
        if (p.Current?.Regime == regime) return RuleViolation.SameRegime;
        return null;
    }

    /// <summary>Checks the move to consolidation: from patching only, with a Ryser or Press-On filter. Returns the violation or null.</summary>
    public static RuleViolation? ValidateConsolidation(TreatmentSnapshot p, ConsolidationFilter filter)
    {
        if (Phase(p) != TreatmentPhase.Patching) return RuleViolation.NotInPatchingPhase;
        if (!Enum.IsDefined(filter)) return RuleViolation.UnknownFilter;
        return null;
    }

    /// <summary>Checks the end of treatment. SME: only from consolidation, and only once a final control is recorded. Returns the violation or null.</summary>
    public static RuleViolation? ValidateCompletion(TreatmentSnapshot p)
    {
        if (Phase(p) != TreatmentPhase.Consolidation) return RuleViolation.NotInConsolidationPhase;
        return p.Visits.Any(v => v.Kind == VisitKind.Final) ? null : RuleViolation.FinalControlMissing;
    }
}
