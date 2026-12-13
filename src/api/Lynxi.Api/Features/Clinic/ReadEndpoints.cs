// src/api/Lynxi.Api/Features/Clinic/ReadEndpoints.cs
// What the clinician dashboard reads: the list (W1), a child's page (W2), the practice's clinicians and the alert bell (A1).
using System.Globalization;
using System.Text;
using Lynxi.Api.Common;
using Lynxi.Domain;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Lynxi.Api.Features.Clinic;

public record ClinicianDto(Guid Id, string Name, ClinicianRole Role);

public record AlertDto(Guid Id, Guid ChildId, string ChildFirstName, string ChildLastName, FlagCode Flag, DateTimeOffset RaisedAt, DateTimeOffset? ReadAt);

public static class ReadEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/children", List).RequireAuthorization(Policies.Staff).WithName("ListChildren");
        api.MapGet("/children/{id:guid}", Get).RequireAuthorization(Policies.Staff).WithName("GetChild");
        api.MapGet("/clinicians", Clinicians).RequireAuthorization(Policies.Staff).WithName("ListClinicians");
        api.MapGet("/alerts", Alerts).RequireAuthorization(Policies.Staff).WithName("ListAlerts");
        api.MapPost("/alerts/{id:guid}/read", MarkRead).RequireAuthorization(Policies.Staff).WithName("MarkAlertRead");
    }

    /// <summary>W1: needs attention first, then the lowest 5-day adherence. The three filters combine.</summary>
    private static async Task<Ok<List<ChildSummaryDto>>> List(ChildStatus? status, Guid? clinicianId, string? q, ChildFiles files, Readers readers, PracticeClock clock, CancellationToken ct)
    {
        var names = await readers.ClinicianNamesAsync(ct);
        var today = clock.Today;
        var needle = Plain(q);
        var rows = (await files.LoadAsync(null, ct))
            .Select(f => ChildViews.Summary(f, today, names))
            .Where(c => status is null || c.Status == status)
            .Where(c => clinicianId is null || c.LeadClinicianId == clinicianId)
            .Where(c => needle.Length == 0 || Plain(c.FirstName + " " + c.LastName).Contains(needle, StringComparison.Ordinal))
            .OrderBy(c => c.Status).ThenBy(c => c.WindowAdherencePercent ?? int.MaxValue).ThenBy(c => c.LastName, StringComparer.Ordinal)
            .ToList();
        return TypedResults.Ok(rows);
    }

    private static async Task<Results<Ok<ChildDetailDto>, NotFound>> Get(Guid id, Readers readers, CancellationToken ct) =>
        await readers.DetailAsync(id, ct) is { } detail ? TypedResults.Ok(detail) : TypedResults.NotFound();

    private static async Task<Ok<List<ClinicianDto>>> Clinicians(LynxiDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Clinicians.AsNoTracking().OrderBy(c => c.Name).Select(c => new ClinicianDto(c.Id, c.Name, c.Role)).ToListAsync(ct));

    /// <summary>The bell: a prescriber sees alerts for the children they lead, the practice admin sees all. Latest 50.</summary>
    private static async Task<Ok<List<AlertDto>>> Alerts(LynxiDbContext db, CurrentUser user, CancellationToken ct)
    {
        var alerts = db.ClinicianAlerts.AsNoTracking();
        if (user.IsPrescriber) alerts = alerts.Where(a => a.ClinicianId == user.Id);
        return TypedResults.Ok(await alerts.OrderByDescending(a => a.RaisedAt).Take(50)
            .Join(db.Children, a => a.ChildId, c => c.Id, (a, c) => new AlertDto(a.Id, a.ChildId, c.FirstName, c.LastName, a.Flag, a.RaisedAt, a.ReadAt))
            .ToListAsync(ct));
    }

    /// <summary>Only the people who see an alert in their bell can mark it read.</summary>
    private static async Task<Results<NoContent, NotFound>> MarkRead(Guid id, LynxiDbContext db, CurrentUser user, PracticeClock clock, CancellationToken ct)
    {
        if (await db.ClinicianAlerts.FirstOrDefaultAsync(a => a.Id == id && (!user.IsPrescriber || a.ClinicianId == user.Id), ct) is not { } alert) return TypedResults.NotFound();
        alert.ReadAt ??= clock.Now;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Lower case without accents, so "lea" finds "Léa".</summary>
    private static string Plain(string? text) => string.Concat((text ?? "").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
