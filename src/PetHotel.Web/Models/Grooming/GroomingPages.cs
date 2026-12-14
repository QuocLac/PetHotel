using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Web.Models.Grooming;

public sealed record GroomingBookingPage(GroomingForm Form, GroomingPet[] Pets, GroomingService[] Offers,
    GroomingQuote? Quote, GroomingSlot[] Slots, string? Error);
public sealed record GroomingDetailPage(GroomingDetail Detail, string Role, string Root, string? Error,
    DateOnly ScheduleDate, GroomingSlot[] Slots);
public sealed record GroomingHotelPage(Guid? BookingId, GroomingHotelOption[] Choices, GroomingStaff[] Staff, string? Error);

public sealed record GroomingOfferEditor(GroomingSettings Settings, GroomingService? Offer);
public sealed record GroomingRateEditor(Guid ServiceId, GroomingRate? Rate);
