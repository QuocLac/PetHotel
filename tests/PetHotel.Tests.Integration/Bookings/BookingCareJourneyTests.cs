using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Tests.Integration.Bookings;

public sealed class BookingCareJourneyTests
{
    private static readonly DateOnly ArrivalDay = new(2026, 11, 24);
    private static readonly DateOnly DepartureDay = ArrivalDay.AddDays(2);

    [Theory]
    [InlineData("Customer", "Đến lịch gửi bé")]
    [InlineData("Staff", "Đến lịch tiếp nhận")]
    [InlineData("Admin", "Đến lịch tiếp nhận")]
    public void ConfirmedArrivalUsesTheBookedDayAndVietnamTime(string area, string label)
    {
        var journey = Journey("CONFIRMED", [Pet("ALLOCATED")], dropOff: new(6, 30));
        var appointment = Assert.IsType<StayAppointment>(StayAppointment.Next(journey, area));
        Assert.Equal(label, appointment.Label);
        Assert.Equal(ArrivalDay, appointment.Day);
        Assert.Equal(new DateTimeOffset(2026, 11, 23, 23, 30, 0, TimeSpan.Zero), appointment.Target);
        Assert.Null(StayAppointment.Next(journey with { Booking = journey.Booking with { Status = "PENDING" } }, area));
    }

    [Fact]
    public void APartialHandoffKeepsThePickupAppointmentForTheRemainingPet()
    {
        var admitted = new DateTime(2026, 11, 24, 2, 30, 0, DateTimeKind.Utc);
        var handedOver = Pet("CHECKED_OUT", admitted, admitted.AddHours(6));
        var staying = Pet("CHECKED_IN", admitted.AddHours(1));
        var journey = Journey("CHECKED_IN", [handedOver, staying], pickUp: new(17, 45));
        var appointment = Assert.IsType<StayAppointment>(StayAppointment.Next(journey, "Staff"));
        Assert.Equal("Đến lịch bàn giao", appointment.Label);
        Assert.Equal(new DateTimeOffset(2026, 11, 26, 10, 45, 0, TimeSpan.Zero), appointment.Target);
        Assert.Equal(new DateTimeOffset(admitted.AddHours(1)), appointment.StartsAt);
        Assert.Null(StayAppointment.Next(Journey("CHECKED_OUT", [handedOver]), "Staff"));
    }

    [Fact]
    public void MissingPickupTimeShowsTheDateWithoutATarget()
    {
        var staying = Pet("CHECKED_IN", new DateTime(2026, 11, 24, 2, 30, 0, DateTimeKind.Utc));
        var journey = Journey("CHECKED_IN", [staying, Pet("ALLOCATED")]);
        var appointment = Assert.IsType<StayAppointment>(StayAppointment.Next(journey, "Customer"));
        Assert.Equal(DepartureDay, appointment.Day);
        Assert.Equal("Đến lịch đón bé", appointment.Label);
        Assert.Null(appointment.LocalTime);
        Assert.Null(appointment.Target);
    }

    private static BookingCareJourney Journey(string status, BookingCarePet[] pets, TimeOnly? dropOff = null, TimeOnly? pickUp = null) =>
        new(new(Guid.NewGuid(), "BK-QA", Guid.Empty, status, ArrivalDay, DepartureDay, 0, "UNPAID",
            null, null, null, [], DateTime.UnixEpoch) { DropOff = dropOff, PickUp = pickUp }, pets);

    private static BookingCarePet Pet(string status, DateTime? inAt = null, DateTime? outAt = null) =>
        new(new BookingPetPreview(Guid.NewGuid(), "Bé QA", "DOG", null)
            { ItemId = Guid.NewGuid(), StayItemStatus = status }, inAt, outAt, inAt.HasValue ? status : null, []);
}
