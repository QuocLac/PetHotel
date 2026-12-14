namespace PetHotel.Infrastructure.Domain;

public sealed class PetVaccination
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public string VaccineTypeCode { get; set; } = string.Empty;
    public string VaccineName { get; set; } = string.Empty;
    public string? BatchOrLotNumber { get; set; }
    public DateOnly AdministeredDate { get; set; }
    public DateOnly? ExpiresOnDate { get; set; }
    public string? ClinicOrVetName { get; set; }
    public Guid? CertificateMediaAssetId { get; set; }
    public string VerificationStatus { get; set; } = "PENDING_REVIEW";
    public Guid? VerifiedByStaffUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public string? VerificationNote { get; set; }
    public string? VerificationSource { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
