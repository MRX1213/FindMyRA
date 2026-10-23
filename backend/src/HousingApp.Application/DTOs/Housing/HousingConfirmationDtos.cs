using HousingApp.Application.DTOs.Users;

namespace HousingApp.Application.DTOs.Housing;

public record PendingHousingConfirmationListResponse(
    IReadOnlyList<PendingHousingConfirmationDto> Items);

public record PendingHousingConfirmationDto(
    Guid UserId,
    string DisplayName,
    string Email,
    SelfReportedHousingDto SelfReportedHousing,
    DateTimeOffset UpdatedAt,
    string MappingStatus,
    IReadOnlyList<StudentAccountPlacementOption> CandidateSections);

public record ConfirmHousingRequest(
    Guid? SectionId,
    DateTimeOffset ExpectedUpdatedAt);

public record RejectHousingRequest(
    DateTimeOffset ExpectedUpdatedAt);

public sealed class HousingConfirmationResult<T>
{
    public T? Value { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public bool Succeeded => ErrorCode is null;

    public static HousingConfirmationResult<T> Ok(T value) => new() { Value = value };

    public static HousingConfirmationResult<T> Fail(string code, string message) =>
        new() { ErrorCode = code, ErrorMessage = message };
}

public record HousingConfirmationActionResponse(
    Guid UserId,
    string Action,
    Guid? SectionId,
    string? SectionName,
    Guid? ResidenceHallId,
    string? ResidenceHallName);
