using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Bookings;

public sealed record CheckoutBelonging(Guid Id, string Status, string? Note);
public sealed record CheckoutInput(bool RecipientVerified, string? RecipientName, string? RecipientPhone,
    string? HealthNote, bool CareExplained, bool SettlementReviewed, IReadOnlyList<CheckoutBelonging> Belongings);
public sealed record CheckoutView(Guid BookingId, Guid ItemId, string BookingCode, string PetName, DateOnly PlannedDate,
    string RoomCode, decimal Total, decimal Paid, decimal Outstanding, decimal Pending, bool CanComplete, string? HoldReason,
    StayRecord Stay, IReadOnlyList<StayBelongingItem> Belongings, IReadOnlyList<string> MedicationNames)
{
    public TimeOnly? PlannedTime { get; init; }
    public decimal Overpaid { get; init; }
    public bool HasUrgentIncident { get; init; }
}
