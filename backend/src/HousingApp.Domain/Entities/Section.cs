namespace HousingApp.Domain.Entities;

public class Section
{
    public Guid Id { get; set; }
    public Guid ResidenceHallId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? Floor { get; set; }
    public bool IsActive { get; set; } = true;

    public ResidenceHall ResidenceHall { get; set; } = null!;
    public ICollection<HousingAssignment> HousingAssignments { get; set; } = [];
    public ICollection<StaffAssignment> StaffAssignments { get; set; } = [];
    public ICollection<SupplyRequest> SupplyRequests { get; set; } = [];
    public ICollection<Equipment> Equipment { get; set; } = [];
    public ICollection<Announcement> Announcements { get; set; } = [];
    public ICollection<Conversation> Conversations { get; set; } = [];
}
