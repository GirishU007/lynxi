// src/api/Lynxi.Api/Features/Me.cs
// GET /api/me: who the API thinks the signed-in person is. Both apps call it first to choose what to show.
using System.Security.Claims;
using Lynxi.Api.Common;
using Lynxi.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Lynxi.Api.Features;

/// <summary>Kind is Unknown for a signed-in person with no clinician or guardian row yet: the parent app then asks for an invitation code.</summary>
public record MeResponse(string Login, string[] Roles, UserKind Kind, Guid? Id, string? Name, string? PracticeName, ClinicianRole? ClinicianRole, bool IsPrescriber, DateOnly? Today);

public static class Me
{
    public static void Map(RouteGroupBuilder api) => api.MapGet("/me", Handle).RequireAuthorization().WithName("Me");

    private static Ok<MeResponse> Handle(ClaimsPrincipal principal, CurrentUser user, PracticeClock clock)
    {
        var roles = principal.FindAll("roles").Select(c => c.Value).Order().ToArray();
        var known = user.Kind != UserKind.Unknown;
        return TypedResults.Ok(new MeResponse(principal.Identity?.Name ?? "", roles, user.Kind, known ? user.Id : null, known ? user.Name : null,
            known ? user.PracticeName : null, user.Role, user.IsPrescriber, known ? clock.Today : null));
    }
}
