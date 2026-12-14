using PetHotel.Infrastructure.Application.Bookings;

namespace PetHotel.Tests.Unit.Bookings;

public sealed class TimedStayTests
{
    private static readonly DateTime Arrival = new(2026, 12, 12, 15, 0, 0);

    [Theory]
    [InlineData(90, 45000)]
    [InlineData(480, 240000)]
    [InlineData(1439, 240000)]
    [InlineData(1440, 240000)]
    [InlineData(1500, 250000)]
    [InlineData(2640, 440000)]
    [InlineData(2760, 460000)]
    [InlineData(2880, 480000)]
    public void PricesElapsedMinutesWithIndependentHourlyAndDailyRates(int minutes, int amount)
    {
        var stay = new TimedStay(Arrival, Arrival.AddMinutes(minutes));
        Assert.Equal(amount, stay.Price(240_000, 30_000));
    }

    [Fact]
    public void PricesFortySixHoursUsingTheDailyRateAndKeepsOldQuotesCompatible()
    {
        var start = new DateTime(2026, 11, 26, 10, 0, 0);
        var stay = new TimedStay(start, new(2026, 11, 28, 8, 0, 0));
        Assert.Equal("1 ngày 22 giờ", stay.DurationText);
        Assert.Equal(383_333m, stay.Price(200_000m, 50_000m));
        Assert.Equal(400_000m, stay.LegacyPrice(200_000m, 50_000m));
        Assert.Equal(16_667m, new TimedStay(start, start.AddHours(2)).Price(200_000m, TimedStay.HourlyRate(200_000m, null)));
    }

    [Fact]
    public void SameDayAndCrossMidnightIntervalsRetainTheActualPickUpTime()
    {
        var day = DateOnly.FromDateTime(Arrival);
        var sameDay = Assert.IsType<TimedStay>(TimedStay.Parse(day, day, new(15, 0), new(18, 0)));
        var midnight = Assert.IsType<TimedStay>(TimedStay.Parse(day, day.AddDays(1), new(23, 0), new(0, 0)));
        Assert.Equal(day, sameDay.DepartureDate);
        Assert.Equal(day.AddDays(1), sameDay.InventoryEnd);
        Assert.Equal(day.AddDays(1), midnight.InventoryEnd);
        Assert.Equal(60, midnight.MinutesOn(day));
        Assert.Equal(0, midnight.MinutesOn(day.AddDays(1)));
        Assert.Null(TimedStay.Parse(day, day, new(15, 0), new(15, 0)));
    }

    [Fact]
    public void ASecondBookingCanStartAtTheExactEndOfThePreviousInterval()
    {
        var stay = new TimedStay(Arrival, Arrival.AddHours(3));
        Assert.True(stay.Overlaps(stay.End.AddMinutes(-1), stay.End.AddHours(1)));
        Assert.False(stay.Overlaps(stay.End, stay.End.AddHours(1)));
        Assert.False(stay.Overlaps(stay.Start.AddHours(-1), stay.Start));
    }
}
