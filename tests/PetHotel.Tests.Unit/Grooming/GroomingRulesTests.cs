using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Grooming;

public sealed class GroomingRulesTests
{
    [Fact]
    public void RateWeightBracketsAreHalfOpen()
    {
        var light = new GroomingRate { Species = "DOG", Coat = "SHORT", FromKg = 0, UnderKg = 5 };
        var heavy = new GroomingRate { Species = "DOG", Coat = "SHORT", FromKg = 5 };
        Assert.True(GroomingRules.Fits(light, "DOG", "SHORT", 4.99m));
        Assert.False(GroomingRules.Fits(light, "DOG", "SHORT", 5));
        Assert.True(GroomingRules.Fits(heavy, "DOG", "SHORT", 5));
        Assert.False(GroomingRules.Fits(heavy, "CAT", "SHORT", 5));
        Assert.False(GroomingRules.Fits(heavy, "DOG", "LONG", 5));
    }

    [Fact]
    public void ReservedWindowIncludesBufferAndEndsWithoutOverlappingNextSlot()
    {
        var start = new DateTime(2026, 11, 25, 9, 0, 0);
        var quote = new GroomingQuote(new(Guid.NewGuid(), "Mochi", "DOG", 5),
            [new GroomingLine { Minutes = 60, BufferMinutes = 15 }]);
        var end = start.AddMinutes(quote.ReservedMinutes);
        Assert.True(GroomingRules.Overlaps(start, end, start.AddMinutes(60), end.AddMinutes(5)));
        Assert.False(GroomingRules.Overlaps(start, end, end, end.AddMinutes(15)));
        Assert.Equal(start, GroomingRules.InVietnam(GroomingRules.Utc(start)));
        Assert.Equal(2, GroomingRules.Utc(start).Hour);
    }

    [Fact]
    public void LifecycleRejectsSkippingIntakeAndFinishingAnInterruptedAppointment()
    {
        Assert.False(GroomingRules.CanMove(GroomingStatus.Confirmed, GroomingStatus.InProgress));
        Assert.True(GroomingRules.CanMove(GroomingStatus.CheckedIn, GroomingStatus.Interrupted));
        Assert.False(GroomingRules.CanMove(GroomingStatus.Interrupted, GroomingStatus.Completed));
        Assert.True(GroomingRules.CanMove(GroomingStatus.ReadyForPickup, GroomingStatus.Completed));
    }

    [Fact]
    public void PriceSnapshotPreservesPackageComponentsAndHistoricalPrice()
    {
        var offer = new GroomingService { Id = Guid.NewGuid(), Name = "Spa", IsPackage = true };
        offer.Components.Add(new() { Service = new() { Name = "Tắm" } });
        var rate = new GroomingRate { Id = Guid.NewGuid(), Price = 160_000, Minutes = 60, BufferMinutes = 10 };
        var snapshot = GroomingRules.Snapshot(offer, rate);
        offer.Name = "Spa Plus";
        rate.Price = 200_000;
        Assert.Equal("Spa", snapshot.Name);
        Assert.Equal("Tắm", snapshot.Components);
        Assert.Equal(160_000, snapshot.Price);
        Assert.True(snapshot.IsPackage);
    }

    [Fact]
    public void ReductionsAndMoneyMovementRemainIndependent()
    {
        var appointment = new GroomingAppointment
        {
            FinalAmount = 300_000,
            Adjustments = [new() { Reduction = 50_000 }]
        };
        var pendingRefund = new GroomingDetail(appointment, null, null, null, [], [], 300_000, 0);
        Assert.Equal(250_000, pendingRefund.AmountDue);
        Assert.Equal(50_000, pendingRefund.Overpaid);
        var refunded = pendingRefund with { Received = 250_000 };
        Assert.Equal(0, refunded.Outstanding);
        Assert.Equal(0, refunded.Overpaid);
        Assert.Equal(300_000, appointment.FinalAmount);
    }
}
