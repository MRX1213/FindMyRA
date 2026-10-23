using HousingApp.Application.Common.Interfaces;
using HousingApp.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HousingApp.Tests.Services;

public class FcmPushNotificationProviderTests
{
    [Fact]
    public async Task Disabled_master_switch_skips_without_claiming_delivery()
    {
        var client = new RecordingFcmClient();
        var provider = CreateProvider(
            new PushNotificationOptions { Enabled = false, Provider = "Fcm", CredentialPath = "unused.json" },
            client,
            credentialsPresent: true);

        Assert.False(provider.IsDeliveryEnabled);
        Assert.Contains("disabled", provider.SetupStatus, StringComparison.OrdinalIgnoreCase);

        var result = await provider.SendAsync(SampleRequest(body: "You have new message"), CancellationToken.None);

        Assert.False(result.Sent);
        Assert.True(result.Skipped);
        Assert.Empty(client.Calls);
        Assert.DoesNotContain("Secret chat body", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fcm_provider_without_credentials_stays_disabled_and_does_not_fake_success()
    {
        var client = new RecordingFcmClient();
        var provider = CreateProvider(
            new PushNotificationOptions
            {
                Enabled = true,
                Provider = "Fcm",
                CredentialPath = @"C:\secrets\missing-fcm-service-account.json"
            },
            client,
            credentialsPresent: false);

        Assert.False(provider.IsDeliveryEnabled);
        Assert.Contains("credential", provider.SetupStatus, StringComparison.OrdinalIgnoreCase);

        var result = await provider.SendAsync(SampleRequest(), CancellationToken.None);

        Assert.False(result.Sent);
        Assert.True(result.Skipped);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public async Task Enabled_fcm_sends_privacy_safe_title_body_and_data_only_ids()
    {
        var client = new RecordingFcmClient { NextOutcome = FcmSendOutcome.Succeeded() };
        var provider = CreateProvider(
            new PushNotificationOptions
            {
                Enabled = true,
                Provider = "Fcm",
                CredentialPath = @"C:\secrets\fcm-service-account.json"
            },
            client,
            credentialsPresent: true);

        Assert.True(provider.IsDeliveryEnabled);

        var request = SampleRequest(
            title: "New message",
            body: "You have new message",
            chatSnippet: "Secret chat body must never appear");
        var result = await provider.SendAsync(request, CancellationToken.None);

        Assert.True(result.Sent);
        Assert.False(result.Skipped);
        Assert.Null(result.Error);
        var call = Assert.Single(client.Calls);
        Assert.Equal("device-token-1", call.Token);
        Assert.Equal("New message", call.Title);
        Assert.Equal("You have new message", call.Body);
        Assert.DoesNotContain("Secret chat body", call.Title, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Secret chat body", call.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(request.DeepLinkPath, call.Data["deepLinkPath"]);
        Assert.Equal(request.EventType, call.Data["eventType"]);
        Assert.Equal(request.EntityId.ToString("D"), call.Data["entityId"]);
        Assert.Equal(request.NotificationId.ToString("D"), call.Data["notificationId"]);
        Assert.False(call.Data.Values.Any(value =>
            value.Contains("Secret chat body", StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(call.Data.Keys, key =>
            key.Contains("body", StringComparison.OrdinalIgnoreCase) &&
            key != "deepLinkPath");
    }

    [Fact]
    public async Task Transient_fcm_failure_is_not_skipped_so_outbox_can_retry()
    {
        var client = new RecordingFcmClient
        {
            NextOutcome = FcmSendOutcome.Failure("FCM unavailable", invalidToken: false)
        };
        var provider = CreateProvider(
            new PushNotificationOptions
            {
                Enabled = true,
                Provider = "Fcm",
                CredentialPath = @"C:\secrets\fcm-service-account.json"
            },
            client,
            credentialsPresent: true);

        var result = await provider.SendAsync(SampleRequest(), CancellationToken.None);

        Assert.False(result.Sent);
        Assert.False(result.Skipped);
        Assert.Contains("FCM unavailable", result.Error);
        Assert.Empty(result.InvalidTokens);
    }

    [Fact]
    public async Task Invalid_token_is_reported_for_unlink_without_false_delivery()
    {
        var client = new RecordingFcmClient
        {
            NextOutcome = FcmSendOutcome.Failure("Requested entity was not found.", invalidToken: true)
        };
        var provider = CreateProvider(
            new PushNotificationOptions
            {
                Enabled = true,
                Provider = "Fcm",
                CredentialPath = @"C:\secrets\fcm-service-account.json"
            },
            client,
            credentialsPresent: true);

        var result = await provider.SendAsync(SampleRequest(), CancellationToken.None);

        Assert.False(result.Sent);
        Assert.False(result.Skipped);
        Assert.Contains("device-token-1", result.InvalidTokens);
    }

    [Fact]
    public async Task No_device_tokens_skips_without_calling_fcm()
    {
        var client = new RecordingFcmClient();
        var provider = CreateProvider(
            new PushNotificationOptions
            {
                Enabled = true,
                Provider = "Fcm",
                CredentialPath = @"C:\secrets\fcm-service-account.json"
            },
            client,
            credentialsPresent: true);

        var result = await provider.SendAsync(
            SampleRequest() with { DeviceTokens = Array.Empty<string>() },
            CancellationToken.None);

        Assert.False(result.Sent);
        Assert.True(result.Skipped);
        Assert.Contains("No active device tokens", result.Error);
        Assert.Empty(client.Calls);
    }

    private static FcmPushNotificationProvider CreateProvider(
        PushNotificationOptions options,
        IFcmClient client,
        bool credentialsPresent) =>
        new(
            Options.Create(options),
            client,
            path => credentialsPresent &&
                    string.Equals(path, options.CredentialPath, StringComparison.OrdinalIgnoreCase),
            NullLogger<FcmPushNotificationProvider>.Instance);

    private static PushDeliveryRequest SampleRequest(
        string title = "New message",
        string body = "You have new message",
        string? chatSnippet = null) =>
        new(
            NotificationId: Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"),
            RecipientUserId: Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002"),
            EventType: "ChatMessage",
            EntityId: Guid.Parse("cccccccc-0000-0000-0000-000000000003"),
            RelatedEntityId: Guid.Parse("dddddddd-0000-0000-0000-000000000004"),
            Title: title,
            Body: body,
            DeepLinkPath: "/communication/dddddddd-0000-0000-0000-000000000004",
            DeviceTokens: new[] { "device-token-1" });

    private sealed class RecordingFcmClient : IFcmClient
    {
        public List<FcmSendCall> Calls { get; } = [];
        public FcmSendOutcome NextOutcome { get; set; } = FcmSendOutcome.Succeeded();

        public Task<FcmSendOutcome> SendAsync(
            string token,
            string title,
            string body,
            IReadOnlyDictionary<string, string> data,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(new FcmSendCall(token, title, body, new Dictionary<string, string>(data)));
            return Task.FromResult(NextOutcome);
        }
    }

    private sealed record FcmSendCall(
        string Token,
        string Title,
        string Body,
        IReadOnlyDictionary<string, string> Data);
}
