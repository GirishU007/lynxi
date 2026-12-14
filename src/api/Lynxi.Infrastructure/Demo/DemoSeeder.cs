// src/api/Lynxi.Infrastructure/Demo/DemoSeeder.cs
// Writes the fictional demo practice (DemoSeed) into the database. Run as the owner by "--seed", by the tests and,
// from Phase 6, by the demo's reset action. Every person here is made up. It empties every table first.
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lynxi.Infrastructure.Demo;

public static class DemoSeeder
{
    public const string TimeZone = "Europe/Paris";
    public const string LoginDomain = "@lynxi.example";
    public const string AdminLogin = "admin" + LoginDomain;

    public static readonly Guid PracticeId = Id("practice");

    /// <summary>A stable id for a seed key such as "p-lea" or "c-vasseur", so tests and the demo script can name a row.</summary>
    public static Guid Id(string key) => new(MD5.HashData(Encoding.UTF8.GetBytes("lynxi-demo:" + key)));

    /// <summary>"Élodie Fournier" becomes "elodie.fournier@lynxi.example"; a leading "Dr " is dropped. Matches infra/scripts/New-DemoUsers.ps1.</summary>
    public static string LoginFor(string name)
    {
        var plain = string.Concat(name.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        if (plain.StartsWith("Dr ", StringComparison.Ordinal)) plain = plain[3..];
        return plain.ToLowerInvariant().Replace(' ', '.') + LoginDomain;
    }

    /// <summary>True when the database holds no practice yet.</summary>
    public static async Task<bool> IsEmptyAsync(LynxiDbContext db, CancellationToken ct = default) =>
        !await db.Practices.IgnoreQueryFilters().AnyAsync(ct);

    /// <summary>Empties every table, then writes the demo practice as it stands on the given day. Must run on the owner's connection.</summary>
    public static async Task ResetAsync(LynxiDbContext db, DateOnly today, DateTimeOffset now, CancellationToken ct = default)
    {
        var tables = db.Model.GetEntityTypes().Select(e => e.GetTableName()!).Distinct().Order();
#pragma warning disable EF1002, EF1003 // table names come from the model, not from input
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE " + string.Join(", ", tables), ct);
#pragma warning restore EF1002, EF1003
        db.ChangeTracker.Clear();
        Add(db, DemoSeed.Build(today), now);
        await db.SaveChangesAsync(ct);
    }

    private static void Add(LynxiDbContext db, DemoData data, DateTimeOffset now)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
        DateTimeOffset At(DateOnly day, int minuteOfDay)
        {
            var local = day.ToDateTime(TimeOnly.MinValue).AddMinutes(minuteOfDay);
            return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
        }

        var practice = PracticeId;
        db.Practices.Add(new Practice { Id = practice, Name = data.PracticeName, City = data.PracticeCity, TimeZone = TimeZone });
        foreach (var c in data.Clinicians)
            db.Clinicians.Add(new Clinician { Id = Id(c.Key), PracticeId = practice, Name = c.Name, Role = c.Role, Login = LoginFor(c.Name) });
        db.Clinicians.Add(new Clinician { Id = Id("c-admin"), PracticeId = practice, Name = "Practice Admin", Role = ClinicianRole.PracticeAdmin, Login = AdminLogin });

        foreach (var c in data.Children)
        {
            Guid child = Id(c.Key), guardian = Id(c.Key + ":guardian"), course = Id(c.Key + ":course"), lead = Id(c.ClinicianKey);
            void Audit(string action, DateOnly day, string clinicianKey, object details) => db.AuditEntries.Add(new AuditEntry
            {
                Id = Guid.NewGuid(),
                PracticeId = practice,
                ChildId = child,
                Action = action,
                OccurredAt = At(day, 12 * 60),
                Actor = LoginFor(data.Clinicians.Single(x => x.Key == clinicianKey).Name),
                Data = System.Text.Json.JsonSerializer.Serialize(details),
            });

            db.Children.Add(new Child
            {
                Id = child,
                PracticeId = practice,
                LeadClinicianId = lead,
                FirstName = c.FirstName,
                LastName = c.LastName,
                DateOfBirth = c.DateOfBirth,
                AmblyopicEye = c.AmblyopicEye,
                Cause = c.Cause,
                WearsGlasses = c.WearsGlasses,
            });
            db.Guardians.Add(new Guardian { Id = guardian, PracticeId = practice, Name = c.GuardianName, Login = LoginFor(c.GuardianName) });
            db.CareLinks.Add(new CareLink { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, GuardianId = guardian, Relation = c.GuardianRelation });
            db.TreatmentCourses.Add(new TreatmentCourse
            {
                Id = course,
                PracticeId = practice,
                ChildId = child,
                FirstVisitDate = c.FirstVisitDate,
                Phase = c.Consolidation is null ? TreatmentPhase.Patching : TreatmentPhase.Consolidation,
            });

            var periods = c.Earlier.Append(c.Current).ToList();
            foreach (var (period, index) in periods.Select((p, i) => (p, i)))
            {
                db.Prescriptions.Add(new Prescription
                {
                    Id = Guid.NewGuid(),
                    PracticeId = practice,
                    ChildId = child,
                    CourseId = course,
                    ClinicianId = lead,
                    Regime = period.Regime,
                    PatchType = c.PatchType,
                    StartDate = period.StartDate,
                    EndDate = period.EndDate,
                    Note = c.PrescriptionNote is { Length: > 0 } note ? note : null,
                });
                if (index > 0) Audit("RegimeChanged", period.StartDate, c.ClinicianKey, new { from = periods[index - 1].Regime.ToString(), to = period.Regime.ToString() });
            }

            var visits = new List<Visit>();
            foreach (var v in c.Visits)
            {
                var visit = new Visit { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, CourseId = course, ClinicianId = Id(v.ClinicianKey), Kind = v.Kind, VisitDate = v.Day };
                visits.Add(visit);
                db.Visits.Add(visit);
                if (v.Kind == VisitKind.First) Audit("FirstVisit", v.Day, v.ClinicianKey, new { regime = periods[0].Regime.ToString() });
                else Audit("ControlRecorded", v.Day, v.ClinicianKey, new { kind = v.Kind.ToString() });
            }
            var first = visits.Single(v => v.Kind == VisitKind.First);
            db.BinocularTests.Add(new BinocularTest { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = first.Id, LangScore = c.LangScore, TnoResult = c.TnoResult });
            foreach (var a in c.Acuity)
            {
                var visit = visits.Where(v => v.VisitDate <= a.Day).OrderBy(v => v.VisitDate).Last(); // the visit of that day
                db.AcuityMeasurements.Add(new AcuityMeasurement { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = visit.Id, Eye = a.Eye, Tenths = a.Tenths, Test = a.Test });
            }

            if (c.Consolidation is { } cons)
            {
                db.Consolidations.Add(new Consolidation { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, CourseId = course, ClinicianId = Id(cons.ClinicianKey), Filter = cons.Filter, StartDate = cons.StartDay });
                Audit("ConsolidationStarted", cons.StartDay, cons.ClinicianKey, new { filter = cons.Filter.ToString() });
            }
            if (c.Pending is { } pending)
            {
                db.FamilyInstructions.Add(new FamilyInstruction
                {
                    Id = Guid.NewGuid(),
                    PracticeId = practice,
                    ChildId = child,
                    ClinicianId = Id(pending.ClinicianKey),
                    Kind = pending.Regime is null ? InstructionKind.ConsolidationStart : InstructionKind.RegimeChange,
                    Regime = pending.Regime,
                    Filter = pending.Regime is null ? c.Consolidation?.Filter : null,
                    Message = pending.Regime is null || pending.Message.Length == 0 ? null : pending.Message, // the consolidation sentence is worded by the apps
                    SentDay = pending.SentDay,
                    SentAt = At(pending.SentDay, 12 * 60),
                    ReadAt = pending.Acknowledged ? At(pending.SentDay, 18 * 60) : null,
                    ReadByGuardianId = pending.Acknowledged ? guardian : null,
                });
            }

            foreach (var s in c.Sessions)
                db.PatchSessions.Add(new PatchSession { Id = Id(s.Key), PracticeId = practice, ChildId = child, Day = s.Day, StartedAt = At(s.Day, s.StartMinute), Minutes = s.Minutes, Activity = s.Activity, SyncedAt = At(s.Day, s.StartMinute + s.Minutes) });
            foreach (var r in c.DayReports)
                db.DayReports.Add(new DayReport { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, Day = r.Day, Reason = r.Reason, Note = r.Note.Length > 0 ? r.Note : null, BonusArmed = r.Reason == HardDayReason.Refused });
            foreach (var n in c.Notes)
                db.ClinicalNotes.Add(new ClinicalNote { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, ClinicianId = Id(n.ClinicianKey), WrittenAt = At(n.Day, 12 * 60), Text = n.Text });

            // One sticker a day on the days before today, so today's gift is still to open.
            foreach (var (sticker, index) in c.Stickers.Select((s, i) => (s, i)))
                db.StickerAwards.Add(new StickerAward { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, Day = data.Today.AddDays(index - c.Stickers.Count), Sticker = sticker });
            db.RewardSettings.Add(new RewardSettings { ChildId = child, PracticeId = practice, Treat = c.Treat });
            db.Reminders.Add(new Reminder { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, GuardianId = guardian, Enabled = c.ReminderEnabled, AtTime = c.ReminderTime });

            // The bell starts with one alert for each child who already needs attention.
            foreach (var flag in Flags.For(c.ToSnapshot(), data.Today).Where(f => f.Severity == FlagSeverity.High))
                db.ClinicianAlerts.Add(new ClinicianAlert { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, ClinicianId = lead, Flag = flag.Code, RaisedAt = now });
        }
    }
}
