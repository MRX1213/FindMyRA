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
    (string AccessToken, DateTimeOffset ExpiresAt) CreateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string token);
}

public interface ILoginCodeEmailSender
{
    Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);
}

public sealed record LoginCodeEmailMessage(
    Guid ChallengeId,
    string? Recipient,
    string Code,
    DateTimeOffset ExpiresAt);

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

