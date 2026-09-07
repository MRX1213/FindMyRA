namespace HousingApp.Application.DTOs.Auth;

public record DevLoginRequest(Guid UserId);

public record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    Guid UserId,
    string Role,
    string DisplayName);

public record RefreshTokenRequest(string RefreshToken);

public record EmailCodeRequest(string Email);

public record EmailCodeRequestResponse(Guid ChallengeId, string Message, DateTimeOffset? ExpiresAt = null);

public record EmailCodeVerifyRequest(Guid ChallengeId, string Email, string Code);

public record DevUserSummary(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    string Description);

public record DevRoleUpdateRequest(string Role);
