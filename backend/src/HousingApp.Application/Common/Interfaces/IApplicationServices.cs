using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;

namespace HousingApp.Application.Common.Interfaces;

/// <summary>
/// Abstraction for external identity providers (dev login now, university OIDC/OAuth later).
/// </summary>
public interface IIdentityProvider
{
    Task<User?> AuthenticateDevUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default);
}

public interface ITokenService
{
    (string AccessToken, DateTimeOffset ExpiresAt) CreateAccessToken(User user, Guid sessionId, bool emailVerified = false);
    string GenerateRefreshToken();
    string HashToken(string token);
}

public interface ILoginCodeEmailSender
{
    Task SendAsync(
        string email,
        string code,
        int codeLifetimeMinutes,
        EmailAuthPurpose purpose,
        CancellationToken cancellationToken = default);
}

public sealed record LoginCodeEmailMessage(
    Guid ChallengeId,
    string? Recipient,
    string Code,
    int CodeLifetimeMinutes,
    EmailAuthPurpose Purpose,
    string RequestTraceId = "");

public interface ILoginCodeEmailQueue
{
    bool TryEnqueue(LoginCodeEmailMessage message);
}

public interface ILoginCodeProtector
{
    string GenerateCode();
    string HashCode(Guid challengeId, string normalizedEmail, string code);
    string HashIdentifier(string value);
}

public interface ICurrentUserService
{
    Guid? UserId { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
}

public interface IAssignmentAuthorizationService
{
    Task<bool> HasActiveStudentAssignmentAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveRaSectionAssignmentAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveRdResidenceHallAccessAsync(Guid userId, Guid residenceHallId, CancellationToken cancellationToken = default);
    Task<bool> CanAccessSectionAsync(Guid userId, UserRole role, Guid sectionId, CancellationToken cancellationToken = default);
    Task<bool> CanAccessSupplyRequestAsync(Guid userId, UserRole role, Guid supplyRequestId, CancellationToken cancellationToken = default);
    Task<bool> CanAccessConversationAsync(Guid userId, UserRole role, Guid conversationId, CancellationToken cancellationToken = default);
    Task<Guid?> GetActiveStudentSectionIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetActiveRaSectionIdsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetActiveRdResidenceHallIdsAsync(Guid userId, CancellationToken cancellationToken = default);
}

public interface IAuditService
{
    Task LogAsync(
        Guid? actorUserId,
        string action,
        string resourceType,
        string? resourceId,
        AuditResult result,
        object? metadata = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Stages durable in-app notifications + outbox rows on the current DbContext.
/// Callers must SaveChanges (same transaction as the business event) for durability.
/// </summary>
public interface INotificationDispatchService
{
    Task DispatchChatMessageAsync(
        Guid messageId,
        Guid conversationId,
        Guid senderUserId,
        CancellationToken cancellationToken = default);

    Task DispatchSupplyRequestSubmittedAsync(
        Guid supplyRequestId,
        Guid sectionId,
        Guid studentUserId,
        CancellationToken cancellationToken = default);

    Task DispatchSupplyRequestFulfilledAsync(
        Guid supplyRequestId,
        Guid studentUserId,
        CancellationToken cancellationToken = default);
}

public interface INotificationInboxService
{
    Task<DTOs.Notifications.NotificationListResponse> ListAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<DTOs.Notifications.UnreadCountResponse> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default);
}

public interface IDevicePushTokenService
{
    Task<DTOs.Notifications.RegisterPushTokenResponse> RegisterAsync(
        Guid userId,
        DTOs.Notifications.RegisterPushTokenRequest request,
        CancellationToken cancellationToken = default);

    Task UnlinkAsync(Guid userId, string deviceId, CancellationToken cancellationToken = default);

    Task UnlinkAllForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}

public interface IPushNotificationProvider
{
    bool IsDeliveryEnabled { get; }
    string SetupStatus { get; }
    Task<PushDeliveryResult> SendAsync(PushDeliveryRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Thin FCM transport used by <see cref="IPushNotificationProvider"/>. Implementations must not log tokens or message bodies.
/// </summary>
public interface IFcmClient
{
    Task<FcmSendOutcome> SendAsync(
        string token,
        string title,
        string body,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken = default);
}

public sealed record FcmSendOutcome(bool Success, bool InvalidToken, string? Error)
{
    public static FcmSendOutcome Succeeded() => new(true, false, null);

    public static FcmSendOutcome Failure(string error, bool invalidToken) =>
        new(false, invalidToken, error);
}

public sealed record PushDeliveryRequest(
    Guid NotificationId,
    Guid RecipientUserId,
    string EventType,
    Guid EntityId,
    Guid? RelatedEntityId,
    string Title,
    string Body,
    string DeepLinkPath,
    IReadOnlyList<string> DeviceTokens);

public sealed record PushDeliveryResult(
    bool Sent,
    bool Skipped,
    string? Error,
    IReadOnlyList<string> InvalidTokens)
{
    public PushDeliveryResult(bool Sent, bool Skipped, string? Error)
        : this(Sent, Skipped, Error, Array.Empty<string>())
    {
    }
}

