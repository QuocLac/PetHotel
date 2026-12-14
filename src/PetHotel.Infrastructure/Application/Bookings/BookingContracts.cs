using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Application.Pricing;

namespace PetHotel.Infrastructure.Application.Bookings;

public sealed record StayOffer(Guid RoomTypeId, string Name, string Species, int Capacity, decimal Estimate, int AvailableRooms);
public sealed record StayQuery(DateOnly From, DateOnly To, string Species, decimal WeightKg, int PetCount = 1)
{
    public TimedStay? Timing { get; init; }
}
public sealed record StayQuoteLine(Guid PetId, string PetName, string Species, decimal WeightKg, Guid TierId,
    decimal BaseNightlyRate, decimal ChargedNightlyRate, bool Shared)
{
    public decimal HourlyRate { get; init; }
    public AgreedUnitPrice? Rate { get; init; }
    public decimal ReferenceDaily { get; init; }
    public decimal ReferenceHourly { get; init; }
}
public sealed record StayQuote(Guid CustomerId, Guid RoomTypeId, string RoomName, DateOnly From, DateOnly To,
    IReadOnlyList<StayQuoteLine> Lines, decimal Total, string Fingerprint)
{
    public TimedStay? Timing { get; init; }
    public int Nights => Timing?.FullDays ?? To.DayNumber - From.DayNumber;
    public decimal RequiredDeposit => StayPricing.Deposit(Total);
    public decimal RoomAmount => Lines.Sum(LineAmount);
    public decimal LineAmount(StayQuoteLine line) =>
        Timing?.Price(line.ChargedNightlyRate, line.HourlyRate) ?? line.ChargedNightlyRate * Nights;
    public string? PriceSnapshot(StayQuoteLine line)
    {
        if (line.Rate is not { } agreed) return null;
        if (Timing is not { } timing) return agreed.Snapshot();
        decimal Price(decimal daily) => timing.Price(daily, line.ReferenceDaily > 0
            ? TimedStay.HourlyForPet(line.ReferenceHourly, line.ReferenceDaily, daily) : TimedStay.HourlyRate(daily, null));
        return (agreed with
        {
            Original = Price(agreed.Original), Amount = LineAmount(line),
            Programs = agreed.Programs.Select(p => p with { Before = Price(p.Before), After = Price(p.After) }).ToArray()
        }).Snapshot();
    }
    public IReadOnlyList<AddonOption> AddonOptions { get; init; } = [];
    public IReadOnlyList<QuotedAddon> Addons { get; init; } = [];
    public IReadOnlyList<QuotedFee> Fees { get; init; } = [];
    public QuotedPromotion? Promotion { get; init; }
    public IReadOnlyList<QuotedPromotion> AvailablePromotions { get; init; } = [];
    public AcceptedStayTerms? Terms { get; init; }
}
public sealed record StayQuoteResult(int Status, string Message, StayQuote? Quote = null)
{
    public bool ExtrasValid { get; init; } = true;
}
public sealed record BookingSubmission(Guid RoomTypeId, DateOnly From, DateOnly To,
    IReadOnlyList<Guid> PetIds, string? Note, string SubmissionKey, string ExpectedQuoteFingerprint)
{
    public QuoteOptions? Options { get; init; }
    public TimedStay? Timing { get; init; }
}
public sealed record BookingOutcome(int Status, string Message, Guid? BookingId = null);
public sealed record PetStayNotice(Guid BookingId, string Code, string Status, DateOnly From, DateOnly To,
    TimedStay? Timing, bool BlocksSelection);

public sealed record BookingListQuery
{
    public const int DefaultPageSize = 10;
    public const int SearchLimit = 100;
    public const string NeedsAttention = "NEEDS_ATTENTION";
    public static IReadOnlyList<int> PageSizes { get; } = [DefaultPageSize, 20, 50];
    public static IReadOnlyList<string> StayStatuses { get; } =
        ["PENDING", "CONFIRMED", "CHECKED_IN", "CHECKED_OUT", "REJECTED", "CANCELLED", "NO_SHOW"];
    public static IReadOnlyList<string> StaffStatuses { get; } = ["CONFIRMED", "CHECKED_IN", "CHECKED_OUT"];
    public static IReadOnlyList<string> PaymentStatuses { get; } =
        ["UNPAID", "DEPOSIT_PENDING", "DEPOSIT_PAID", "PARTIALLY_PAID", "PAID_IN_FULL",
         "REFUND_PENDING", "PARTIALLY_REFUNDED", "REFUNDED"];

    public string? Q { get; init; }
    public string? Status { get; init; }
    public string? Payment { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public string? Sort { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = DefaultPageSize;

    public bool HasFilters => Q is not null || Status is not null || Payment is not null || From.HasValue || To.HasValue;
}

public sealed record BookingListPage(BookingListQuery Query, IReadOnlyList<BookingView> Items, int Total, string? Error = null)
{
    public int TotalPages => CountPages(Total, Query.PageSize);
    public static int CountPages(int total, int pageSize) => total == 0 ? 1 : (total - 1) / pageSize + 1;
}

public sealed record BookingView(Guid Id, string Code, Guid CustomerId, string Status, DateOnly From, DateOnly To,
    decimal Amount, string PaymentStatus, Guid? ResponsibleStaffUserId, string? RejectionReason, string? RoomCode,
    IReadOnlyList<string> Pets, DateTime SubmittedAtUtc)
{
    public IReadOnlyList<BookingPetPreview> PetPreviews { get; init; } = [];
    public DateTime? ActualCheckOutAtUtc { get; init; }
    public Guid? RoomPhotoId { get; init; }
    public TimeOnly? DropOff { get; init; }
    public TimeOnly? PickUp { get; init; }
    public TimedStay? Timing { get; init; }
}
public sealed record BookingPetPreview(Guid Id, string Name, string Species, Guid? PhotoId)
{
    public Guid ItemId { get; init; }
    public string? StayItemStatus { get; init; }
    public bool NeedsIntakeAttention { get; init; }
}
public sealed record StaffChoice(Guid UserId, string Name);
public sealed record RoomChoice(Guid Id, string Code);

/// <summary>Single pricing rule used by search estimates, customer review, submit and Admin confirmation.</summary>
public static class StayPricing
{
    // Current development policy. Persist the amount shown in the accepted quote.
    public const decimal DepositRate = 0.30m;

    public static decimal Deposit(decimal total) => Math.Min(total, decimal.Ceiling(total * DepositRate));

    public static decimal Nightly(decimal baseRate, decimal? additionalRate, bool shared) =>
        shared ? additionalRate ?? baseRate : baseRate;

    public static decimal Total(IEnumerable<StayQuoteLine> lines, int nights) =>
        nights * lines.Sum(x => x.ChargedNightlyRate);

    public static string Fingerprint(Guid customerId, Guid typeId, DateOnly from, DateOnly to,
        IReadOnlyList<StayQuoteLine> lines, TimedStay? timing = null)
    {
        var canonical = new StringBuilder().Append(customerId.ToString("N")).Append('|').Append(typeId.ToString("N"))
            .Append('|').Append(from.ToString("yyyyMMdd", CultureInfo.InvariantCulture))
            .Append('|').Append(to.ToString("yyyyMMdd", CultureInfo.InvariantCulture))
            .Append('|').Append(Deposit(Total(lines, to.DayNumber - from.DayNumber)).ToString(CultureInfo.InvariantCulture));
        if (timing is not null)
            canonical.Append('|').Append(TimedStay.ProratedPricingVersion).Append('|')
                .Append(timing.Start.Ticks).Append('|').Append(timing.End.Ticks);
        foreach (var x in lines.OrderBy(x => x.PetId))
            canonical.Append('|').Append(x.PetId.ToString("N")).Append(':').Append(x.TierId.ToString("N"))
                .Append(':').Append(x.WeightKg.ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(x.BaseNightlyRate.ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(x.ChargedNightlyRate.ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(x.Shared ? '1' : '0').Append(':').Append(x.Rate?.Snapshot());
        if (timing is not null)
            foreach (var x in lines.OrderBy(x => x.PetId))
                canonical.Append('|').Append(x.HourlyRate.ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }

    public static bool Fits(RoomType type, IEnumerable<Pet> pets)
    {
        var group = pets.ToArray();
        return type.IsActive && type.IsPublished && group.Length is >= 1 and <= 10 &&
            group.Length <= type.MaxSlotsPerRoom &&
            group.All(p => p.IsActive && p.Species == type.TargetSpecies &&
                p.WeightKg >= type.MinWeightKg && p.WeightKg <= type.MaxWeightKg) &&
            (type.MaxCombinedWeightKg == null || group.Sum(p => p.WeightKg) <= type.MaxCombinedWeightKg);
    }
}
