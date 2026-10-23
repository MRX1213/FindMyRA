using HousingApp.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace HousingApp.Infrastructure.Notifications;

public sealed class PushNotificationOptions
{
    public const string SectionName = "PushNotifications";

    /// <summary>Master switch. Remains false until FCM credentials are configured and verified.</summary>
    public bool Enabled { get; set; }

    /// <summary>Provider name for ops (Disabled, Fcm). iOS uses APNs through FCM — do not configure a separate APNs provider.</summary>
    public string Provider { get; set; } = "Disabled";

    /// <summary>
    /// Absolute path to a Firebase service-account JSON file kept outside the repo.
    /// Never commit this file; reference it via env/config only.
    /// </summary>
    public string? CredentialPath { get; set; }

    /// <summary>Optional Firebase project id override when not implied by the service-account JSON.</summary>
    public string? ProjectId { get; set; }
}

public sealed class DisabledPushNotificationProvider(IOptions<PushNotificationOptions> options)
    : IPushNotificationProvider
{
    public bool IsDeliveryEnabled => false;

    public string SetupStatus
    {
        get
        {
            var configured = options.Value;
            if (!configured.Enabled)
            {
                return "Push delivery is disabled. Configure PushNotifications:Enabled=true, Provider=Fcm, and an external Firebase service-account CredentialPath before claiming background push.";
            }

            return $"PushNotifications:Enabled is true but provider '{configured.Provider}' is not an active FCM registration in this process. Delivery remains skipped.";
        }
    }

    public Task<PushDeliveryResult> SendAsync(
        PushDeliveryRequest request,
        CancellationToken cancellationToken = default)
    {
        // Never log device tokens or private message content.
        return Task.FromResult(new PushDeliveryResult(
            Sent: false,
            Skipped: true,
            Error: SetupStatus,
            InvalidTokens: Array.Empty<string>()));
    }
}
