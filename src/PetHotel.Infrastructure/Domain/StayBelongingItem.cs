namespace PetHotel.Infrastructure.Domain;

public sealed class StayBelongingItem
{
    public Guid Id { get; set; }
    public Guid StayRecordId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public string? ConditionOnIntake { get; set; }
    public string ReturnStatus { get; set; } = "IN_CUSTODY";
    public string? ReturnNote { get; set; }
}
