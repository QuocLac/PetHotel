using System.ComponentModel.DataAnnotations;
using PetHotel.Infrastructure.Application.Bookings;

namespace PetHotel.Web.Areas.Customer.Models.Bookings;

public sealed class StayBookingForm
{
    [Required] public Guid RoomTypeId { get; set; }
    [Required] public DateOnly From { get; set; }
    [Required] public DateOnly To { get; set; }
    public TimeOnly? DropOff { get; set; }
    public TimeOnly? PickUp { get; set; }
    public TimedStay? Timing => TimedStay.Parse(From, To, DropOff, PickUp);
    public bool ValidTiming => Timing is not null;
    public List<Guid> PetIds { get; set; } = [];
    [StringLength(1000)] public string? Note { get; set; }
    [Required, StringLength(24, MinimumLength = 24)]
    public string SubmissionKey { get; set; } = string.Empty;

    // Populated by the server after a quote review and bound to account/key/pricing via DataProtection.
    [StringLength(4096)] public string? QuoteToken { get; set; }
    public bool PriceAccepted { get; set; }
    [StringLength(40)] public string? Promo { get; set; }
    [StringLength(40)] public string? PublicPromo { get; set; }
    public bool AutoPromotion { get; set; }
    public List<string> AddonKeys { get; set; } = [];
    public Dictionary<string, int> Quantities { get; set; } = [];
    public Dictionary<string, DateOnly?> ServiceDates { get; set; } = [];

    public QuoteOptions? Options()
    {
        var addons = new List<AddonChoice>();
        if (AddonKeys.Count > 30 || AddonKeys.Distinct(StringComparer.Ordinal).Count() != AddonKeys.Count) return null;
        foreach (var key in AddonKeys)
        {
            if (key.Length != 65 || key[32] != ':' ||
                !Guid.TryParseExact(key[..32], "N", out var pet) || !Guid.TryParseExact(key[33..], "N", out var service)) return null;
            addons.Add(new(pet, service, Quantities.GetValueOrDefault(key, 1), ServiceDates.GetValueOrDefault(key)));
        }
        return new(addons, string.IsNullOrWhiteSpace(Promo) ? PublicPromo : Promo) { AutoPromotion = AutoPromotion };
    }
}

public sealed record StayBookingReviewPage(StayBookingForm Form, StayQuote Quote, string Error = "", bool CanSubmit = true);
