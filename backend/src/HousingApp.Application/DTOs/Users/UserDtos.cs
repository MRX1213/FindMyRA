namespace HousingApp.Application.DTOs.Users;

public record CurrentUserResponse(
    Guid Id,
    string UniversityUserId,
    string Email,
    string DisplayName,
    string Role,
    bool IsActive,
    bool IsOwner,
    bool NeedsOnboarding,
    bool IsOnboardingComplete,
    string? FirstName,
    string? LastName,
    string? ClassStanding,
    SelfReportedHousingDto? SelfReportedHousing,
    CurrentHousingAssignmentDto? CurrentHousingAssignment,
    CurrentStaffAssignmentDto? CurrentStaffAssignment);

public record CurrentHousingAssignmentDto(
    Guid AssignmentId,
    Guid SectionId,
    string SectionName,
    Guid ResidenceHallId,
    string ResidenceHallName,
    string Campus,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    string Status);

public record CurrentStaffAssignmentDto(
    Guid AssignmentId,
    Guid ResidenceHallId,
    string ResidenceHallName,
    Guid? SectionId,
    string? SectionName,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    string Status);

public record AssignedRaSummaryDto(
    Guid Id,
    string DisplayName,
    string Email);
