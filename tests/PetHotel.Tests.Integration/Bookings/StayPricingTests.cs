using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Configurations;

namespace PetHotel.Tests.Integration.Bookings;

public sealed class StayPricingTests
{
    [Fact]
    public void AdditionalPetRateAndMultiPetNightTotalUseSharedTier()
    {
        Assert.Equal(120_000m, StayPricing.Nightly(400_000m, 120_000m, true));
        Assert.Equal(400_000m, StayPricing.Nightly(400_000m, 120_000m, false));
        Assert.Equal(400_000m, StayPricing.Nightly(400_000m, null, true));
        var lines = new[]
        {
            new StayQuoteLine(Guid.NewGuid(), "Mochi", "DOG", 8.5m, Guid.NewGuid(), 400_000m, 400_000m, false),
            new StayQuoteLine(Guid.NewGuid(), "Boba", "DOG", 5.2m, Guid.NewGuid(), 400_000m, 120_000m, true)
        };
        Assert.Equal(1_560_000m, StayPricing.Total(lines, 3));
    }

    [Fact]
    public void QuoteFingerprintChangesWhenDatesPetTierOrAdditionalRateChanges()
    {
        var owner = Guid.NewGuid(); var type = Guid.NewGuid();
        var pet = Guid.NewGuid(); var tier = Guid.NewGuid();
        var a = new StayQuoteLine(pet, "Bé", "DOG", 5m, tier, 400_000m, 120_000m, true);
        var begin = new DateOnly(2027, 1, 10); var end = begin.AddDays(2);
        string Fingerprint(StayQuoteLine x, DateOnly to) =>
            StayPricing.Fingerprint(owner, type, begin, to, [x]);
        Assert.Equal(Fingerprint(a, end), Fingerprint(a, end));
        Assert.NotEqual(Fingerprint(a, end), Fingerprint(a with { ChargedNightlyRate = 150_000m }, end));
        Assert.NotEqual(Fingerprint(a, end), Fingerprint(a with { TierId = Guid.NewGuid() }, end));
        Assert.NotEqual(Fingerprint(a, end), Fingerprint(a with { PetId = Guid.NewGuid() }, end));
        Assert.NotEqual(Fingerprint(a, end), Fingerprint(a, end.AddDays(1)));
    }

    [Fact]
    public void RoomConstraintsEnforceSpeciesCapacityCombinedWeightAndActiveState()
    {
        var owner = Guid.NewGuid();
        var type = new RoomType { TargetSpecies = "DOG", IsPublished = true, IsActive = true,
            MinWeightKg = 1m, MaxWeightKg = 20m, MaxSlotsPerRoom = 2, MaxCombinedWeightKg = 12m };
        var first = new Pet { CustomerId = owner, Species = "DOG", WeightKg = 5m, IsActive = true };
        var second = new Pet { CustomerId = owner, Species = "DOG", WeightKg = 6m, IsActive = true };
        Assert.True(StayPricing.Fits(type, [first, second]));
        second.WeightKg = 8m;
        Assert.False(StayPricing.Fits(type, [first, second]));
        second.WeightKg = 6m; second.Species = "CAT";
        Assert.False(StayPricing.Fits(type, [first, second]));
        second.Species = "DOG"; type.IsPublished = false;
        Assert.False(StayPricing.Fits(type, [first, second]));
    }

    [Fact]
    public void BookingAndChargeLineModelPreserveNonHoldingPendingAndSingleActiveChargeLifecycle()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(
            "Server=127.0.0.1,1;Database=PetHotelNotConnected;Encrypt=True;TrustServerCertificate=True").Options);
        var booking = db.Model.FindEntityType(typeof(Booking))!;
        var fk = booking.GetForeignKeys().Single(x => x.Properties.Any(p => p.Name == "ResponsibleStaffUserId"));
        Assert.False(fk.IsRequired);
        Assert.Equal(typeof(PetHotel.Infrastructure.Persistence.Identity.ApplicationUser), fk.PrincipalEntityType.ClrType);
        var ownership = db.Model.FindEntityType(typeof(RoomNightOwnership))!;
        Assert.Equal(2, ownership.FindPrimaryKey()!.Properties.Count);
        var night = db.Model.FindEntityType(typeof(RoomAllocationNight))!;
        Assert.Contains(night.GetIndexes(), x => x.Properties.Select(p => p.Name)
            .SequenceEqual(["RoomId", "SlotNumber", "StayDate"]) && x.IsUnique);
        var charge = db.Model.FindEntityType(typeof(BookingChargeLine))!;
        Assert.Contains(charge.GetIndexes(), x => x.IsUnique &&
            x.GetDatabaseName() == "UX_BookingChargeLine_SingleActiveBasePerRoomNight");
        Assert.Equal("PENDING", new Booking().BookingStatus);
        Assert.Equal("UNPAID", new Booking().PaymentStatus);
    }
}
