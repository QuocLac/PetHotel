namespace PetHotel.Infrastructure.Domain;

public enum GroomingStatus
{
    Pending, Confirmed, CheckedIn, InProgress, ReadyForPickup, Completed, Cancelled, NoShow, Rejected, Interrupted
}

public sealed class GroomingAppointment
{
    public Guid Id { get; set; }
    public Guid RequestKey { get; set; }
    public Guid CustomerId { get; set; }
    public Guid PetId { get; set; }
    public Guid? StaffUserId { get; set; }
    public Guid? BookingPetItemId { get; set; }
    public Guid? BookingAddonItemId { get; set; }
    public string PetName { get; set; } = "";
    public string Species { get; set; } = "";
    public string Coat { get; set; } = "";
    public decimal QuotedWeightKg { get; set; }
    public decimal? IntakeWeightKg { get; set; }
    public string? CustomerNote { get; set; }
    public string? IntakeNote { get; set; }
    public string? StopReason { get; set; }
    public GroomingStatus Status { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime ReservedUntilUtc { get; set; }
    public DateTime? RequestedStartUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? CheckedInAtUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? WorkEndedAtUtc { get; set; }
    public DateTime? HandedOverAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public Guid? PerformedByUserId { get; set; }
    public decimal OriginalQuote { get; set; }
    public decimal? FinalAmount { get; set; }
    public List<GroomingLine> Lines { get; set; } = [];
    public List<GroomingEvent> Events { get; set; } = [];
    public List<GroomingChargeAdjustment> Adjustments { get; set; } = [];
    public List<GroomingPayment> Payments { get; set; } = [];
    public List<GroomingPhoto> Photos { get; set; } = [];

    internal void CloseWithoutCare(GroomingStatus status, DateTime now)
    {
        Status = status;
        CancelledAtUtc = now;
        FinalAmount = 0;
        RequestedStartUtc = null;
    }

    internal void EndCare(DateTime now, decimal completedServices, string? stopReason = null)
    {
        WorkEndedAtUtc = now;
        FinalAmount = completedServices;
        if (stopReason is not null) StopReason = stopReason;
        Status = stopReason is null ? GroomingStatus.ReadyForPickup : GroomingStatus.Interrupted;
    }

    internal void HandOver(DateTime now)
    {
        HandedOverAtUtc = now;
        if (Status == GroomingStatus.ReadyForPickup) Status = GroomingStatus.Completed;
    }
}
