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

public record DevUserSummary(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    string Description);
