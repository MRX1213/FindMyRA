using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class InAppNotification
{
    public Guid Id { get; set; }
    public Guid RecipientUserId { get; set; }
    public NotificationEventType EventType { get; set; }
    /// <summary>Primary entity id (message id or supply request id).</summary>
    public Guid EntityId { get; set; }
    /// <summary>Secondary entity for deep links (conversation id, or null).</summary>
    public Guid? RelatedEntityId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string DeepLinkPath { get; set; } = string.Empty;
    /// <summary>Unique per recipient+event to make retries idempotent.</summary>
    public string DedupKey { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }

    public User Recipient { get; set; } = null!;
    public NotificationOutboxEntry? OutboxEntry { get; set; }
}
