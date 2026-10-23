namespace HousingApp.Application.DTOs.Users;

public record AdminUserListResponse(
    IReadOnlyList<AdminUserSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public record AdminUserSummaryDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    bool IsActive,
    bool IsOwner,
    CurrentHousingAssignmentDto? CurrentHousingAssignment,
    CurrentStaffAssignmentDto? CurrentStaffAssignment);

public record AdminUserCreateRequest(
    string Email,
    string DisplayName,
    string Role,
    Guid? SectionId,
    Guid? ResidenceHallId,
    string? FirstName,
    string? LastName);

public record AdminUserUpdateRequest(
    string? DisplayName,
    string? Role,
    bool? IsActive,
    Guid? SectionId,
    Guid? ResidenceHallId,
    bool ConfirmSensitiveChange);

public sealed class OwnerAdminResult<T>
{
    public T? Value { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public bool Succeeded => ErrorCode is null;

    public static OwnerAdminResult<T> Ok(T value) => new() { Value = value };

    public static OwnerAdminResult<T> Fail(string code, string message) =>
        new() { ErrorCode = code, ErrorMessage = message };
}
