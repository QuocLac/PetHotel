using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Grooming;

namespace PetHotel.Web.Models.Grooming;

// Shared presentation model; quoting and package validation stay in the application layer.
public sealed record GroomingServiceCard(GroomingService Service, string? BookingHref = null, bool Selected = false)
{
    private const string LegacyCare = "/images/design-demo/grooming-care.jpg";
    private const string LegacyBath = "/images/mypet/mypet-spa-01-hydro-wellness.jpg";
    private const string LegacyCat = "/images/mypet/mypet-spa-04-cat-conservatory.jpg";
    private const string SpaImages = "/images/mypet/spa/";

    // The stable staging offer IDs match the initial catalog without rewriting stored selections.
    private static readonly Dictionary<Guid, (string Legacy, string File)> InitialCover = new()
    {
        [new("2d5aee2e-8944-99d7-1754-7995f78caaae")] = (LegacyBath, "bath.jpg"),
        [new("268862b5-a4a6-6a88-160b-a8c716373087")] = (LegacyCare, "deshed.jpg"),
        [new("68a4ddac-ed05-dc86-725d-fb1b472d0d96")] = (LegacyCat, "cat-care.jpg"),
        [new("50b2a0e1-8967-5002-3df0-e54f1e787089")] = (LegacyCare, "nails.jpg"),
        [new("1471bcb4-99d4-f3b2-e0ff-c121add4ccc0")] = (LegacyCare, "trim.jpg"),
        [new("44383a6e-1620-412c-ff46-6c153e8cdef2")] = (LegacyCat, "ears.jpg"),
        [new("a880f951-d3da-c7e0-80f5-c0b762d7e906")] = (LegacyCat, "cat-comfort.jpg"),
        [new("37c70888-b3cc-9070-4689-9906c37040e7")] = (LegacyBath, "fresh-clean.jpg"),
        [new("e631071f-db57-74ca-4896-12cfc648d75f")] = (LegacyCare, "signature.jpg")
    };

    public bool BookingMode => BookingHref is null;
    public GroomingRate[] Rates => Service.Rates.Where(r => r.IsActive).ToArray();
    public string? SelectedCover => InitialCover.TryGetValue(Service.Id, out var initial) && Service.CoverPath == initial.Legacy
        ? SpaImages + initial.File : Service.CoverPath;
    public string Cover => SelectedCover is { } path && SqlGroomingCatalog.Covers.ContainsKey(path) ? path : FallbackCover;
    public string FallbackCover => Rates is { Length: > 0 } rates && rates.All(r => r.Species == "CAT")
        ? SpaImages + "cat-care.jpg" : LegacyCare;
    public string Price
    {
        get
        {
            var rates = Rates;
            if (rates.Length == 0) return "Liên hệ";
            var min = rates.Min(r => r.Price);
            return (min == rates.Max(r => r.Price) ? "" : "Từ ") + GroomingDisplay.Money(min);
        }
    }
    public string PriceRange
    {
        get
        {
            var rates = Rates;
            if (rates.Length == 0) return "Liên hệ";
            var min = rates.Min(r => r.Price);
            var max = rates.Max(r => r.Price);
            return min == max ? GroomingDisplay.Money(min) : $"{GroomingDisplay.Money(min)} – {GroomingDisplay.Money(max)}";
        }
    }
    public string Duration
    {
        get
        {
            var rates = Rates;
            if (rates.Length == 0) return "Theo tư vấn";
            var min = rates.Min(r => r.Minutes);
            var max = rates.Max(r => r.Minutes);
            return min == max ? $"{min} phút" : $"{min}–{max} phút";
        }
    }
    public string Species => string.Join(" · ", Rates.Select(r => r.Species).Distinct().OrderBy(x => x == "DOG" ? 0 : 1).Select(GroomingDisplay.Species));
    public string Description => string.IsNullOrWhiteSpace(Service.Description)
        ? "Chăm sóc phù hợp với loài, cân nặng và tình trạng bộ lông của bé." : Service.Description;
    public string DialogId => $"groom-service-{Service.Id:N}";
}
