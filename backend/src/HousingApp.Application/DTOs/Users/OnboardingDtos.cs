namespace HousingApp.Application.DTOs.Users;

public record SelfReportedHousingDto(
    string? HouseCode,
    string? FloorCode,
    string? RoomCode,
    string? BedLocationCode);

public record UpdateOnboardingRequest(
    string? FirstName,
    string? LastName,
    string? ClassStanding,
    SelfReportedHousingDto? Housing = null,
    bool Complete = false);

public record OnboardingUpdateResult(
    CurrentUserResponse? Profile,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public bool Succeeded => ErrorCode is null && Profile is not null;
}
