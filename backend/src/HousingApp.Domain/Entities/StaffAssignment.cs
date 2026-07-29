using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class StaffAssignment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ResidenceHallId { get; set; }
    public Guid? SectionId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public AssignmentStatus Status { get; set; }

    public User User { get; set; } = null!;
    public ResidenceHall ResidenceHall { get; set; } = null!;
    public Section? Section { get; set; }
}
