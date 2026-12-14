namespace PetHotel.Infrastructure.Domain;

public sealed class SupportRequest
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public string ContactName { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string? ContactEmail { get; set; }
    public string PreferredChannel { get; set; } = string.Empty;
    public string SourceContext { get; set; } = string.Empty;
    public Guid? RelatedBookingId { get; set; }
    public string TopicSummary { get; set; } = string.Empty;
    public string Status { get; set; } = "OPEN";
    public Guid? AssignedStaffUserId { get; set; }
    public string? StaffResolutionNote { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
