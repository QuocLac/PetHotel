namespace PetHotel.Infrastructure.Domain;

public sealed class PetMedicationInstruction
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public string MedicationName { get; set; } = string.Empty;
    public string Dosage { get; set; } = string.Empty;
    public string FrequencyAndTiming { get; set; } = string.Empty;
    public string AdministrationRoute { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
