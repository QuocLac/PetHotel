namespace PetHotel.Infrastructure.Application.Bookings;

public sealed record BookingCareJourney(BookingView Booking, IReadOnlyList<BookingCarePet> Pets)
{
    public static bool IsTrackable(string status) => status is "PENDING" or "CONFIRMED" or "CHECKED_IN" or "CHECKED_OUT";
}

public sealed record BookingCareUpdate(string Type, string Note, DateTime PerformedAtUtc, bool Shared);

public sealed record BookingCarePet(BookingPetPreview Pet, DateTime? CheckedInAtUtc, DateTime? CheckedOutAtUtc,
    string? StayStatus, IReadOnlyList<BookingCareUpdate> Updates)
{
    public bool IsAwaitingIntake => Pet.StayItemStatus == "ALLOCATED" && CheckedInAtUtc is null;
    public bool IsInCare => CheckedInAtUtc.HasValue && CheckedOutAtUtc is null &&
        StayStatus is "CHECKED_IN" or "INTERRUPTED_MEDICAL";
}
