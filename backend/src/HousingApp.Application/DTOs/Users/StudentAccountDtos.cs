namespace HousingApp.Application.DTOs.Users;

public record StudentAccountProvisioningRequest(
    string DisplayName,
    string Email,
    Guid SectionId);

public record StudentAccountProvisioningResponse(
    Guid Id,
    string UniversityUserId,
    string Email,
    string DisplayName,
    string Role,
    Guid SectionId,
    string SectionName,
    Guid ResidenceHallId,
    string ResidenceHallName,
    DateTimeOffset AssignmentStartsAt,
    string AssignmentStatus);

public record StudentAccountPlacementOption(
    Guid SectionId,
    string SectionName,
    int? Floor,
    Guid ResidenceHallId,
    string ResidenceHallName,
    string Campus);
