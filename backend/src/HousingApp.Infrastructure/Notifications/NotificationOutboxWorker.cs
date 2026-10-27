using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HousingApp.Infrastructure.Notifications;

/// <summary>
/// Processes durable notification outbox rows through the configured push provider (FCM when enabled).
/// </summary>
public sealed class NotificationOutboxWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<NotificationOutboxWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
                var push = scope.ServiceProvider.GetRequiredService<IPushNotificationProvider>();
                await ProcessBatchAsync(db, push, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Notification outbox processing failed.");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>Test seam for processing a single in-memory batch without hosting.</summary>
    internal static Task ProcessBatchForTestsAsync(
        HousingDbContext db,
        IPushNotificationProvider push,
        CancellationToken cancellationToken) =>
        ProcessBatchAsync(db, push, cancellationToken);

    private static async Task ProcessBatchAsync(
        HousingDbContext db,
        IPushNotificationProvider push,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        var batch = await db.NotificationOutboxEntries
            .Include(entry => entry.Notification)
            .Where(entry =>
                entry.Status == NotificationOutboxStatus.Pending &&
                (entry.NextAttemptAt == null || entry.NextAttemptAt <= now))
            .OrderBy(entry => entry.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var entry in batch)
        {
            var notification = entry.Notification;
            entry.AttemptCount += 1;
            entry.LastAttemptAt = now;

            var recipientActive = await db.UsersSet
                .AnyAsync(
                    user => user.Id == notification.RecipientUserId && user.IsActive,
                    cancellationToken);
            if (!recipientActive)
            {
                entry.Status = NotificationOutboxStatus.Skipped;
                entry.LastError = "Recipient inactive; push skipped.";
                entry.NextAttemptAt = null;
                continue;
            }

            if (notification.EventType == NotificationEventType.ChatMessage &&
                notification.RelatedEntityId is { } conversationId)
            {
                var stillMember = await db.ConversationMembersSet.AnyAsync(
                    member =>
                        member.ConversationId == conversationId &&
                        member.UserId == notification.RecipientUserId &&
                        member.LeftAt == null,
                    cancellationToken);
                if (!stillMember)
                {
                    entry.Status = NotificationOutboxStatus.Skipped;
                    entry.LastError = "Recipient is no longer an active conversation member; push skipped.";
                    entry.NextAttemptAt = null;
                    continue;
                }
            }

            var tokens = await db.DevicePushTokens
                .Where(token => token.UserId == notification.RecipientUserId && token.IsActive)
                .Select(token => token.TokenCiphertext)
                .ToListAsync(cancellationToken);

            // Generic lock-screen copy only — never chat bodies/emails/codes.
            var result = await push.SendAsync(
                new PushDeliveryRequest(
                    notification.Id,
                    notification.RecipientUserId,
                    notification.EventType.ToString(),
                    notification.EntityId,
                    notification.RelatedEntityId,
                    notification.Title,
                    notification.Body,
                    notification.DeepLinkPath,
                    tokens),
                cancellationToken);

            if (result.InvalidTokens.Count > 0)
            {
                var invalid = result.InvalidTokens.ToHashSet(StringComparer.Ordinal);
                var stale = await db.DevicePushTokens
                    .Where(token =>
                        token.UserId == notification.RecipientUserId &&
                        token.IsActive &&
                        invalid.Contains(token.TokenCiphertext))
                    .ToListAsync(cancellationToken);
                foreach (var token in stale)
                {
                    token.IsActive = false;
                    token.UpdatedAt = now;
                }
            }

            if (result.Sent)
            {
                entry.Status = NotificationOutboxStatus.Sent;
                entry.LastError = Truncate(result.Error);
                entry.NextAttemptAt = null;
            }
            else if (result.Skipped || !push.IsDeliveryEnabled)
            {
                entry.Status = NotificationOutboxStatus.Skipped;
                entry.LastError = Truncate(result.Error);
                entry.NextAttemptAt = null;
            }
            else
            {
                // Transient failure — keep pending with backoff. Invalid-only failures also stay Failed/Pending
                // so ops can observe; tokens already deactivated above.
                entry.LastError = Truncate(result.Error);
                if (result.InvalidTokens.Count > 0 && tokens.Count > 0 &&
                    result.InvalidTokens.Count >= tokens.Count)
                {
                    entry.Status = NotificationOutboxStatus.Skipped;
                    entry.NextAttemptAt = null;
                }
                else
                {
                    var delayMinutes = Math.Min(60, Math.Pow(2, Math.Min(entry.AttemptCount, 6)));
                    entry.NextAttemptAt = now.AddMinutes(delayMinutes);
                    entry.Status = NotificationOutboxStatus.Pending;
                }
            }
        }

        if (batch.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string? Truncate(string? value) =>
        value is null ? null : value.Length <= 500 ? value : value[..500];
}
