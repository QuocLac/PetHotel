using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Bookings;

public sealed class BookingExtraRulesTests
{
    [Theory]
    [InlineData("11:59", 0)]
    [InlineData("12:00", 0)]
    [InlineData("12:01", 40_000)]
    [InlineData("13:10", 80_000)]
    [InlineData("14:01", null)]
    [InlineData("15:00", null)]
    public void ActualTimeDoesNotExceedTheConsentedFee(string at, int? amount)
    {
        var accepted = new QuotedFee(Guid.NewGuid(), "Trả muộn", "LATE_CHECKOUT", 2, 40_000);
        var terms = new StayTimeFeeTerms("PER_HOUR", new(12, 0), new(12, 0), new(15, 0));
        Assert.Equal((decimal?)amount, terms.ForActual(accepted, TimeOnly.Parse(at))?.Total);
    }

    [Theory]
    [InlineData("PER_BOOKING_PET", 1, 4, 1)]
    [InlineData("PER_BOOKING_PET", 2, 4, null)]
    [InlineData("PER_NIGHT", 1, 4, 4)]
    [InlineData("PER_NIGHT", 2, 4, null)]
    [InlineData("PER_OCCURRENCE", 3, 4, 3)]
    [InlineData("PER_OCCURRENCE", 11, 4, null)]
    public void BillingUnitControlsQuantity(string unit, int requested, int nights, int? expected) =>
        Assert.Equal(expected, BookingExtraRules.Quantity(unit, requested, nights));

    [Fact]
    public void DiscountNeverExceedsRoomAmountOrConfiguredCap()
    {
        Assert.Equal(70_000m, BookingExtraRules.Discount(new()
        {
            DiscountType = "PERCENTAGE", RatePercent = 10, MaxDiscountCapAmount = 70_000
        }, 850_000));
        Assert.Equal(50_000m, BookingExtraRules.Discount(new()
        {
            DiscountType = "FIXED_AMOUNT", FlatAmountVnd = 100_001
        }, 50_000));
        Assert.Equal(10_000m, BookingExtraRules.Discount(new() { DiscountType = "PERCENTAGE", RatePercent = 10 }, 100_009));
    }

    [Fact]
    public void PublicOfferRankingUsesActualCappedDiscountAndExcludesPrivateCodes()
    {
        var end = new DateTime(2026, 12, 1);
        var rules = new PromotionCode[]
        {
            new() { Code = "PRIVATE", DiscountType = "FIXED_AMOUNT", FlatAmountVnd = 900_000, ValidToUtc = end },
            new() { Code = "PERCENT", IsPubliclyListed = true, DiscountType = "PERCENTAGE", RatePercent = 40,
                MaxDiscountCapAmount = 30_000, ValidToUtc = end },
            new() { Code = "LATER", IsPubliclyListed = true, DiscountType = "FIXED_AMOUNT", FlatAmountVnd = 50_000, ValidToUtc = end.AddDays(1) },
            new() { Code = "EARLIER", IsPubliclyListed = true, DiscountType = "FIXED_AMOUNT", FlatAmountVnd = 50_000, ValidToUtc = end }
        };
        Assert.Equal(new[] { "EARLIER", "LATER", "PERCENT" },
            BookingExtraRules.RankPublicOffers(rules, 200_000).Select(x => x.Code).ToArray());
    }

    [Fact]
    public void OfferUsesExclusiveEndAndChecksStayConstraints()
    {
        var start = new DateTime(2026, 11, 22, 0, 0, 0, DateTimeKind.Utc);
        var rule = new PromotionCode
        {
            ValidFromUtc = start, ValidToUtc = start.AddDays(1), MinBookingSubtotalAmount = 500_000, MinNightsRequired = 2
        };
        Assert.True(BookingExtraRules.Eligible(rule, start, 500_000, 2, false));
        Assert.False(BookingExtraRules.Eligible(rule, start.AddDays(1), 500_000, 2, false));
        Assert.False(BookingExtraRules.Eligible(rule, start, 499_999, 2, false));
        Assert.False(BookingExtraRules.Eligible(rule, start, 500_000, 1, false));
        Assert.False(BookingExtraRules.Eligible(rule, start, 500_000, 2, true));
        rule.AllowOnHolidayDates = true;
        Assert.True(BookingExtraRules.Eligible(rule, start, 500_000, 2, true));
    }
}
