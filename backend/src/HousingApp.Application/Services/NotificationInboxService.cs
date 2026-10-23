using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class NotificationInboxService(IApplicationDbContext dbContext, TimeProvider timeProvider)
    : INotificationInboxService
{
    public async Task<NotificationListResponse> ListAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = dbContext.InAppNotifications.Where(n => n.RecipientUserId == userId);
        var totalCount = await query.CountAsync(cancellationToken);
        var unreadCount = await query.CountAsync(n => !n.IsRead, cancellationToken);
        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto(
                n.Id,
                n.EventType.ToString(),
                n.EntityId,
                n.RelatedEntityId,
                n.Title,
                n.Body,
                n.DeepLinkPath,
                n.IsRead,
                n.CreatedAt,
                n.ReadAt))
            .ToListAsync(cancellationToken);

        return new NotificationListResponse(items, page, pageSize, totalCount, unreadCount);
    }

    public async Task<UnreadCountResponse> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var count = await dbContext.InAppNotifications
            .CountAsync(n => n.RecipientUserId == userId && !n.IsRead, cancellationToken);
        return new UnreadCountResponse(count);
    }

    public async Task<bool> MarkReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var notification = await dbContext.InAppNotifications
            .FirstOrDefaultAsync(
                n => n.Id == notificationId && n.RecipientUserId == userId,
                cancellationToken);
        if (notification is null)
        {
            return false;
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = timeProvider.GetUtcNow();
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
