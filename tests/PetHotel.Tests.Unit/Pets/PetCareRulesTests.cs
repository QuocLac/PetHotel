using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Pets;

public sealed class PetCareRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 21);
    private static readonly DateOnly Checkout = Today.AddDays(2);

    [Fact]
    public void VaccineRequiresVerifiedSourceAndValidityThroughCheckoutInclusive()
    {
        var dose = Dose(Checkout);
        Assert.Equal("READY", PetCarePolicy.Check("DHPP", [dose], new HashSet<Guid>(), Today, Checkout).Status);
        dose.ExpiresOnDate = Checkout.AddDays(-1);
        Assert.Equal("EXPIRES_BEFORE_CHECKOUT", PetCarePolicy.Check("DHPP", [dose], new HashSet<Guid>(), Today, Checkout).Status);
        dose.ExpiresOnDate = null;
        Assert.Equal("NO_EXPIRY", PetCarePolicy.Check("DHPP", [dose], new HashSet<Guid>(), Today, Checkout).Status);
        dose.ExpiresOnDate = Checkout;
        dose.VerificationSource = "CERTIFICATE";
        dose.CertificateMediaAssetId = Guid.NewGuid();
        Assert.Equal("UNVERIFIED", PetCarePolicy.Check("DHPP", [dose], new HashSet<Guid>(), Today, Checkout).Status);
        Assert.Equal("READY", PetCarePolicy.Check("DHPP", [dose], new HashSet<Guid> { dose.CertificateMediaAssetId.Value }, Today, Checkout).Status);
        dose.VerifiedAtUtc = null;
        Assert.Equal("UNVERIFIED", PetCarePolicy.Check("DHPP", [dose], new HashSet<Guid> { dose.CertificateMediaAssetId.Value }, Today, Checkout).Status);
    }

    [Fact]
    public void SpeciesConfigurationCanonicalizesAliasesAndRequiresValidPolicy()
    {
        var policy = new PetCarePolicy { RequiredVaccines = new()
        {
            ["DOG"] = ["dapp", "DHPP", "RABIES"],
            ["CAT"] = ["FVRCP", "!!!"]
        }};
        Assert.Equal(new[] { "DHPP", "RABIES" }, policy.ForSpecies("DOG"));
        Assert.Empty(policy.ForSpecies("CAT"));
        Assert.Empty(policy.ForSpecies("OTHER"));
    }

    [Fact]
    public void AdmissionHoursUseVietnamDayAndSharedRoomLimit()
    {
        var beforeMidnight = new DateTimeOffset(2026, 11, 20, 16, 59, 0, TimeSpan.Zero);
        Assert.Equal(Today.AddDays(-1), PetRules.BusinessDay(beforeMidnight));
        Assert.Equal(Today, PetRules.BusinessDay(beforeMidnight.AddMinutes(1)));
        var room = new Room { SlotCapacity = 2 };
        var type = new RoomType { TargetSpecies = "DOG", MaxWeightKg = 12, MaxCombinedWeightKg = 16, MaxSlotsPerRoom = 3 };
        Assert.True(AdmissionRules.CapacityFits(room, type, "DOG", 8.50m, [7.50m]));
        Assert.False(AdmissionRules.CapacityFits(room, type, "DOG", 8.51m, [7.50m]));
        Assert.False(AdmissionRules.CapacityFits(room, type, "DOG", 8m, [3m, 2m]));
        Assert.False(AdmissionRules.CapacityFits(room, type, "CAT", 8m, []));
    }

    [Fact]
    public void HealthHoldAndDateOrEvidenceCannotBeBypassedByCompatibleWeight()
    {
        Assert.NotNull(AdmissionRules.Block(Today, Today, "REVIEW", true, true, true, true));
        Assert.NotNull(AdmissionRules.Block(Today, Today.AddDays(1), "CLEAR", true, true, true, true));
        Assert.NotNull(AdmissionRules.Block(Today, Today, "CLEAR", false, true, true, true));
        Assert.NotNull(AdmissionRules.Block(Today, Today, "CLEAR", true, false, true, true));
        Assert.NotNull(AdmissionRules.Block(Today, Today, "CLEAR", true, true, false, true));
        Assert.NotNull(AdmissionRules.Block(Today, Today, "CLEAR", true, true, true, false));
        Assert.Null(AdmissionRules.Block(Today, Today, "CLEAR", true, true, true, true));
    }

    private static PetVaccination Dose(DateOnly deadline) => new()
    {
        VaccineTypeCode = "DAPP", AdministeredDate = Today.AddMonths(-2), ExpiresOnDate = deadline,
        VerificationStatus = "VERIFIED", VerificationSource = "PAPER", VerifiedAtUtc = DateTime.UtcNow,
        VerifiedByStaffUserId = Guid.NewGuid()
    };
}
