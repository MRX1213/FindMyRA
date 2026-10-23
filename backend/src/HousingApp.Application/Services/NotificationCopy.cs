using HousingApp.Domain.Enums;

namespace HousingApp.Application.Services;

/// <summary>
/// Privacy-safe notification copy. Never include chat bodies, emails, or login codes.
/// </summary>
public static class NotificationCopy
{
    public static (string Title, string Body, string DeepLinkPath) ForChatMessage(Guid conversationId) =>
    (
        "New message",
        "You have new message",
        $"/communication/{conversationId:D}"
    );

    public static (string Title, string Body, string DeepLinkPath) ForSupplySubmitted(Guid requestId) =>
    (
        "New request",
        "you have a new request",
        $"/requests/{requestId:D}"
    );

    public static (string Title, string Body, string DeepLinkPath) ForSupplyFulfilled(Guid requestId) =>
    (
        "Request update",
        "Your request was fulfilled",
        $"/requests/{requestId:D}"
    );

    public static string DedupKey(NotificationEventType eventType, Guid entityId, Guid recipientUserId) =>
        $"{eventType}:{entityId:D}:{recipientUserId:D}";
}
