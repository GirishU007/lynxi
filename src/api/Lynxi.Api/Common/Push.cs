// src/api/Lynxi.Api/Common/Push.cs
// Push notifications to the parent app. Decision: only a new instruction from the clinician is pushed; the alarm and the
// daily reminder are scheduled on the phone itself. The text never carries health detail: no regime, no result, no child's name.
using System.Net.Http.Json;

namespace Lynxi.Api.Common;

public sealed record PushTarget(string Token, string Language);

public interface IPushSender
{
    /// <summary>Tells each device that a new message from the clinic is waiting. Failures are logged by the caller, never shown to the clinician.</summary>
    Task NewInstructionAsync(IReadOnlyList<PushTarget> targets, CancellationToken ct);
}

/// <summary>Used when push is not configured (local development): writes a log line and sends nothing.</summary>
public sealed class LogOnlyPushSender(ILogger<LogOnlyPushSender> logger) : IPushSender
{
    public Task NewInstructionAsync(IReadOnlyList<PushTarget> targets, CancellationToken ct)
    {
        logger.LogInformation("Push is not configured: {Count} device(s) would have been notified of a new instruction.", targets.Count);
        return Task.CompletedTask;
    }
}

/// <summary>Sends through Expo's push service. Enabled by Push:Expo:Enabled. Not exercised against the real service in tests.</summary>
public sealed class ExpoPushSender(HttpClient http) : IPushSender
{
    public const string Endpoint = "https://exp.host/--/api/v2/push/send";

    public async Task NewInstructionAsync(IReadOnlyList<PushTarget> targets, CancellationToken ct)
    {
        if (targets.Count == 0) return;
        var messages = targets.Select(t => new
        {
            to = t.Token,
            title = "Lynxi",
            body = t.Language == "en" ? "Your clinic has sent you a message." : "Votre cabinet vous a envoyé un message.",
            data = new { kind = "instruction" },
        });
        var response = await http.PostAsJsonAsync(Endpoint, messages, ct);
        response.EnsureSuccessStatusCode();
    }
}
