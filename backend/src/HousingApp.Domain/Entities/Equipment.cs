using HousingApp.Domain.Enums;

namespace HousingApp.Domain.Entities;

public class Equipment
{
    public Guid Id { get; set; }
    public Guid ResidenceHallId { get; set; }
    public Guid? SectionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AssetTag { get; set; } = string.Empty;
    public string QRCodeValue { get; set; } = string.Empty;
    public EquipmentStatus Status { get; set; }
    public bool IsActive { get; set; } = true;
    public uint RowVersion { get; set; }

    public ResidenceHall ResidenceHall { get; set; } = null!;
    public Section? Section { get; set; }
    public ICollection<EquipmentCheckout> Checkouts { get; set; } = [];
}
