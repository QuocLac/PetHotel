namespace PetHotel.Infrastructure.Domain;

public sealed class CareLog
{
    public Guid Id { get; set; }
    public Guid StayRecordId { get; set; }
    public string CareType { get; set; } = string.Empty;
    public Guid? MedicationInstructionId { get; set; }
    public DateTime PerformedAtUtc { get; set; }
    public Guid PerformedByUserId { get; set; }
    public string? AppetiteOrMoodLevel { get; set; }
    public string SummaryNote { get; set; } = string.Empty;
    public bool IsVisibleToCustomer { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
}
