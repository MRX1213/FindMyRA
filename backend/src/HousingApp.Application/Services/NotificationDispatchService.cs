using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class NotificationDispatchService(IApplicationDbContext dbContext, TimeProvider timeProvider)
    : INotificationDispatchService
{
    private readonly HashSet<string> _stagedDedupKeys = new(StringComparer.Ordinal);

    public async Task DispatchChatMessageAsync(
        Guid messageId,
        Guid conversationId,
        Guid senderUserId,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var recipientIds = await dbContext.ConversationMembers
            .Where(member =>
                member.ConversationId == conversationId &&
                member.LeftAt == null &&
                member.UserId != senderUserId)
            .Join(
                dbContext.Users.Where(user => user.IsActive),
                member => member.UserId,
                user => user.Id,
                (member, _) => member.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var (title, body, deepLink) = NotificationCopy.ForChatMessage(conversationId);
        foreach (var recipientId in recipientIds)
        {
            await StageAsync(
                recipientId,
                NotificationEventType.ChatMessage,
                messageId,
                conversationId,
                title,
                body,
                deepLink,
                now,
                cancellationToken);
        }
    }

    public async Task DispatchSupplyRequestSubmittedAsync(
        Guid supplyRequestId,
        Guid sectionId,
        Guid studentUserId,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        // Assignment effectiveness matches IAssignmentAuthorizationService (wall clock), not test clock skew.
        var assignmentNow = DateTimeOffset.UtcNow;
        var raIds = await dbContext.StaffAssignments
            .Where(assignment =>
                assignment.SectionId == sectionId &&
                assignment.Status == AssignmentStatus.Active &&
                assignment.StartsAt <= assignmentNow &&
                (assignment.EndsAt == null || assignment.EndsAt > assignmentNow) &&
                assignment.UserId != studentUserId)
            .Join(
                dbContext.Users.Where(user => user.IsActive && user.Role == UserRole.RA),
                assignment => assignment.UserId,
                user => user.Id,
                (assignment, _) => assignment.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var (title, body, deepLink) = NotificationCopy.ForSupplySubmitted(supplyRequestId);
        foreach (var raId in raIds)
        {
            await StageAsync(
                raId,
                NotificationEventType.SupplyRequestSubmitted,
                supplyRequestId,
                null,
                title,
                body,
                deepLink,
                now,
                cancellationToken);
        }
    }

    public async Task DispatchSupplyRequestFulfilledAsync(
        Guid supplyRequestId,
        Guid studentUserId,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var studentActive = await dbContext.Users
            .AnyAsync(user => user.Id == studentUserId && user.IsActive, cancellationToken);
        if (!studentActive)
        {
            return;
        }

        var (title, body, deepLink) = NotificationCopy.ForSupplyFulfilled(supplyRequestId);
        await StageAsync(
            studentUserId,
            NotificationEventType.SupplyRequestFulfilled,
            supplyRequestId,
            null,
            title,
            body,
            deepLink,
            now,
            cancellationToken);
    }

    private async Task StageAsync(
        Guid recipientUserId,
        NotificationEventType eventType,
        Guid entityId,
        Guid? relatedEntityId,
        string title,
        string body,
        string deepLinkPath,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var dedupKey = NotificationCopy.DedupKey(eventType, entityId, recipientUserId);
        if (!_stagedDedupKeys.Add(dedupKey))
        {
            return;
        }

        var exists = await dbContext.InAppNotifications
            .AnyAsync(notification => notification.DedupKey == dedupKey, cancellationToken);
        if (exists)
        {
            return;
        }

        var notification = new InAppNotification
        {
            Id = Guid.NewGuid(),
            RecipientUserId = recipientUserId,
            EventType = eventType,
            EntityId = entityId,
            RelatedEntityId = relatedEntityId,
            Title = title,
            Body = body,
            DeepLinkPath = deepLinkPath,
            DedupKey = dedupKey,
            IsRead = false,
            CreatedAt = now
        };
        dbContext.AddInAppNotification(notification);
        dbContext.AddNotificationOutboxEntry(new NotificationOutboxEntry
        {
            Id = Guid.NewGuid(),
            NotificationId = notification.Id,
            Status = NotificationOutboxStatus.Pending,
            AttemptCount = 0,
            CreatedAt = now,
            NextAttemptAt = now
        });
    }
}
