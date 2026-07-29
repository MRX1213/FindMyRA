using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class SupplyRequest
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid SectionId { get; set; }
    public SupplyRequestStatus Status { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public User Student { get; set; } = null!;
    public Section Section { get; set; } = null!;
    public ICollection<SupplyRequestItem> Items { get; set; } = [];
}
