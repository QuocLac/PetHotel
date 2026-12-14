namespace PetHotel.Infrastructure.Domain;

public sealed class HealthIncidentActionLog
{
    public Guid Id { get; set; }
    public Guid HealthIncidentId { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? ContactTargetSnapshot { get; set; }
    public string? ContactOutcome { get; set; }
    public string ActionDetail { get; set; } = string.Empty;
    public DateTime PerformedAtUtc { get; set; }
    public Guid PerformedByUserId { get; set; }
}
