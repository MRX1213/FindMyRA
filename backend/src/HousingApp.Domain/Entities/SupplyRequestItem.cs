namespace HousingApp.Domain.Entities;

public class SupplyRequestItem
{
    public Guid Id { get; set; }
    public Guid SupplyRequestId { get; set; }
    public Guid SupplyItemId { get; set; }
    public int Quantity { get; set; }

    public SupplyRequest SupplyRequest { get; set; } = null!;
    public SupplyItem SupplyItem { get; set; } = null!;
}
