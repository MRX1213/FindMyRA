namespace HousingApp.Domain.Entities;

public class EquipmentCheckout
{
    public Guid Id { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid BorrowerId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset CheckedOutAt { get; set; }
    public DateTimeOffset? ExpectedReturnAt { get; set; }
    public DateTimeOffset? ReturnedAt { get; set; }
    public Guid? ReturnAcceptedByUserId { get; set; }
    public string? ConditionNotes { get; set; }

    public Equipment Equipment { get; set; } = null!;
    public User Borrower { get; set; } = null!;
    public User? ApprovedByUser { get; set; }
    public User? ReturnAcceptedByUser { get; set; }
}
