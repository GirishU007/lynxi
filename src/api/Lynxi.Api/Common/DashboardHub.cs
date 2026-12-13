// src/api/Lynxi.Api/Common/DashboardHub.cs
// Live updates for the clinician dashboard: one group per practice, staff only. Events carry ids, not clinical data;
// the dashboard fetches what changed through the normal endpoints, where row-level security applies.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Lynxi.Api.Common;

public interface IDashboardClient
{
    /// <summary>Something about this child changed: a session synced, a report arrived, the family confirmed a change.</summary>
    Task ChildUpdated(Guid childId);

    /// <summary>A child now needs attention. Shown in the bell of the lead clinician.</summary>
    Task AlertRaised(Guid alertId, Guid childId, Guid clinicianId);
}

[Authorize(Policy = Policies.Staff)]
public sealed class DashboardHub : Hub<IDashboardClient>
{
    public const string Path = "/hubs/dashboard";

    public static string Group(Guid practiceId) => "practice:" + practiceId;

    public override async Task OnConnectedAsync()
    {
        var practice = Context.User?.FindFirst(IdentityMiddleware.PracticeClaim)?.Value ?? throw new HubException("No practice.");
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(Guid.Parse(practice)));
        await base.OnConnectedAsync();
    }
}

/// <summary>Queues dashboard events to go out once the request's transaction has committed.</summary>
public sealed class Dashboard(IHubContext<DashboardHub, IDashboardClient> hub, AfterCommit afterCommit, CurrentUser user)
{
    public void ChildUpdated(Guid childId)
    {
        var practice = user.PracticeId;
        afterCommit.Do(_ => hub.Clients.Group(DashboardHub.Group(practice)).ChildUpdated(childId));
    }
}
