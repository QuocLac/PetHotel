namespace PetHotel.Infrastructure.Domain;
public sealed class ReviewReport
{
    public Guid Id { get; set; }
    public Guid ReviewRevisionId { get; set; }
    public Guid ReporterUserId { get; set; }
    public string Category { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public string Status { get; set; } = "OPEN";
    public Guid? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? Resolution { get; set; }
}
