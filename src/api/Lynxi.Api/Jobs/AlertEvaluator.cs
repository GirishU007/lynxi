// src/api/Lynxi.Api/Jobs/AlertEvaluator.cs
// SME (Q16): the clinician is alerted when a child comes to need attention. Runs every hour for every practice (Hangfire).
// Flags themselves are never stored; this job only records that the lead clinician was alerted, once per run of days
// on which the flag showed (Lynxi.Domain.Alerts). It acts as staff of each practice in turn, so row-level security still applies.
using Lynxi.Api.Common;
using Lynxi.Api.Features;
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Lynxi.Api.Jobs;

public sealed class AlertEvaluator(IServiceScopeFactory scopes, TimeProvider time, IHubContext<DashboardHub, IDashboardClient> hub, ILogger<AlertEvaluator> logger)
{
    public const string JobId = "evaluate-alerts";
    public const string Actor = "system:alerts";

    /// <summary>Evaluates every practice. Returns the number of alerts raised.</summary>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        IReadOnlyList<PracticeRef> practices;
        await using (var scope = scopes.CreateAsyncScope())
            practices = await scope.ServiceProvider.GetRequiredService<LynxiDbContext>().PracticesAsync(ct);

        var raised = 0;
        foreach (var practice in practices)
        {
            try { raised += await RunAsync(practice, ct); }
            catch (Exception e) when (e is not OperationCanceledException) { logger.LogError(e, "Alert evaluation failed for practice {Practice}; the others continue.", practice.Id); }
        }
        if (raised > 0) logger.LogInformation("Raised {Count} clinician alert(s).", raised);
        return raised;
    }

    private async Task<int> RunAsync(PracticeRef practice, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().ActAsStaff(practice.Id, Actor, prescriber: false);
        var db = services.GetRequiredService<LynxiDbContext>();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(practice.TimeZone);
        var now = time.GetUtcNow();
        var today = PracticeClock.DayOf(now, zone);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var files = await services.GetRequiredService<ChildFiles>().LoadAsync(null, ct);
        var since = now.AddDays(-30);
        var recent = await db.ClinicianAlerts.AsNoTracking().Where(a => a.RaisedAt >= since).ToListAsync(ct);
        var alerts = new List<ClinicianAlert>();
        foreach (var file in files)
        {
            foreach (var flag in Flags.For(file.Snapshot, today).Where(f => f.Severity == FlagSeverity.High))
            {
                var start = Alerts.EpisodeStart(file.Snapshot, today, flag.Code)!.Value;
                if (recent.Any(a => a.ChildId == file.Child.Id && a.Flag == flag.Code && PracticeClock.DayOf(a.RaisedAt, zone) >= start)) continue;
                alerts.Add(new ClinicianAlert { Id = Guid.NewGuid(), PracticeId = practice.Id, ChildId = file.Child.Id, ClinicianId = file.Child.LeadClinicianId, Flag = flag.Code, RaisedAt = now });
            }
        }
        db.ClinicianAlerts.AddRange(alerts);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        foreach (var alert in alerts)
            await hub.Clients.Group(DashboardHub.Group(practice.Id)).AlertRaised(alert.Id, alert.ChildId, alert.ClinicianId);
        return alerts.Count;
    }
}
