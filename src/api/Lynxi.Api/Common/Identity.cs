// src/api/Lynxi.Api/Common/Identity.cs
// Turns a validated token into "who is this, in which practice, allowed to do what" (ADR 0004, ADR 0006).
// The token carries only a sign-in name and roles; the practice comes from our own database.
using System.Security.Claims;
using Lynxi.Domain;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;

namespace Lynxi.Api.Common;

public enum UserKind { Unknown, Clinician, Guardian }

/// <summary>The signed-in person for this request. Unknown until the identity middleware has matched the sign-in name to a row.</summary>
public sealed class CurrentUser
{
    public UserKind Kind { get; private set; }
    public Guid Id { get; private set; }
    public Guid PracticeId { get; private set; }
    public string Login { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string PracticeName { get; private set; } = "";
    public ClinicianRole? Role { get; private set; }
    public TimeZoneInfo Zone { get; private set; } = TimeZoneInfo.Utc;

    /// <summary>SME (Q17): orthoptists and ophthalmologists prescribe. The practice admin does not.</summary>
    public bool IsPrescriber => Role is ClinicianRole.Orthoptist or ClinicianRole.Ophthalmologist;

    public void SetUnknown(string login) => Login = login;

    public void Set(string login, ResolvedLogin row)
    {
        (Login, Id, PracticeId, Name, PracticeName) = (login, row.Id, row.PracticeId, row.Name, row.PracticeName);
        Kind = row.IsClinician ? UserKind.Clinician : UserKind.Guardian;
        Role = row.IsClinician ? Enum.Parse<ClinicianRole>(row.Role) : null;
        Zone = TimeZoneInfo.FindSystemTimeZoneById(row.TimeZone);
    }
}

/// <summary>The practice's clock: its calendar day defines "today" for every rule (ADR 0005).</summary>
public sealed class PracticeClock(TimeProvider time, CurrentUser user)
{
    public DateTimeOffset Now => time.GetUtcNow();

    public DateOnly Today => DayOf(Now, user.Zone);

    public static DateOnly DayOf(DateTimeOffset instant, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
}

/// <summary>
/// Runs after authentication. Looks the sign-in name up, checks that the token carries the matching role, and tells the database layer
/// which practice and role to act as. A signed-in person with no row stays Unknown and can only redeem an invitation.
/// </summary>
public sealed class IdentityMiddleware(RequestDelegate next)
{
    public const string PracticeClaim = "lynxi_practice";

    /// <summary>Marks the identity this middleware adds, so a claim of the same name inside a token is never believed.</summary>
    public const string LynxiIdentity = "lynxi";

    public static Guid? PracticeOf(ClaimsPrincipal? principal) =>
        principal?.Identities.FirstOrDefault(i => i.AuthenticationType == LynxiIdentity)?.FindFirst(PracticeClaim) is { } claim ? Guid.Parse(claim.Value) : null;

    public async Task InvokeAsync(HttpContext context, CurrentUser user, TenantContext tenant, LynxiDbContext db)
    {
        if (context.User.Identity is { IsAuthenticated: true, Name: { Length: > 0 } login })
        {
            var row = await db.ResolveLoginAsync(login, context.RequestAborted);
            if (row is not null && context.User.FindAll("roles").Any(r => r.Value == row.Role))
            {
                user.Set(login, row);
                // The hub reads the practice from the principal: a long-lived connection does not keep this request's services.
                context.User.AddIdentity(new ClaimsIdentity([new Claim(PracticeClaim, row.PracticeId.ToString())], LynxiIdentity));
                if (user.Kind == UserKind.Clinician) tenant.ActAsStaff(row.PracticeId, login, user.IsPrescriber);
                else tenant.ActAsParent(row.PracticeId, row.Id, login);
            }
            else
            {
                user.SetUnknown(login);
            }
        }
        await next(context);
    }
}

public static class Policies
{
    public const string Staff = "Staff";
    public const string Prescriber = "Prescriber";
    public const string Parent = "Parent";

    public static void AddLynxiPolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(Staff, p => p.RequireAuthenticatedUser().RequireAssertion(c => Who(c)?.Kind == UserKind.Clinician));
        options.AddPolicy(Prescriber, p => p.RequireAuthenticatedUser().RequireAssertion(c => Who(c) is { Kind: UserKind.Clinician, IsPrescriber: true }));
        options.AddPolicy(Parent, p => p.RequireAuthenticatedUser().RequireAssertion(c => Who(c)?.Kind == UserKind.Guardian));
    }

    private static CurrentUser? Who(AuthorizationHandlerContext context) =>
        (context.Resource as HttpContext)?.RequestServices.GetRequiredService<CurrentUser>();
}
