// src/api/Lynxi.Api/Features/ChildFiles.cs
// Loads what the rules need about a child and turns it into the response records. Adherence, flags, status and control
// states are computed here on every read by Lynxi.Domain; none of them is stored.
using Lynxi.Api.Common;
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lynxi.Api.Features;

/// <summary>The stored facts about one child's treatment. Acuity is empty when loaded for a parent: the database would refuse the read.</summary>
public sealed record ChildFile(
    Child Child,
    TreatmentCourse Course,
    IReadOnlyList<Prescription> Prescriptions,
    Consolidation? Consolidation,
    IReadOnlyList<Visit> Visits,
    IReadOnlyList<AcuityMeasurement> Acuity,
    IReadOnlyList<PatchSession> Sessions,
    IReadOnlyList<DayReport> DayReports,
    FamilyInstruction? Instruction)
{
    public Prescription? Current => Prescriptions.LastOrDefault(p => p.EndDate is null);

    public IEnumerable<Prescription> Earlier => Prescriptions.Where(p => p.EndDate is not null);

    /// <summary>The facts in the shape the domain rules take.</summary>
    public TreatmentSnapshot Snapshot { get; } = new()
    {
        FirstVisitDate = Course.FirstVisitDate,
        AmblyopicEye = Child.AmblyopicEye,
        Current = Prescriptions.LastOrDefault(p => p.EndDate is null) is { } c ? new PrescriptionPeriod(c.Regime, c.StartDate) : null,
        Earlier = Prescriptions.Where(p => p.EndDate is not null).Select(p => new PrescriptionPeriod(p.Regime, p.StartDate, p.EndDate)).ToList(),
        Consolidation = Consolidation is null ? null : new ConsolidationStart(Consolidation.Filter, Consolidation.StartDate),
        CompletedDate = Course.CompletedDate,
        Sessions = Sessions.Select(s => new LoggedSession(s.Day, s.Minutes)).ToList(),
        DayReports = DayReports.Select(r => new HardDay(r.Day, r.Reason)).ToList(),
        Pending = Instruction is null ? null : new PendingInstruction(Instruction.SentDay, Instruction.ReadAt is not null),
        Visits = Visits.Select(v => new RecordedVisit(v.Kind, v.VisitDate)).ToList(),
        Acuity = Acuity.Join(Visits, a => a.VisitId, v => v.Id, (a, v) => new AcuityReading(v.VisitDate, a.Eye, a.Tenths)).ToList(),
    };
}

public sealed class ChildFiles(LynxiDbContext db, CurrentUser user)
{
    /// <summary>Loads one child, or null when it does not exist or is not visible to the signed-in person.</summary>
    public async Task<ChildFile?> FindAsync(Guid childId, CancellationToken ct) => (await LoadAsync(childId, ct)).SingleOrDefault();

    /// <summary>Loads every child the signed-in person may see, or just one. Each query is limited by row-level security.</summary>
    public async Task<IReadOnlyList<ChildFile>> LoadAsync(Guid? childId, CancellationToken ct)
    {
        IQueryable<T> Of<T>(System.Linq.Expressions.Expression<Func<T, bool>> one) where T : class =>
            childId is null ? db.Set<T>().AsNoTracking() : db.Set<T>().AsNoTracking().Where(one);

        var children = await Of<Child>(x => x.Id == childId).ToListAsync(ct);
        if (children.Count == 0) return [];
        var courses = await Of<TreatmentCourse>(x => x.ChildId == childId).ToDictionaryAsync(x => x.ChildId, ct);
        var prescriptions = (await Of<Prescription>(x => x.ChildId == childId).OrderBy(x => x.StartDate).ToListAsync(ct)).ToLookup(x => x.ChildId);
        var consolidations = await Of<Consolidation>(x => x.ChildId == childId).ToDictionaryAsync(x => x.ChildId, ct);
        var visits = (await Of<Visit>(x => x.ChildId == childId).OrderBy(x => x.VisitDate).ToListAsync(ct)).ToLookup(x => x.ChildId);
        var acuity = user.Kind == UserKind.Clinician
            ? (await Of<AcuityMeasurement>(x => x.ChildId == childId).ToListAsync(ct)).ToLookup(x => x.ChildId)
            : Enumerable.Empty<AcuityMeasurement>().ToLookup(x => x.ChildId);
        var sessions = (await Of<PatchSession>(x => x.ChildId == childId).OrderBy(x => x.StartedAt).ToListAsync(ct)).ToLookup(x => x.ChildId);
        var reports = (await Of<DayReport>(x => x.ChildId == childId).OrderBy(x => x.Day).ToListAsync(ct)).ToLookup(x => x.ChildId);
        var instructions = (await Of<FamilyInstruction>(x => x.ChildId == childId).OrderBy(x => x.SentAt).ToListAsync(ct)).ToLookup(x => x.ChildId);

        return children
            .Where(c => courses.ContainsKey(c.Id))
            .Select(c => new ChildFile(c, courses[c.Id], prescriptions[c.Id].ToList(), consolidations.GetValueOrDefault(c.Id),
                visits[c.Id].ToList(), acuity[c.Id].ToList(), sessions[c.Id].ToList(), reports[c.Id].ToList(), instructions[c.Id].LastOrDefault()))
            .ToList();
    }
}

/// <summary>Builds response records from a child file. Pure: no database, no clock but the day it is given.</summary>
public static class ChildViews
{
    public static FlagDto ToDto(this Flag f) => new(f.Code, f.Severity, f.Days, f.Percent, f.Minutes, f.Day, f.Control);

    public static PrescriptionDto ToDto(this Prescription p) => new(p.Regime, Regimes.DailyMinutes(p.Regime), p.PatchType, p.StartDate, p.EndDate, p.Note);

    public static InstructionDto ToDto(this FamilyInstruction i, IReadOnlyDictionary<Guid, string> clinicians) =>
        new(i.Kind, i.SentDay, i.ReadAt is not null, i.ReadAt, i.Regime, i.Filter, clinicians.GetValueOrDefault(i.ClinicianId, ""), i.Message);

    public static IReadOnlyList<DailyMinutesDto> Last28Days(TreatmentSnapshot p, DateOnly today) =>
        Enumerable.Range(0, 28).Select(i => today.AddDays(i - 27))
            .Select(day => new DailyMinutesDto(day, Adherence.LoggedMinutes(p, day), Adherence.PrescribedMinutes(p, day))).ToList();

    private static ControlDto Control(ChildFile file, ControlStatus c)
    {
        var visit = c.Visit is null ? null : file.Visits.LastOrDefault(v => v.Kind == c.Kind);
        var acuity = visit is null ? null : file.Acuity.FirstOrDefault(a => a.VisitId == visit.Id && a.Eye == file.Child.AmblyopicEye);
        return new ControlDto(c.Kind, c.DueDate, c.State, c.Visit?.Day, acuity?.Tenths, acuity is { Tenths: null });
    }

    public static ChildSummaryDto Summary(ChildFile file, DateOnly today, IReadOnlyDictionary<Guid, string> clinicians)
    {
        var p = file.Snapshot;
        var phase = Treatment.Phase(p);
        var next = Controls.Next(p, today);
        return new ChildSummaryDto(
            file.Child.Id, file.Child.FirstName, file.Child.LastName, Days.AgeYears(file.Child.DateOfBirth, today), file.Child.Cause,
            Status.For(p, today), Flags.For(p, today).Select(ToDto).ToList(), phase,
            phase == TreatmentPhase.Patching ? p.Current?.Regime : null, file.Consolidation?.Filter,
            Adherence.WindowPercent(p, today), Adherence.WindowPercent(p, today, 28), Adherence.LastLogDay(p),
            next is null ? null : Control(file, next), file.Child.LeadClinicianId, clinicians.GetValueOrDefault(file.Child.LeadClinicianId, ""));
    }

    /// <summary>Assumption: "late" is two or more calendar days after the day patched. A phone offline overnight is ordinary.</summary>
    public const int LateSyncDays = 2;

    private static IReadOnlyList<LateSyncDto> LateSynced(ChildFile file, DateOnly today, TimeZoneInfo zone) =>
        file.Sessions.Where(s => s.Day > today.AddDays(-28))
            .Select(s => (s.Day, s.Minutes, Synced: PracticeClock.DayOf(s.SyncedAt, zone)))
            .Where(s => Days.Between(s.Day, s.Synced) >= LateSyncDays)
            .GroupBy(s => (s.Day, s.Synced)).OrderBy(g => g.Key.Day)
            .Select(g => new LateSyncDto(g.Key.Day, g.Sum(s => s.Minutes), g.Key.Synced)).ToList();

    public static ChildDetailDto Detail(ChildFile file, DateOnly today, TimeZoneInfo zone, IReadOnlyDictionary<Guid, string> clinicians,
        (string Name, string Relation)? guardian, BinocularTest? binocular, IEnumerable<ClinicalNote> notes, IEnumerable<AuditEntry> history)
    {
        var p = file.Snapshot;
        VisitDto Visit(Visit v)
        {
            var acuity = file.Acuity.FirstOrDefault(a => a.VisitId == v.Id && a.Eye == file.Child.AmblyopicEye);
            return new VisitDto(v.Kind, v.VisitDate, clinicians.GetValueOrDefault(v.ClinicianId, ""), acuity?.Tenths, acuity is { Tenths: null }, acuity?.Test);
        }

        var dates = file.Visits.ToDictionary(v => v.Id, v => v.VisitDate);
        return new ChildDetailDto(
            Summary(file, today, clinicians), today, file.Child.DateOfBirth, file.Child.AmblyopicEye, file.Child.WearsGlasses,
            guardian?.Name, guardian?.Relation, file.Course.FirstVisitDate, binocular?.LangScore, binocular?.TnoResult,
            file.Current?.ToDto(), file.Earlier.Select(ToDto).ToList(), file.Instruction?.ToDto(clinicians),
            file.Consolidation is { } c ? new ConsolidationDto(c.Filter, c.StartDate) : null, file.Course.CompletedDate,
            Controls.Schedule(p, today).Select(s => Control(file, s)).ToList(), file.Visits.Select(Visit).ToList(),
            file.Acuity.OrderBy(a => dates[a.VisitId]).Select(a => new AcuityDto(dates[a.VisitId], a.Eye, a.Tenths, a.Test)).ToList(),
            Last28Days(p, today), Adherence.Streak(p, today), LateSynced(file, today, zone),
            file.DayReports.OrderByDescending(r => r.Day).Select(r => new DayReportDto(r.Day, r.Reason, r.Note, r.BonusArmed)).ToList(),
            notes.OrderByDescending(n => n.WrittenAt).Select(n => new NoteDto(n.WrittenAt, clinicians.GetValueOrDefault(n.ClinicianId, ""), n.Text)).ToList(),
            history.OrderByDescending(h => h.OccurredAt).Select(h => new FileEventDto(h.OccurredAt, h.Actor, h.Action, h.Data)).ToList());
    }

    public static ParentTodayDto ParentToday(ChildFile file, DateOnly today, TimeZoneInfo zone, IReadOnlyDictionary<Guid, string> clinicians, string practiceName,
        string treat, IReadOnlyList<StickerAward> stickers, Reminder? reminder)
    {
        var p = file.Snapshot;
        var eyeToCover = file.Child.AmblyopicEye == Eye.Left ? Eye.Right : Eye.Left; // the patch goes on the good eye
        return new ParentTodayDto(
            file.Child.Id, file.Child.FirstName, today, zone.Id, Treatment.Phase(p), eyeToCover, file.Current?.ToDto(),
            file.Consolidation is { } c ? new ConsolidationDto(c.Filter, c.StartDate) : null,
            Adherence.PrescribedMinutes(p, today), Adherence.LoggedMinutes(p, today), Adherence.GoalMet(p, today),
            file.Sessions.Where(s => s.Day == today).Select(s => new SessionDto(s.Id, s.Day, s.StartedAt, s.Minutes, s.Activity)).ToList(),
            Adherence.WindowPercent(p, today), Adherence.WindowPercent(p, today, 28), Adherence.Streak(p, today), Last28Days(p, today),
            Controls.Schedule(p, today).Select(s => new ParentControlDto(s.Kind, s.DueDate, s.State, s.Visit?.Day)).ToList(),
            file.Instruction?.ToDto(clinicians),
            new RewardsDto(treat, stickers.OrderBy(s => s.Day).ThenBy(s => s.IsBonus).Select(s => s.Sticker).ToList(),
                stickers.Any(s => s.Day == today), file.DayReports.Any(r => r.Day == today && r.BonusArmed)),
            reminder is null ? null : new ReminderDto(reminder.Enabled, reminder.AtTime),
            clinicians.GetValueOrDefault(file.Child.LeadClinicianId, ""), practiceName);
    }
}
