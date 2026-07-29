namespace HousingApp.Domain.Entities;

public class SupplyItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int DefaultMaximumQuantity { get; set; } = 1;

    public ICollection<SupplyRequestItem> SupplyRequestItems { get; set; } = [];
}
