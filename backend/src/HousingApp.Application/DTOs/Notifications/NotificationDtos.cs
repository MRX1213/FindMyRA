namespace HousingApp.Application.DTOs.Notifications;

public sealed record NotificationDto(
    Guid Id,
    string EventType,
    Guid EntityId,
    Guid? RelatedEntityId,
    string Title,
    string Body,
    string DeepLinkPath,
    bool IsRead,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);

public sealed record NotificationListResponse(
    IReadOnlyList<NotificationDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int UnreadCount);

public sealed record UnreadCountResponse(int UnreadCount);

public sealed record RegisterPushTokenRequest(string Platform, string Token, string DeviceId);

public sealed record RegisterPushTokenResponse(bool Registered, bool PushDeliveryEnabled, string? SetupStatus);
