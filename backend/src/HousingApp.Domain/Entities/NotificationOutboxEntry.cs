using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class NotificationOutboxEntry
{
    public Guid Id { get; set; }
    public Guid NotificationId { get; set; }
    public NotificationOutboxStatus Status { get; set; } = NotificationOutboxStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public string? LastError { get; set; }

    public InAppNotification Notification { get; set; } = null!;
}
