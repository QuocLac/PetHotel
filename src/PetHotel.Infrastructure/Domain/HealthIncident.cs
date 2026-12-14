namespace PetHotel.Infrastructure.Domain;

public sealed class HealthIncident
{
    public Guid Id { get; set; }
    public string IncidentCode { get; set; } = string.Empty;
    public Guid StayRecordId { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string IncidentStatus { get; set; } = "OPEN";
    public DateTime DetectedAtUtc { get; set; }
    public Guid ReportedByUserId { get; set; }
    public string SymptomsAndDescription { get; set; } = string.Empty;
    public string? ImmediateFirstAidTaken { get; set; }
    public bool EmergencyContactAttempted { get; set; }
    public bool VetEscalationRequired { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolutionSummary { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
