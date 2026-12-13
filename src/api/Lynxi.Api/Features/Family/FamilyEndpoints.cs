// src/api/Lynxi.Api/Features/Family/FamilyEndpoints.cs
// What the parent app calls. A parent reaches only children they hold a care link for (the database enforces it), never sees
// acuity or a clinician's note, and cannot change the plan: they record time with the timer, report a hard day and confirm reading.
using FluentValidation;
using Lynxi.Api.Common;
using Lynxi.Api.Features.Clinic;
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Demo;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lynxi.Api.Features.Family;

/// <summary>One run of the timer, possibly recorded offline. The id is made on the phone; sending a run twice changes nothing.</summary>
public record TimerSessionInput(Guid Id, DateTimeOffset StartedAt, DateTimeOffset StoppedAt, string? Activity);

public record SyncSessionsRequest(IReadOnlyList<TimerSessionInput> Sessions);

/// <summary>A run that was not saved and why. The phone drops it from its queue: sending it again would be refused again.</summary>
public record RefusedSession(Guid Id, RuleViolation Reason);

public record SyncSessionsResponse(ParentTodayDto Today, IReadOnlyList<RefusedSession> Refused);

public record ReportHardDayRequest(HardDayReason Reason, string? Note);

/// <summary>SME (Q4): the three tips for a skin report, in order; BonusArmed is true for a refusal.</summary>
public record HardDayResponse(IReadOnlyList<SkinTip> SkinTips, bool BonusArmed);

public record GiftResponse(IReadOnlyList<string> NewStickers, string Treat);

public record SetTreatRequest(string Treat);

public record SetReminderRequest(bool Enabled, TimeOnly AtTime);

public record RegisterDeviceRequest(string Token, string Platform, string Language);

public record RedeemInviteRequest(string Code, string Name, string Relation);

public record RedeemInviteResponse(Guid ChildId);

public sealed class SyncSessionsValidator : AbstractValidator<SyncSessionsRequest>
{
    public SyncSessionsValidator()
    {
        RuleFor(x => x.Sessions).NotNull().Must(s => s.Count is > 0 and <= 200).WithMessage("Send between 1 and 200 sessions.");
        RuleForEach(x => x.Sessions).ChildRules(s =>
        {
            s.RuleFor(x => x.Id).NotEmpty();
            s.RuleFor(x => x.StoppedAt).GreaterThan(x => x.StartedAt);
            s.RuleFor(x => x.Activity).MaximumLength(60);
        });
    }
}

public sealed class ReportHardDayValidator : AbstractValidator<ReportHardDayRequest>
{
    public ReportHardDayValidator()
    {
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class SetTreatValidator : AbstractValidator<SetTreatRequest>
{
    public SetTreatValidator() => RuleFor(x => x.Treat).NotEmpty().MaximumLength(80);
}

public sealed class RegisterDeviceValidator : AbstractValidator<RegisterDeviceRequest>
{
    public RegisterDeviceValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Platform).Must(p => p is "ios" or "android").WithMessage("Platform is ios or android.");
        RuleFor(x => x.Language).Must(l => l is "fr" or "en").WithMessage("Language is fr or en.");
    }
}

public sealed class RedeemInviteValidator : AbstractValidator<RedeemInviteRequest>
{
    public RedeemInviteValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Relation).NotEmpty().MaximumLength(40);
    }
}

public static class FamilyEndpoints
{
    /// <summary>How far a phone's clock may run ahead of the server's before a session is refused.</summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(5);

    public const string RedeemLimit = "redeem";

    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/invites/redeem", Redeem).RequireAuthorization(p => p.RequireAuthenticatedUser().RequireClaim("roles", "Parent")).Validate<RedeemInviteRequest>().CanRefuse().RequireRateLimiting(RedeemLimit).WithName("RedeemInvite");

        var parent = api.MapGroup("").RequireAuthorization(Policies.Parent);
        parent.MapGet("/me/child", MyChild).WithName("GetMyChild");
        parent.MapPost("/me/devices", RegisterDevice).Validate<RegisterDeviceRequest>().WithName("RegisterDevice");
        parent.MapPost("/children/{id:guid}/sessions", SyncSessions).Validate<SyncSessionsRequest>().WithName("SyncSessions");
        parent.MapDelete("/children/{id:guid}/sessions/{sessionId:guid}", DeleteSession).CanRefuse().WithName("DeleteSession");
        parent.MapPost("/children/{id:guid}/day-reports", ReportHardDay).Validate<ReportHardDayRequest>().WithName("ReportHardDay");
        parent.MapPost("/children/{id:guid}/gift", OpenGift).CanRefuse().WithName("OpenGift");
        parent.MapPost("/children/{id:guid}/instructions/current/acknowledge", Acknowledge).WithName("AcknowledgeInstruction");
        parent.MapPut("/children/{id:guid}/treat", SetTreat).Validate<SetTreatRequest>().WithName("SetTreat");
        parent.MapPut("/children/{id:guid}/reminder", SetReminder).WithName("SetReminder");
    }

    /// <summary>Links the signed-in person to a child with the one-time code the clinic gave them.</summary>
    private static async Task<Ok<RedeemInviteResponse>> Redeem(RedeemInviteRequest request, LynxiDbContext db, CurrentUser user, PracticeClock clock, CancellationToken ct)
    {
        var child = await db.RedeemInviteAsync(Actions.HashCode(request.Code), user.Login, request.Name.Trim(), request.Relation.Trim(), clock.Now, ct);
        return child is { } id ? TypedResults.Ok(new RedeemInviteResponse(id)) : throw new RuleException(RuleViolation.InviteNotValid);
    }

    /// <summary>Decision: one child per guardian in this version; with several links, the first by name is shown.</summary>
    private static async Task<Results<Ok<ParentTodayDto>, NotFound>> MyChild(LynxiDbContext db, Readers readers, CancellationToken ct)
    {
        var id = await db.Children.OrderBy(c => c.FirstName).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
        return id is { } child && await readers.ParentTodayAsync(child, ct) is { } today ? TypedResults.Ok(today) : TypedResults.NotFound();
    }

    private static async Task<NoContent> RegisterDevice(RegisterDeviceRequest request, LynxiDbContext db, CurrentUser user, PracticeClock clock, CancellationToken ct)
    {
        await db.ReleaseDeviceAsync(request.Token, ct); // the phone follows whoever is signed in on it now
        db.Devices.Add(new Device { Id = Guid.NewGuid(), PracticeId = user.PracticeId, GuardianId = user.Id, Token = request.Token, Platform = request.Platform, Language = request.Language, RegisteredAt = clock.Now });
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// M2: saves timer runs. Each is cut at the practice's midnight and capped at 24 hours (ADR 0005). A run is refused, alone, when it ends in the
    /// future, starts before the first visit, falls on a day with nothing prescribed, overlaps time already recorded, or takes a day past 24 hours.
    /// The other runs of the same request are saved, so one bad run never blocks the phone's queue. Sending a run twice changes nothing.
    /// </summary>
    private static async Task<Results<Ok<SyncSessionsResponse>, NotFound>> SyncSessions(Guid id, SyncSessionsRequest request, LynxiDbContext db, ChildFiles files, CurrentUser user, PracticeClock clock, Readers readers, Dashboard dashboard, CancellationToken ct)
    {
        if (await files.FindAsync(id, ct) is not { } file) return TypedResults.NotFound();
        var now = clock.Now;
        var known = file.Sessions.Select(s => s.Id).ToHashSet();
        var taken = file.Sessions.Select(s => (s.Day, From: s.StartedAt, To: s.StartedAt.AddMinutes(s.Minutes))).ToList();
        var rows = new List<PatchSession>();
        var refused = new List<RefusedSession>();

        foreach (var input in request.Sessions.DistinctBy(s => s.Id))
        {
            var parts = TimerSessions.Split(input.Id, input.StartedAt, input.StoppedAt, user.Zone);
            if (parts.All(p => known.Contains(p.Id))) continue; // already saved
            RuleViolation? Check()
            {
                if (input.StoppedAt > now + ClockTolerance || parts.Any(p => p.Day < file.Course.FirstVisitDate)) return RuleViolation.SessionOutOfRange;
                if (parts.Any(p => Adherence.PrescribedMinutes(file.Snapshot, p.Day) == 0)) return RuleViolation.NotInPatchingPhase;
                // Whole-minute rounding can make back-to-back runs touch by a minute; more than that is the same time counted twice.
                if (parts.Any(p => taken.Any(t => p.StartedAt < t.To.AddMinutes(-1) && t.From < p.StartedAt.AddMinutes(p.Minutes - 1)))) return RuleViolation.SessionOverlaps;
                if (parts.Any(p => taken.Where(t => t.Day == p.Day).Sum(t => (int)(t.To - t.From).TotalMinutes) + p.Minutes > DomainRules.MaxSessionMinutes)) return RuleViolation.SessionTooLong;
                return null;
            }

            if (Check() is { } reason)
            {
                refused.Add(new RefusedSession(input.Id, reason));
                continue;
            }
            foreach (var part in parts.Where(p => !known.Contains(p.Id)))
            {
                taken.Add((part.Day, part.StartedAt, part.StartedAt.AddMinutes(part.Minutes)));
                rows.Add(new PatchSession { Id = part.Id, PracticeId = user.PracticeId, ChildId = id, Day = part.Day, StartedAt = part.StartedAt.ToUniversalTime(), Minutes = part.Minutes, Activity = string.IsNullOrWhiteSpace(input.Activity) ? null : input.Activity.Trim(), SyncedAt = now });
            }
        }

        db.PatchSessions.AddRange(rows);
        await db.SaveChangesAsync(ct);
        if (rows.Count > 0) dashboard.ChildUpdated(id);
        return TypedResults.Ok(new SyncSessionsResponse((await readers.ParentTodayAsync(id, ct))!, refused));
    }

    /// <summary>M2: removes a session saved today by mistake. Earlier days cannot be changed.</summary>
    private static async Task<Results<NoContent, NotFound>> DeleteSession(Guid id, Guid sessionId, LynxiDbContext db, PracticeClock clock, Dashboard dashboard, CancellationToken ct)
    {
        if (await db.PatchSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.ChildId == id, ct) is not { } session) return TypedResults.NotFound();
        if (session.Day != clock.Today) throw new RuleException(RuleViolation.SessionNotToday);
        db.PatchSessions.Remove(session);
        await db.SaveChangesAsync(ct);
        dashboard.ChildUpdated(id);
        return TypedResults.NoContent();
    }

    /// <summary>M4: a hard day. Skin gives the three tips; a refusal arms the brave bonus for today's gift.</summary>
    private static async Task<Results<Ok<HardDayResponse>, NotFound>> ReportHardDay(Guid id, ReportHardDayRequest request, LynxiDbContext db, CurrentUser user, PracticeClock clock, Dashboard dashboard, CancellationToken ct)
    {
        if (!await db.Children.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();
        var bonus = request.Reason == HardDayReason.Refused;
        db.DayReports.Add(new DayReport { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, Day = clock.Today, Reason = request.Reason, Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), BonusArmed = bonus });
        await db.SaveChangesAsync(ct);
        dashboard.ChildUpdated(id);
        return TypedResults.Ok(new HardDayResponse(request.Reason == HardDayReason.Skin ? Enum.GetValues<SkinTip>() : [], bonus));
    }

    /// <summary>M5: opens once a day, only when today's time is done. One sticker, two with the brave bonus.</summary>
    private static async Task<Results<Ok<GiftResponse>, NotFound>> OpenGift(Guid id, LynxiDbContext db, ChildFiles files, CurrentUser user, PracticeClock clock, CancellationToken ct)
    {
        if (await files.FindAsync(id, ct) is not { } file) return TypedResults.NotFound();
        var today = clock.Today;
        var days = await db.StickerAwards.Where(s => s.ChildId == id).Select(s => s.Day).ToListAsync(ct);
        if (!Adherence.GoalMet(file.Snapshot, today) || days.Contains(today)) throw new RuleException(RuleViolation.GiftNotAvailable);
        var bonus = file.DayReports.Any(r => r.Day == today && r.BonusArmed);
        var won = Enumerable.Range(0, bonus ? 2 : 1).Select(i => DemoSeed.Stickers[(days.Count + i) % DemoSeed.Stickers.Count]).ToList();
        db.StickerAwards.AddRange(won.Select((sticker, i) => new StickerAward { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, Day = today, Sticker = sticker, IsBonus = i > 0 }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { throw new RuleException(RuleViolation.GiftNotAvailable); } // two taps at once: the second finds it open
        var treat = await db.RewardSettings.Where(r => r.ChildId == id).Select(r => r.Treat).FirstOrDefaultAsync(ct) ?? "";
        return TypedResults.Ok(new GiftResponse(won, treat));
    }

    /// <summary>M7: "I have read this". The clinician then sees "Seen by the family". Calling it twice changes nothing.</summary>
    private static async Task<Results<NoContent, NotFound>> Acknowledge(Guid id, LynxiDbContext db, CurrentUser user, PracticeClock clock, Dashboard dashboard, CancellationToken ct)
    {
        if (await db.FamilyInstructions.Where(i => i.ChildId == id).OrderByDescending(i => i.SentAt).FirstOrDefaultAsync(ct) is not { } instruction) return TypedResults.NotFound();
        if (instruction.ReadAt is null)
        {
            (instruction.ReadAt, instruction.ReadByGuardianId) = (clock.Now, user.Id);
            await db.SaveChangesAsync(ct);
            dashboard.ChildUpdated(id);
        }
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> SetTreat(Guid id, SetTreatRequest request, LynxiDbContext db, CurrentUser user, CancellationToken ct)
    {
        if (!await db.Children.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();
        if (await db.RewardSettings.FirstOrDefaultAsync(r => r.ChildId == id, ct) is { } settings) settings.Treat = request.Treat.Trim();
        else db.RewardSettings.Add(new RewardSettings { ChildId = id, PracticeId = user.PracticeId, Treat = request.Treat.Trim() });
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Stores the parent's choice so it follows them to a new phone. The reminder itself is a local notification on the phone.</summary>
    private static async Task<Results<NoContent, NotFound>> SetReminder(Guid id, SetReminderRequest request, LynxiDbContext db, CurrentUser user, CancellationToken ct)
    {
        if (!await db.Children.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();
        if (await db.Reminders.FirstOrDefaultAsync(r => r.ChildId == id && r.GuardianId == user.Id, ct) is { } reminder)
            (reminder.Enabled, reminder.AtTime) = (request.Enabled, request.AtTime);
        else
            db.Reminders.Add(new Reminder { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, GuardianId = user.Id, Enabled = request.Enabled, AtTime = request.AtTime });
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
