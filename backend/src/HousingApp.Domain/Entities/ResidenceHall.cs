namespace HousingApp.Domain.Entities;

public class ResidenceHall
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Campus { get; set; } = string.Empty;
    public string? ResidentialCommunity { get; set; }
    /// <summary>
    /// Authoritative catalog house code (e.g. fesermayer). Required to confirm self-reported placements.
    /// </summary>
    public string? CatalogHouseCode { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Section> Sections { get; set; } = [];
    public ICollection<StaffAssignment> StaffAssignments { get; set; } = [];
    public ICollection<Equipment> Equipment { get; set; } = [];
    public ICollection<Announcement> Announcements { get; set; } = [];
}
