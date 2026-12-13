// src/api/Lynxi.Api/Features/Clinic/Actions.cs
// What a clinician changes. Only an orthoptist or ophthalmologist may call these (rule 3, SME Q17); the database refuses anyone else
// a second time. Each change is checked by Lynxi.Domain, written with an audit line, and answered with the child's refreshed page.
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using Lynxi.Api.Common;
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Lynxi.Api.Features.Clinic;

/// <summary>The first visit: the child, the baseline results and the first regime. SME: acuity of the amblyopic eye, or "not measurable", is required.</summary>
public record CreateChildRequest(
    string FirstName, string LastName, DateOnly DateOfBirth, Eye AmblyopicEye, AmblyopiaCause Cause, bool WearsGlasses, Guid? LeadClinicianId,
    PatchingRegime Regime, PatchType PatchType, string? PrescriptionNote,
    int? AcuityTenths, bool NotMeasurable, AcuityTest Test, int? FellowEyeTenths, int? LangScore, string? TnoResult);

/// <summary>The code is shown once, here. Only its hash is stored.</summary>
public record InviteDto(string Code, DateTimeOffset ExpiresAt);

public record ChildCreatedDto(ChildDetailDto Child, InviteDto Invite);

public record ChangeRegimeRequest(PatchingRegime Regime, string? MessageToFamily);

/// <summary>SME: AcuityTenths (1 to 10) or NotMeasurable must be given for the amblyopic eye.</summary>
public record RecordVisitRequest(VisitKind Kind, int? AcuityTenths, bool NotMeasurable, AcuityTest Test);

public record StartConsolidationRequest(ConsolidationFilter Filter);

public record AddNoteRequest(string Text);

public sealed class CreateChildValidator : AbstractValidator<CreateChildRequest>
{
    public CreateChildValidator(TimeProvider time)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.DateOfBirth).Must(d => d < DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime) && d.Year >= time.GetUtcNow().Year - 18).WithMessage("The date of birth must be in the last 18 years.");
        RuleFor(x => x.AmblyopicEye).IsInEnum();
        RuleFor(x => x.Cause).IsInEnum();
        RuleFor(x => x.Regime).IsInEnum();
        RuleFor(x => x.PatchType).IsInEnum();
        RuleFor(x => x.Test).IsInEnum();
        RuleFor(x => x.PrescriptionNote).MaximumLength(500);
        RuleFor(x => x.AcuityTenths).InclusiveBetween(1, 10).Null().When(x => x.NotMeasurable, ApplyConditionTo.CurrentValidator);
        RuleFor(x => x.FellowEyeTenths).InclusiveBetween(1, 10);
        RuleFor(x => x.LangScore).InclusiveBetween(0, 3);
        RuleFor(x => x.TnoResult).MaximumLength(40);
    }
}

public sealed class ChangeRegimeValidator : AbstractValidator<ChangeRegimeRequest>
{
    public ChangeRegimeValidator() => RuleFor(x => x.MessageToFamily).MaximumLength(500);
}

public sealed class RecordVisitValidator : AbstractValidator<RecordVisitRequest>
{
    public RecordVisitValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Test).IsInEnum();
        RuleFor(x => x.AcuityTenths).InclusiveBetween(1, 10).Null().When(x => x.NotMeasurable, ApplyConditionTo.CurrentValidator);
    }
}

public sealed class StartConsolidationValidator : AbstractValidator<StartConsolidationRequest>
{
    public StartConsolidationValidator() => RuleFor(x => x.Filter).IsInEnum();
}

public sealed class AddNoteValidator : AbstractValidator<AddNoteRequest>
{
    public AddNoteValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
}

public static class Actions
{
    public const int InviteDays = 14;

    public static void Map(RouteGroupBuilder api)
    {
        var rx = api.MapGroup("/children").RequireAuthorization(Policies.Prescriber);
        rx.MapPost("", Create).Validate<CreateChildRequest>().CanRefuse().WithName("CreateChild");
        rx.MapPost("/{id:guid}/prescriptions", ChangeRegime).Validate<ChangeRegimeRequest>().CanRefuse().WithName("ChangeRegime");
        rx.MapPost("/{id:guid}/visits", RecordVisit).Validate<RecordVisitRequest>().CanRefuse().WithName("RecordVisit");
        rx.MapPost("/{id:guid}/consolidation", StartConsolidation).Validate<StartConsolidationRequest>().CanRefuse().WithName("StartConsolidation");
        rx.MapPost("/{id:guid}/complete", Complete).CanRefuse().WithName("CompleteTreatment");
        rx.MapPost("/{id:guid}/notes", AddNote).Validate<AddNoteRequest>().WithName("AddNote");
        rx.MapPost("/{id:guid}/invite", NewInvite).WithName("NewInvite");
    }

    /// <summary>Hash of an invitation code as stored. Codes are compared without regard to case or surrounding spaces.</summary>
    public static string HashCode(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant())));

    private static (Invite Row, InviteDto Dto) Invite(Guid practiceId, Guid childId, DateTimeOffset now)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0, O, 1 or I: read aloud over a desk
        var code = RandomNumberGenerator.GetString(alphabet, 8);
        var expires = now.AddDays(InviteDays);
        return (new Invite { Id = Guid.NewGuid(), PracticeId = practiceId, ChildId = childId, CodeHash = HashCode(code), ExpiresAt = expires }, new InviteDto(code, expires));
    }

    private static async Task<Results<Created<ChildCreatedDto>, ProblemHttpResult>> Create(CreateChildRequest request, LynxiDbContext db, CurrentUser user, PracticeClock clock, Readers readers, Dashboard dashboard, CancellationToken ct)
    {
        if (request.AcuityTenths is null && !request.NotMeasurable) throw new RuleException(RuleViolation.AcuityRequired);
        var lead = request.LeadClinicianId ?? user.Id;
        if (!await db.Clinicians.AnyAsync(c => c.Id == lead && c.Role != ClinicianRole.PracticeAdmin, ct))
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The lead clinician must be an orthoptist or ophthalmologist of this practice.");

        Guid practice = user.PracticeId, child = Guid.NewGuid(), course = Guid.NewGuid(), visit = Guid.NewGuid();
        var today = clock.Today;
        db.Children.Add(new Child
        {
            Id = child,
            PracticeId = practice,
            LeadClinicianId = lead,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            DateOfBirth = request.DateOfBirth,
            AmblyopicEye = request.AmblyopicEye,
            Cause = request.Cause,
            WearsGlasses = request.WearsGlasses,
        });
        db.TreatmentCourses.Add(new TreatmentCourse { Id = course, PracticeId = practice, ChildId = child, FirstVisitDate = today });
        db.Prescriptions.Add(new Prescription { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, CourseId = course, ClinicianId = user.Id, Regime = request.Regime, PatchType = request.PatchType, StartDate = today, Note = request.PrescriptionNote });
        db.Visits.Add(new Visit { Id = visit, PracticeId = practice, ChildId = child, CourseId = course, ClinicianId = user.Id, Kind = VisitKind.First, VisitDate = today });
        db.AcuityMeasurements.Add(new AcuityMeasurement { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = visit, Eye = request.AmblyopicEye, Tenths = request.AcuityTenths, Test = request.Test });
        if (request.FellowEyeTenths is { } fellow)
            db.AcuityMeasurements.Add(new AcuityMeasurement { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = visit, Eye = request.AmblyopicEye == Eye.Left ? Eye.Right : Eye.Left, Tenths = fellow, Test = request.Test });
        db.BinocularTests.Add(new BinocularTest { Id = Guid.NewGuid(), PracticeId = practice, ChildId = child, VisitId = visit, LangScore = request.LangScore, TnoResult = request.TnoResult });
        db.RewardSettings.Add(new RewardSettings { ChildId = child, PracticeId = practice, Treat = "" });
        var invite = Invite(practice, child, clock.Now);
        db.Invites.Add(invite.Row);
        readers.Audit(child, "FirstVisit", new { regime = request.Regime.ToString() });
        await db.SaveChangesAsync(ct);

        dashboard.ChildUpdated(child);
        return TypedResults.Created($"/api/children/{child}", new ChildCreatedDto((await readers.DetailAsync(child, ct))!, invite.Dto));
    }

    /// <summary>W3: closes the current prescription today, opens the new one today, and sends the family an instruction to confirm.</summary>
    private static async Task<Results<Ok<ChildDetailDto>, NotFound>> ChangeRegime(Guid id, ChangeRegimeRequest request, LynxiDbContext db, ChildFiles files, CurrentUser user, PracticeClock clock, Readers readers, Notifier notifier, CancellationToken ct)
    {
        if (await files.FindAsync(id, ct) is not { } file) return TypedResults.NotFound();
        RuleException.ThrowIf(Treatment.ValidateRegimeChange(file.Snapshot, request.Regime));
        var today = clock.Today;
        var old = await db.Prescriptions.SingleAsync(p => p.Id == file.Current!.Id, ct);
        old.EndDate = today;
        db.Prescriptions.Add(new Prescription { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, CourseId = file.Course.Id, ClinicianId = user.Id, Regime = request.Regime, PatchType = old.PatchType, StartDate = today, Note = old.Note });
        db.FamilyInstructions.Add(new FamilyInstruction
        {
            Id = Guid.NewGuid(),
            PracticeId = user.PracticeId,
            ChildId = id,
            ClinicianId = user.Id,
            Kind = InstructionKind.RegimeChange,
            Regime = request.Regime,
            Message = string.IsNullOrWhiteSpace(request.MessageToFamily) ? null : request.MessageToFamily.Trim(),
            SentDay = today,
            SentAt = clock.Now,
        });
        readers.Audit(id, "RegimeChanged", new { from = old.Regime.ToString(), to = request.Regime.ToString() });
        await db.SaveChangesAsync(ct);
        await notifier.InstructionSentAsync(id, ct);
        return TypedResults.Ok((await readers.DetailAsync(id, ct))!);
    }

    /// <summary>W4: a control, or the final control, with the acuity of the amblyopic eye. Each kind can be recorded once.</summary>
    private static async Task<Results<Ok<ChildDetailDto>, NotFound>> RecordVisit(Guid id, RecordVisitRequest request, LynxiDbContext db, ChildFiles files, CurrentUser user, PracticeClock clock, Readers readers, Dashboard dashboard, CancellationToken ct)
    {
        if (await files.FindAsync(id, ct) is not { } file) return TypedResults.NotFound();
        if (request.AcuityTenths is null && !request.NotMeasurable) throw new RuleException(RuleViolation.AcuityRequired);
        if (file.Visits.Any(v => v.Kind == request.Kind)) throw new RuleException(RuleViolation.ControlAlreadyRecorded);
        var visit = Guid.NewGuid();
        db.Visits.Add(new Visit { Id = visit, PracticeId = user.PracticeId, ChildId = id, CourseId = file.Course.Id, ClinicianId = user.Id, Kind = request.Kind, VisitDate = clock.Today });
        db.AcuityMeasurements.Add(new AcuityMeasurement { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, VisitId = visit, Eye = file.Child.AmblyopicEye, Tenths = request.AcuityTenths, Test = request.Test });
        readers.Audit(id, "ControlRecorded", new { kind = request.Kind.ToString() });
        await db.SaveChangesAsync(ct);
        dashboard.ChildUpdated(id);
        return TypedResults.Ok((await readers.DetailAsync(id, ct))!);
    }

    /// <summary>W5: the patch stops today and the filter takes over. The family is told and asked to confirm.</summary>
    private static async Task<Results<Ok<ChildDetailDto>, NotFound>> StartConsolidation(Guid id, StartConsolidationRequest request, LynxiDbContext db, ChildFiles files, CurrentUser user, PracticeClock clock, Readers readers, Notifier notifier, CancellationToken ct)
    {
        if (await files.FindAsync(id, ct) is not { } file) return TypedResults.NotFound();
        RuleException.ThrowIf(Treatment.ValidateConsolidation(file.Snapshot, request.Filter));
        var today = clock.Today;
        db.Consolidations.Add(new Consolidation { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, CourseId = file.Course.Id, ClinicianId = user.Id, Filter = request.Filter, StartDate = today });
        (await db.TreatmentCourses.SingleAsync(c => c.Id == file.Course.Id, ct)).Phase = TreatmentPhase.Consolidation;
        db.FamilyInstructions.Add(new FamilyInstruction { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, ClinicianId = user.Id, Kind = InstructionKind.ConsolidationStart, Filter = request.Filter, SentDay = today, SentAt = clock.Now });
        readers.Audit(id, "ConsolidationStarted", new { filter = request.Filter.ToString() });
        await db.SaveChangesAsync(ct);
        await notifier.InstructionSentAsync(id, ct);
        return TypedResults.Ok((await readers.DetailAsync(id, ct))!);
    }

    /// <summary>W5: closes the course. SME: only from consolidation and only once the final control is recorded.</summary>
    private static async Task<Results<Ok<ChildDetailDto>, NotFound>> Complete(Guid id, LynxiDbContext db, ChildFiles files, PracticeClock clock, Readers readers, Dashboard dashboard, CancellationToken ct)
    {
        if (await files.FindAsync(id, ct) is not { } file) return TypedResults.NotFound();
        RuleException.ThrowIf(Treatment.ValidateCompletion(file.Snapshot));
        var course = await db.TreatmentCourses.SingleAsync(c => c.Id == file.Course.Id, ct);
        (course.Phase, course.CompletedDate) = (TreatmentPhase.Completed, clock.Today);
        readers.Audit(id, "TreatmentCompleted");
        await db.SaveChangesAsync(ct);
        dashboard.ChildUpdated(id);
        return TypedResults.Ok((await readers.DetailAsync(id, ct))!);
    }

    private static async Task<Results<Ok<ChildDetailDto>, NotFound>> AddNote(Guid id, AddNoteRequest request, LynxiDbContext db, CurrentUser user, PracticeClock clock, Readers readers, CancellationToken ct)
    {
        if (!await db.Children.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();
        db.ClinicalNotes.Add(new ClinicalNote { Id = Guid.NewGuid(), PracticeId = user.PracticeId, ChildId = id, ClinicianId = user.Id, WrittenAt = clock.Now, Text = request.Text.Trim() });
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await readers.DetailAsync(id, ct))!);
    }

    /// <summary>A fresh invitation code for a child whose family has not joined yet. Decision: one guardian account per child in this version.</summary>
    private static async Task<Results<Ok<InviteDto>, NotFound, Conflict>> NewInvite(Guid id, LynxiDbContext db, CurrentUser user, PracticeClock clock, Readers readers, CancellationToken ct)
    {
        if (!await db.Children.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();
        if (await db.CareLinks.AnyAsync(l => l.ChildId == id, ct)) return TypedResults.Conflict();
        foreach (var earlier in await db.Invites.Where(i => i.ChildId == id && i.UsedAt == null).ToListAsync(ct)) earlier.UsedAt = clock.Now; // a lost code stops working
        var invite = Invite(user.PracticeId, id, clock.Now);
        db.Invites.Add(invite.Row);
        readers.Audit(id, "InviteCreated");
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(invite.Dto);
    }
}

/// <summary>Tells the family's phones and the practice's dashboards that an instruction was sent, once the change is saved.</summary>
public sealed class Notifier(LynxiDbContext db, IPushSender push, AfterCommit afterCommit, Dashboard dashboard)
{
    public async Task InstructionSentAsync(Guid childId, CancellationToken ct)
    {
        var targets = await db.CareLinks.Where(l => l.ChildId == childId)
            .Join(db.Devices, l => l.GuardianId, d => d.GuardianId, (l, d) => new PushTarget(d.Token, d.Language)).ToListAsync(ct);
        afterCommit.Do(c => push.NewInstructionAsync(targets, c));
        dashboard.ChildUpdated(childId);
    }
}
