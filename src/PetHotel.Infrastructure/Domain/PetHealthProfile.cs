namespace PetHotel.Infrastructure.Domain;

public sealed class PetHealthProfile
{
    public Guid PetId { get; set; }
    public string? Allergies { get; set; }
    public string? MedicalConditions { get; set; }
    public string? BehavioralNotes { get; set; }
    public string FeedingScheduleNote { get; set; } = string.Empty;
    public string? SpecialCareInstructions { get; set; }
    public string? VetClinicName { get; set; }
    public string? VetPhone { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
