// src/api/Lynxi.Api/Features/Readers.cs
// The two full views, each used as the answer of several endpoints: the clinician's page for a child and the parent's "today".
using System.Text.Json;
using Lynxi.Api.Common;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lynxi.Api.Features;

public sealed class Readers(LynxiDbContext db, ChildFiles files, CurrentUser user, PracticeClock clock)
{
    public Task<Dictionary<Guid, string>> ClinicianNamesAsync(CancellationToken ct) =>
        db.Clinicians.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, ct);

    /// <summary>The clinician's page for a child. Null when the child is not in the clinician's practice.</summary>
    public async Task<ChildDetailDto?> DetailAsync(Guid childId, CancellationToken ct)
    {
        if (await files.FindAsync(childId, ct) is not { } file) return null;
        var guardian = await db.CareLinks.AsNoTracking().Where(l => l.ChildId == childId)
            .Join(db.Guardians, l => l.GuardianId, g => g.Id, (l, g) => new { g.Name, l.Relation }).FirstOrDefaultAsync(ct);
        var firstVisit = file.Visits.FirstOrDefault(v => v.Kind == Domain.VisitKind.First);
        var binocular = firstVisit is null ? null : await db.BinocularTests.AsNoTracking().FirstOrDefaultAsync(b => b.VisitId == firstVisit.Id, ct);
        var notes = await db.ClinicalNotes.AsNoTracking().Where(n => n.ChildId == childId).ToListAsync(ct);
        var history = await db.AuditEntries.AsNoTracking().Where(a => a.ChildId == childId).ToListAsync(ct);
        // The audit line keeps the sign-in name; the page shows the person's name. These rows are untracked copies, so nothing is written back.
        var people = await db.Clinicians.AsNoTracking().ToDictionaryAsync(c => c.Login, c => c.Name, ct);
        foreach (var line in history) line.Actor = people.GetValueOrDefault(line.Actor, line.Actor);
        return ChildViews.Detail(file, clock.Today, user.Zone, await ClinicianNamesAsync(ct), guardian is null ? null : (guardian.Name, guardian.Relation), binocular, notes, history);
    }

    /// <summary>The parent's view of a child they care for. Null when they hold no care link for it.</summary>
    public async Task<ParentTodayDto?> ParentTodayAsync(Guid childId, CancellationToken ct)
    {
        if (await files.FindAsync(childId, ct) is not { } file) return null;
        var treat = await db.RewardSettings.AsNoTracking().Where(r => r.ChildId == childId).Select(r => r.Treat).FirstOrDefaultAsync(ct) ?? "";
        var stickers = await db.StickerAwards.AsNoTracking().Where(s => s.ChildId == childId).ToListAsync(ct);
        var reminder = await db.Reminders.AsNoTracking().FirstOrDefaultAsync(r => r.ChildId == childId && r.GuardianId == user.Id, ct);
        return ChildViews.ParentToday(file, clock.Today, user.Zone, await ClinicianNamesAsync(ct), user.PracticeName, treat, stickers, reminder);
    }

    /// <summary>Adds a line to the append-only audit table. Details are codes and ids, never free text or results.</summary>
    public void Audit(Guid childId, string action, object? details = null) => db.AuditEntries.Add(new AuditEntry
    {
        Id = Guid.NewGuid(),
        PracticeId = user.PracticeId,
        ChildId = childId,
        Actor = user.Login,
        Action = action,
        OccurredAt = clock.Now,
        Data = JsonSerializer.Serialize(details ?? new { }),
    });
}
