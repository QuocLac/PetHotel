using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Models.Bookings;

public sealed record StayAppointment(string Label, DateOnly Day, TimeOnly? LocalTime, DateTimeOffset? StartsAt,
    DateTimeOffset? Target, string PastLabel)
{
    public static StayAppointment? Next(BookingCareJourney journey, string area)
    {
        var booking = journey.Booking;
        var active = journey.Pets.Where(p => p.IsInCare).ToArray();
        if ((booking.Status is "CONFIRMED" or "CHECKED_IN") && active.Length == 0 && journey.Pets.Any(p => p.IsAwaitingIntake))
        {
            var arrival = AsUtc(booking.From, booking.DropOff);
            return new(area == "Customer" ? "Đến lịch gửi bé" : "Đến lịch tiếp nhận", booking.From,
                booking.DropOff, arrival?.AddHours(-24), arrival, "Đã đến giờ hẹn tiếp nhận");
        }
        if (booking.Status != "CHECKED_IN" || active.Length == 0) return null;
        var started = active.Min(p => DateTime.SpecifyKind(p.CheckedInAtUtc!.Value, DateTimeKind.Utc));
        return new(area == "Customer" ? "Đến lịch đón bé" : "Đến lịch bàn giao", booking.To, booking.PickUp, started,
            AsUtc(booking.To, booking.PickUp), area == "Customer" ? "Đã đến giờ hẹn đón bé" : "Đã đến giờ hẹn bàn giao");
    }

    private static DateTimeOffset? AsUtc(DateOnly day, TimeOnly? time) => time is { } local
        ? new DateTimeOffset(day.ToDateTime(local), TimeSpan.FromHours(7)).ToUniversalTime()
        : null;
}

public sealed record StayJourneyPage(BookingCareJourney Journey, string Area)
{
    public BookingView Booking => Journey.Booking;
    public string Status(BookingCarePet pet) => pet.CheckedOutAtUtc.HasValue ? "Đã bàn giao"
        : pet.StayStatus == "INTERRUPTED_MEDICAL" && Area != "Customer" ? "Cần điều phối"
        : pet.IsInCare ? "Đang lưu trú"
        : pet.Pet.NeedsIntakeAttention ? "Cần điều phối tiếp nhận"
        : pet.IsAwaitingIntake ? "Chờ tiếp nhận"
        : "Chờ xác nhận lịch";

    public string CareUrl(BookingCarePet pet) => $"/{Area}/Bookings/{Booking.Id}/Care/{pet.Pet.ItemId}";

    public static string Timestamp(DateTime utc) => PaymentDisplay.Time(utc);
}
