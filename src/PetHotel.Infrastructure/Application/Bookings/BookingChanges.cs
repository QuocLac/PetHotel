using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Bookings;

public sealed record StayChangeInput(string Kind, DateOnly? From, DateOnly? To, TimeOnly? DropOff, TimeOnly? PickUp,
    Guid? ItemId, Guid? AddonId, int Quantity = 1, DateOnly? ServiceDate = null);
public sealed record StayChangePreview(Guid BookingId, StayChangeInput Input, decimal Original, decimal Proposed,
    DateOnly OldFrom, DateOnly OldTo, TimeOnly? OldDropOff, TimeOnly? OldPickUp,
    string Description, string? ReviewBlock, string Fingerprint, string? PolicySnapshot)
{
    public decimal Difference => Proposed - Original;
    public QuotedFee? TimeFee { get; init; }
    public StayTimeFeeTerms? TimeFeeTerms { get; init; }
    public IReadOnlyList<StayChargeRow> RevisedCharges { get; init; } = [];
}
public sealed record StayTimeFeeTerms(string Method, TimeOnly Standard, TimeOnly? StartsAt, TimeOnly? EndsBefore)
{
    public QuotedFee? ForActual(QuotedFee accepted, TimeOnly actual)
    {
        if (accepted.Category == "EARLY_CHECKIN" ? actual >= Standard : actual <= Standard)
            return accepted with { UnitAmount = 0, Quantity = 1 };
        if (actual < StartsAt || actual >= EndsBefore) return null;
        var quantity = Method == "PER_HOUR" ? decimal.Ceiling((decimal)Math.Abs((actual - Standard).TotalMinutes) / 60) : 1;
        var fee = accepted with { Quantity = quantity };
        return fee.Total <= accepted.Total ? fee : null;
    }
}
public sealed record StayTimeSettlement(string Status, decimal Amount, DateTime ObservedAtUtc, DateTime RecordedAtUtc,
    Guid RecordedByUserId, string Reason);
public sealed record StayTimingReview(Guid RequestId, string Category, string Name, decimal Maximum, StayTimeSettlement? Result);
public sealed record StayChangeRecord(BookingChangeRequest Request, StayChangePreview? Preview);
public sealed record StayAddonRow(BookingAddonItem Item, string Pet);
public sealed record StayChargeRow(string Name, string? Pet, decimal Quantity, decimal UnitAmount, decimal Total, string Type)
{
    public bool IsTimed { get; init; }
}
public sealed record StayChangePanel(Guid BookingId, string Code, string Status, DateOnly From, DateOnly To,
    TimeOnly? DropOff, TimeOnly? PickUp, PaymentBalance Balance, IReadOnlyList<StayChangeRecord> Requests,
    IReadOnlyList<StayAddonRow> Addons, IReadOnlyList<StayChargeRow> Charges, IReadOnlyList<RefundTransaction> Refunds,
    IReadOnlyList<PaymentEntry> Receipts, IReadOnlyList<(Guid Item, string Pet, AddonOption Option)> Options)
{
    public TimedStay? StayWindow { get; init; }
    public IReadOnlyList<StayTimingReview> Timing { get; init; } = [];
    public StayTermsReceipt? AcceptedTerms { get; init; }
}
public sealed record StayChangeQueueRow(Guid BookingId, string Code, string Kind, DateTime Submitted, string Description);
