using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class HousingAssignment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid SectionId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public AssignmentStatus Status { get; set; }

    // Immutable approval snapshot; null on legacy/operator-created section-only assignments.
    public DateTimeOffset? ApprovedReportVersion { get; set; }
    public string? ApprovedHouseCode { get; set; }
    public string? ApprovedFloorCode { get; set; }
    public string? ApprovedRoomCode { get; set; }
    public string? ApprovedBedLocationCode { get; set; }
    public string? ApprovedClassStanding { get; set; }
    public Guid? ApprovedByUserId { get; set; }

    public User User { get; set; } = null!;
    public Section Section { get; set; } = null!;
}
