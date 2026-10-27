using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Tests.Services;

public class NotificationOutboxWorkerTests
{
    [Fact]
    public void Poll_interval_is_ten_seconds()
    {
        var field = typeof(NotificationOutboxWorker).GetField(
            "PollInterval",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Assert.NotNull(field);
        Assert.Equal(TimeSpan.FromSeconds(10), (TimeSpan)field.GetValue(null)!);
    }

    [Fact]
    public async Task ProcessBatch_deactivates_invalid_tokens_and_marks_sent_when_delivery_succeeds()
    {
        await using var db = CreateDb();
        var userId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        db.ConversationMembersSet.Add(new ConversationMember
        {
            ConversationId = conversationId,
            UserId = userId,
            JoinedAt = now
        });
        db.UsersSet.Add(new User
        {
            Id = userId,
            UniversityUserId = $"outbox-{userId:N}",
            Email = $"outbox-{userId:N}@example.edu",
            NormalizedEmail = $"outbox-{userId:N}@example.edu",
            DisplayName = "Outbox User",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.InAppNotifications.Add(new InAppNotification
        {
            Id = notificationId,
            RecipientUserId = userId,
            EventType = NotificationEventType.ChatMessage,
            EntityId = Guid.NewGuid(),
            RelatedEntityId = conversationId,
            Title = "New message",
            Body = "You have new message",
            DeepLinkPath = "/communication/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            DedupKey = $"ChatMessage:{Guid.NewGuid():D}:{userId:D}",
            CreatedAt = now
        });
        db.NotificationOutboxEntries.Add(new NotificationOutboxEntry
        {
            Id = Guid.NewGuid(),
            NotificationId = notificationId,
            Status = NotificationOutboxStatus.Pending,
            AttemptCount = 0,
            CreatedAt = now,
            NextAttemptAt = now
        });
        db.DevicePushTokens.Add(new DevicePushToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = PushPlatform.Android,
            DeviceId = "device-1",
            TokenHash = "hash-good",
            TokenCiphertext = "good-token",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.DevicePushTokens.Add(new DevicePushToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = PushPlatform.iOS,
            DeviceId = "device-2",
            TokenHash = "hash-bad",
            TokenCiphertext = "bad-token",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });
        await db.SaveChangesAsync();

        var push = new StubPushProvider
        {
            IsDeliveryEnabled = true,
            ResultFactory = request =>
            {
                Assert.Equal("You have new message", request.Body);
                Assert.DoesNotContain("secret", request.Body, StringComparison.OrdinalIgnoreCase);
                return new PushDeliveryResult(
                    Sent: true,
                    Skipped: false,
                    Error: null,
                    InvalidTokens: new[] { "bad-token" });
            }
        };

        await NotificationOutboxWorker.ProcessBatchForTestsAsync(db, push, CancellationToken.None);

        var entry = await db.NotificationOutboxEntries.SingleAsync();
        Assert.Equal(NotificationOutboxStatus.Sent, entry.Status);
        Assert.False(await db.DevicePushTokens.AnyAsync(t => t.TokenCiphertext == "bad-token" && t.IsActive));
        Assert.True(await db.DevicePushTokens.AnyAsync(t => t.TokenCiphertext == "good-token" && t.IsActive));
    }

    [Fact]
    public async Task ProcessBatch_skips_inactive_recipient_without_push()
    {
        await using var db = CreateDb();
        var userId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        db.ConversationMembersSet.Add(new ConversationMember
        {
            ConversationId = conversationId,
            UserId = userId,
            JoinedAt = now
        });
        db.UsersSet.Add(new User
        {
            Id = userId,
            UniversityUserId = $"inactive-{userId:N}",
            Email = $"inactive-{userId:N}@example.edu",
            NormalizedEmail = $"inactive-{userId:N}@example.edu",
            DisplayName = "Inactive",
            Role = UserRole.Student,
            IsActive = false,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.InAppNotifications.Add(new InAppNotification
        {
            Id = notificationId,
            RecipientUserId = userId,
            EventType = NotificationEventType.SupplyRequestFulfilled,
            EntityId = Guid.NewGuid(),
            Title = "Request update",
            Body = "Your request was fulfilled",
            DeepLinkPath = "/requests/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            DedupKey = $"SupplyRequestFulfilled:{Guid.NewGuid():D}:{userId:D}",
            CreatedAt = now
        });
        db.NotificationOutboxEntries.Add(new NotificationOutboxEntry
        {
            Id = Guid.NewGuid(),
            NotificationId = notificationId,
            Status = NotificationOutboxStatus.Pending,
            AttemptCount = 0,
            CreatedAt = now,
            NextAttemptAt = now
        });
        await db.SaveChangesAsync();

        var push = new StubPushProvider { IsDeliveryEnabled = true };
        await NotificationOutboxWorker.ProcessBatchForTestsAsync(db, push, CancellationToken.None);

        var entry = await db.NotificationOutboxEntries.SingleAsync();
        Assert.Equal(NotificationOutboxStatus.Skipped, entry.Status);
        Assert.Contains("inactive", entry.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(push.Requests);
    }

    private static HousingDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HousingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new HousingDbContext(options);
    }

    private sealed class StubPushProvider : IPushNotificationProvider
    {
        public bool IsDeliveryEnabled { get; set; }
        public string SetupStatus => "stub";
        public Func<PushDeliveryRequest, PushDeliveryResult>? ResultFactory { get; set; }
        public List<PushDeliveryRequest> Requests { get; } = [];

        public Task<PushDeliveryResult> SendAsync(
            PushDeliveryRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(
                ResultFactory?.Invoke(request) ??
                new PushDeliveryResult(false, true, "stub skip", Array.Empty<string>()));
        }
    }
}
