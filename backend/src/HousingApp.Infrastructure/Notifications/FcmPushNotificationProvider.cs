using HousingApp.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HousingApp.Infrastructure.Notifications;

/// <summary>
/// FCM (HTTP v1 via Firebase Admin) push adapter for Android and iOS (APNs through FCM).
/// Delivery stays disabled until Enabled + Provider=Fcm + an external service-account file are present.
/// </summary>
public sealed class FcmPushNotificationProvider : IPushNotificationProvider
{
    private readonly PushNotificationOptions _options;
    private readonly IFcmClient _fcmClient;
    private readonly Func<string, bool> _credentialsExist;
    private readonly ILogger<FcmPushNotificationProvider> _logger;

    public FcmPushNotificationProvider(
        IOptions<PushNotificationOptions> options,
        IFcmClient fcmClient,
        ILogger<FcmPushNotificationProvider> logger)
        : this(options, fcmClient, File.Exists, logger)
    {
    }

    internal FcmPushNotificationProvider(
        IOptions<PushNotificationOptions> options,
        IFcmClient fcmClient,
        Func<string, bool> credentialsExist,
        ILogger<FcmPushNotificationProvider> logger)
    {
        _options = options.Value;
        _fcmClient = fcmClient;
        _credentialsExist = credentialsExist;
        _logger = logger;
    }

    public bool IsDeliveryEnabled =>
        _options.Enabled &&
        IsFcmProvider &&
        HasCredentialFile;

    private bool IsFcmProvider =>
        string.Equals(_options.Provider, "Fcm", StringComparison.OrdinalIgnoreCase);

    private bool HasCredentialFile =>
        !string.IsNullOrWhiteSpace(_options.CredentialPath) &&
        _credentialsExist(_options.CredentialPath);

    public string SetupStatus
    {
        get
        {
            if (!_options.Enabled)
            {
                return "Push delivery is disabled. Set PushNotifications:Enabled=true and Provider=Fcm with an external Firebase service-account JSON path before claiming background push.";
            }

            if (!IsFcmProvider)
            {
                return $"PushNotifications:Enabled is true but provider '{_options.Provider}' is not Fcm. Delivery remains skipped.";
            }

            if (!HasCredentialFile)
            {
                return "FCM provider selected but CredentialPath is missing or the service-account file was not found. Keep the JSON outside Git; delivery remains skipped (no false success).";
            }

            return "FCM delivery enabled (Android + iOS via APNs through FCM).";
        }
    }

    public async Task<PushDeliveryResult> SendAsync(
        PushDeliveryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!IsDeliveryEnabled)
        {
            return new PushDeliveryResult(Sent: false, Skipped: true, Error: SetupStatus);
        }

        if (request.DeviceTokens.Count == 0)
        {
            return new PushDeliveryResult(
                Sent: false,
                Skipped: true,
                Error: "No active device tokens for recipient.");
        }

        // Notification title/body are already privacy-safe generic copy from NotificationCopy.
        // Data payload carries only routing ids — never chat text, emails, or names.
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["notificationId"] = request.NotificationId.ToString("D"),
            ["eventType"] = request.EventType,
            ["entityId"] = request.EntityId.ToString("D"),
            ["deepLinkPath"] = request.DeepLinkPath
        };
        if (request.RelatedEntityId is { } related)
        {
            data["relatedEntityId"] = related.ToString("D");
        }

        var invalidTokens = new List<string>();
        var transientErrors = new List<string>();
        var successCount = 0;

        foreach (var token in request.DeviceTokens)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            try
            {
                var outcome = await _fcmClient.SendAsync(
                    token,
                    request.Title,
                    request.Body,
                    data,
                    cancellationToken);

                if (outcome.Success)
                {
                    successCount++;
                    continue;
                }

                if (outcome.InvalidToken)
                {
                    invalidTokens.Add(token);
                }
                else
                {
                    transientErrors.Add(outcome.Error ?? "FCM send failed.");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Never log the device token or notification body.
                _logger.LogWarning(
                    exception,
                    "FCM send failed for notification {NotificationId} recipient {RecipientUserId}.",
                    request.NotificationId,
                    request.RecipientUserId);
                transientErrors.Add("FCM send failed.");
            }
        }

        if (successCount > 0)
        {
            return new PushDeliveryResult(
                Sent: true,
                Skipped: false,
                Error: transientErrors.Count == 0 ? null : string.Join("; ", transientErrors.Take(3)),
                InvalidTokens: invalidTokens);
        }

        if (invalidTokens.Count > 0 && transientErrors.Count == 0)
        {
            return new PushDeliveryResult(
                Sent: false,
                Skipped: false,
                Error: "All device tokens were rejected by FCM.",
                InvalidTokens: invalidTokens);
        }

        if (transientErrors.Count > 0)
        {
            return new PushDeliveryResult(
                Sent: false,
                Skipped: false,
                Error: string.Join("; ", transientErrors.Take(3)),
                InvalidTokens: invalidTokens);
        }

        return new PushDeliveryResult(
            Sent: false,
            Skipped: true,
            Error: "No valid device tokens were sent.",
            InvalidTokens: invalidTokens);
    }
}
