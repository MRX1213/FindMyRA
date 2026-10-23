using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using HousingApp.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HousingApp.Infrastructure.Notifications;

/// <summary>
/// Official Firebase Admin SDK client for FCM HTTP v1. Initializes only when CredentialPath exists.
/// </summary>
public sealed class FirebaseAdminFcmClient : IFcmClient, IDisposable
{
    private readonly object _gate = new();
    private readonly PushNotificationOptions _options;
    private readonly ILogger<FirebaseAdminFcmClient> _logger;
    private FirebaseApp? _app;
    private bool _initAttempted;
    private string? _initError;

    public FirebaseAdminFcmClient(
        IOptions<PushNotificationOptions> options,
        ILogger<FirebaseAdminFcmClient> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<FcmSendOutcome> SendAsync(
        string token,
        string title,
        string body,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetMessaging(out var messaging, out var error))
        {
            return FcmSendOutcome.Failure(error ?? "FCM client is not initialized.", invalidToken: false);
        }

        var message = new Message
        {
            Token = token,
            Notification = new Notification
            {
                Title = title,
                Body = body
            },
            Data = data.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            Android = new AndroidConfig
            {
                Priority = Priority.High
            },
            Apns = new ApnsConfig
            {
                Aps = new Aps
                {
                    Sound = "default"
                }
            }
        };

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await messaging.SendAsync(message, cancellationToken).ConfigureAwait(false);
            return FcmSendOutcome.Succeeded();
        }
        catch (FirebaseMessagingException exception)
        {
            var invalid = exception.MessagingErrorCode is MessagingErrorCode.Unregistered
                or MessagingErrorCode.InvalidArgument
                or MessagingErrorCode.SenderIdMismatch;
            // Do not include registration token in returned/logged error text.
            return FcmSendOutcome.Failure(
                exception.MessagingErrorCode?.ToString() ?? exception.Message,
                invalidToken: invalid);
        }
    }

    private bool TryGetMessaging(out FirebaseMessaging messaging, out string? error)
    {
        messaging = null!;
        error = null;

        lock (_gate)
        {
            if (_app is not null)
            {
                messaging = FirebaseMessaging.GetMessaging(_app);
                return true;
            }

            if (_initAttempted)
            {
                error = _initError ?? "FCM client previously failed to initialize.";
                return false;
            }

            _initAttempted = true;
            if (string.IsNullOrWhiteSpace(_options.CredentialPath) || !File.Exists(_options.CredentialPath))
            {
                _initError = "FCM CredentialPath is missing or the service-account file was not found.";
                error = _initError;
                return false;
            }

            try
            {
                var credential = GoogleCredential.FromFile(_options.CredentialPath);
                var appOptions = new AppOptions
                {
                    Credential = credential
                };
                if (!string.IsNullOrWhiteSpace(_options.ProjectId))
                {
                    appOptions.ProjectId = _options.ProjectId;
                }

                _app = FirebaseApp.Create(appOptions, name: "FindMyRA-Fcm");
                messaging = FirebaseMessaging.GetMessaging(_app);
                return true;
            }
            catch (Exception exception)
            {
                _initError = "FCM Admin SDK failed to initialize from the configured service-account file.";
                _logger.LogError(exception, "FCM Admin SDK initialization failed.");
                error = _initError;
                return false;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_app is not null)
            {
                _app.Delete();
                _app = null;
            }
        }
    }
}
