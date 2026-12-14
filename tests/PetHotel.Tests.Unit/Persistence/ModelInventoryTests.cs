using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Configurations;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Tests.Unit.Persistence;

public sealed class ModelInventoryTests
{
    private static AppDbContext CreateDesignTimeContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=metadata-only;Encrypt=False")
            .Options;

        return new AppDbContext(options);
    }

    public static readonly string[] ExpectedTables =
    [
        "BootstrapState",
        "AspNetUsers",
        "AspNetRoles",
        "AspNetUserRoles",
        "AspNetUserLogins",
        "AspNetUserTokens",
        "AspNetUserClaims",
        "AspNetRoleClaims",
        "CustomerProfile",
        "StaffProfile",
        "UserConsentRecord",
        "AuditLog",
        "EmergencyContact",
        "Pet",
        "PetPhoto",
        "PetHealthProfile",
        "PetMedicationInstruction",
        "PetVaccination",
        "RoomType",
        "Amenity",
        "RoomTypeAmenity",
        "RoomTypeMedia",
        "Room",
        "RoomCapacityEvent",
        "RoomMaintenanceBlock",
        "RoomPricingTier",
        "AddonService",
        "RoomTypeAddon",
        "SurchargeRule",
        "Booking",
        "BookingPetItem",
        "BookingAddonItem",
        "BookingChargeLine",
        "RoomAllocation",
        "RoomAllocationNight",
        "BookingStatusHistory",
        "BookingChangeRequest",
        "StayRecord",
        "StayBelongingItem",
        "CareLog",
        "HealthIncident",
        "HealthIncidentActionLog",
        "StayMediaAttachment",
        "PromotionCode",
        "PromotionRedemption",
        "PaymentTransaction",
        "PaymentWebhookInbox",
        "RefundTransaction",
        "ReconciliationRecord",
        "ReconciliationItem",
        "MediaAsset",
        "InAppNotification",
        "EmailDispatchLog",
        "SupportRequest",
        "SupportMessage",
        "SupportConversationRead",
        "StayReview",
        "GroomingReview",
        "ReviewRevision",
        "ReviewReport",
        "ReviewSupportLink",
        "ReviewMedia",
        "ReviewInvitation",
        "ReviewRevisionMedia",
        "HotelProfileSetting",
        "PolicyFaqEntry",
        "RoomNightOwnership",
        "GroomingAppointment",
        "GroomingCapability",
        "GroomingCategory",
        "GroomingChargeAdjustment",
        "GroomingEvent",
        "GroomingLine",
        "GroomingPackageItem",
        "GroomingPayment",
        "GroomingPhoto",
        "GroomingRate",
        "GroomingService",
        "GroomingShift",
        "VnPaySandboxPayment",
        "VnPaySandboxRefund",
        "BusinessPriceProgram",
        "BusinessPriceTarget",
        "CatalogRateRevision",
        "OperatingCost",
        "OperatingCostPayment",
        "RecurringCostPlan",
        "ClosedCostMonth"
    ];

    [Fact]
    public void Model_Has_Expected_Dbo_Tables_And_Zero_Shadow_Properties()
    {
        using var db = CreateDesignTimeContext();
        var entityTypes = db.Model.GetEntityTypes().ToList();

        Assert.Equal(ExpectedTables.Length, entityTypes.Count);

        foreach (var entityType in entityTypes)
        {
            Assert.Equal("dbo", entityType.GetSchema());
            var shadowProps = entityType.GetProperties().Where(p => p.IsShadowProperty()).Select(p => p.Name).ToList();
            Assert.True(
                shadowProps.Count == 0,
                $"Entity {entityType.DisplayName()} has unexpected shadow properties: {string.Join(", ", shadowProps)}");
        }

        var actualTables = entityTypes
            .Select(e => e.GetTableName()!)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToArray();

        var expectedSorted = ExpectedTables.OrderBy(t => t, StringComparer.Ordinal).ToArray();
        Assert.Equal(expectedSorted, actualTables);
        Assert.DoesNotContain("AspNetUserPasskeys", actualTables, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Domain_Pocos_Are_Pure_Classes_Without_Identity_Or_Random_Guid_Constructors()
    {
        var infraAssembly = typeof(AppDbContext).Assembly;
        var domainTypes = infraAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Namespace == "PetHotel.Infrastructure.Domain")
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(80, domainTypes.Count);

        foreach (var type in domainTypes)
        {
            Assert.False(typeof(IdentityUser<Guid>).IsAssignableFrom(type), $"{type.Name} must not inherit IdentityUser.");
            Assert.False(typeof(IdentityRole<Guid>).IsAssignableFrom(type), $"{type.Name} must not inherit IdentityRole.");

            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var propNs = prop.PropertyType.Namespace ?? string.Empty;
                Assert.False(
                    propNs.StartsWith("Microsoft.", StringComparison.Ordinal),
                    $"{type.Name}.{prop.Name} depends on {prop.PropertyType.FullName}.");
            }

            var instance = Activator.CreateInstance(type)!;
            foreach (var guidProp in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType == typeof(Guid)))
            {
                Assert.Equal(Guid.Empty, (Guid)guidProp.GetValue(instance)!);
            }
        }
    }

    [Fact]
    public void Primary_Keys_Match_Expected_Distribution()
    {
        using var db = CreateDesignTimeContext();
        var entityTypes = db.Model.GetEntityTypes().ToList();

        var compositePkTables = new List<string>();
        var bigintIdentityTables = new List<string>();
        var intIdentityTables = new List<string>();
        var singletonIntTables = new List<string>();
        var sharedGuidPkTables = new List<string>();
        var seedConstantGuidTables = new List<string>();
        var autoSequentialGuidTables = new List<string>();

        foreach (var et in entityTypes)
        {
            var pk = et.FindPrimaryKey()!;
            var tableName = et.GetTableName()!;

            if (pk.Properties.Count > 1)
            {
                compositePkTables.Add(tableName);
                continue;
            }

            var prop = pk.Properties[0];
            if (prop.ClrType == typeof(long))
            {
                Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, prop.GetValueGenerationStrategy());
                bigintIdentityTables.Add(tableName);
            }
            else if (prop.ClrType == typeof(int))
            {
                if (prop.GetValueGenerationStrategy() == SqlServerValueGenerationStrategy.IdentityColumn)
                {
                    intIdentityTables.Add(tableName);
                }
                else
                {
                    Assert.Equal(ValueGenerated.Never, prop.ValueGenerated);
                    singletonIntTables.Add(tableName);
                }
            }
            else if (prop.ClrType == typeof(Guid))
            {
                if (prop.IsForeignKey())
                {
                    Assert.Equal(ValueGenerated.Never, prop.ValueGenerated);
                    sharedGuidPkTables.Add(tableName);
                }
                else if (prop.ValueGenerated == ValueGenerated.Never)
                {
                    seedConstantGuidTables.Add(tableName);
                }
                else
                {
                    Assert.Equal(ValueGenerated.OnAdd, prop.ValueGenerated);
                    autoSequentialGuidTables.Add(tableName);
                }
            }
        }

        Assert.Equal(
            ["AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens", "BusinessPriceTarget", "GroomingCapability", "GroomingPackageItem", "ReviewRevisionMedia", "RoomNightOwnership", "RoomTypeAddon", "RoomTypeAmenity", "SupportConversationRead"],
            compositePkTables.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(
            ["AuditLog", "BookingStatusHistory", "RoomAllocationNight", "RoomCapacityEvent", "SupportMessage"],
            bigintIdentityTables.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(
            ["AspNetRoleClaims", "AspNetUserClaims"],
            intIdentityTables.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(
            ["BootstrapState", "HotelProfileSetting"],
            singletonIntTables.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(["PetHealthProfile", "PetPhoto"], sharedGuidPkTables);
        Assert.Equal(
            ["AspNetRoles", "PolicyFaqEntry"],
            seedConstantGuidTables.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(63, autoSequentialGuidTables.Count);
        var costMonth = Assert.Single(entityTypes, x => x.GetTableName() == "ClosedCostMonth");
        Assert.Equal(typeof(DateOnly), Assert.Single(costMonth.FindPrimaryKey()!.Properties).ClrType);
    }

    [Fact]
    public void Monetary_Vnd_And_RatePercent_Columns_Match_Expected_Counts()
    {
        using var db = CreateDesignTimeContext();

        var decimal18_0 = db.Model.GetEntityTypes()
            .SelectMany(et => et.GetProperties().Select(p => (Table: et.GetTableName()!, Column: p.GetColumnName(), Prop: p)))
            .Where(x => x.Prop.ClrType == typeof(decimal) || x.Prop.ClrType == typeof(decimal?))
            .Where(x => x.Prop.GetPrecision() == 18 && x.Prop.GetScale() == 0)
            .ToList();

        // AddTimedRoomStays adds an optional hourly rate to the existing RoomPricingTier table.
        Assert.Equal(41, decimal18_0.Count);
        Assert.Equal(25, decimal18_0.Select(x => x.Table).Distinct(StringComparer.Ordinal).Count());

        var hourlyRate = Assert.Single(decimal18_0.Where(x =>
            x.Table == "RoomPricingTier" && x.Column == "PricePerHourVnd"));
        Assert.Equal(typeof(decimal?), hourlyRate.Prop.ClrType);
        Assert.True(hourlyRate.Prop.IsNullable);

        var rateColumns = db.Model.GetEntityTypes()
            .SelectMany(et => et.GetProperties().Select(p => (Table: et.GetTableName()!, Column: p.GetColumnName(), Prop: p)))
            .Where(x => x.Column == "RatePercent")
            .ToList();

        Assert.Equal(2, rateColumns.Count);
        foreach (var rc in rateColumns)
        {
            Assert.Equal(5, rc.Prop.GetPrecision());
            Assert.Equal(2, rc.Prop.GetScale());
        }
    }

    [Fact]
    public void Foreign_Keys_Match_Cascade_Whitelist_User_Fks_And_Zero_Redundant_Transitive_Fks()
    {
        using var db = CreateDesignTimeContext();
        var allFks = db.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToList();

        var cascadeFks = allFks.Where(fk => fk.DeleteBehavior == DeleteBehavior.Cascade).ToList();
        Assert.Equal(8, cascadeFks.Count);

        var nonCascadeFks = allFks.Where(fk => fk.DeleteBehavior != DeleteBehavior.Cascade).ToList();
        Assert.All(nonCascadeFks, fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));

        var userFks = allFks.Where(fk => fk.PrincipalEntityType.GetTableName() == "AspNetUsers").ToList();
        Assert.Equal(63, userFks.Count);
        Assert.Contains(userFks, fk => fk.GetConstraintName() == "FK_Booking_ResponsibleStaffUser" &&
            fk.DeclaringEntityType.GetTableName() == "Booking" &&
            fk.Properties.Single().Name == "ResponsibleStaffUserId" && !fk.IsRequired);

        // PR2-08 anti-redundant FK assertions
        var nightFks = db.Model.GetEntityTypes().Single(e => e.GetTableName() == "RoomAllocationNight").GetForeignKeys().ToList();
        Assert.Equal(3, nightFks.Count);
        Assert.Equal(
            ["FK_Night_Allocation", "FK_Night_Pet_Customer", "FK_Night_RoomNightOwner"],
            nightFks.Select(f => f.GetConstraintName()!).OrderBy(x => x, StringComparer.Ordinal).ToArray());

        var bclFks = db.Model.GetEntityTypes().Single(e => e.GetTableName() == "BookingChargeLine").GetForeignKeys().ToList();
        Assert.Contains(bclFks, f => f.GetConstraintName() == "FK_BookingChargeLine_PhysicalRoom");
        Assert.Contains(bclFks, f => f.GetConstraintName() == "FK_BookingChargeLine_Supersedes_SameBooking" && f.Properties.Count == 2);
        Assert.DoesNotContain(bclFks, f => f.PrincipalEntityType.GetTableName() == "BookingChargeLine" && f.Properties.Count == 1);
    }

    [Fact]
    public void Canonical_M1_To_M6_And_C2_Seed_Contracts_Are_Exact()
    {
        using var db = CreateDesignTimeContext();

        var rno = db.Model.GetEntityTypes().Single(e => e.GetTableName() == "RoomNightOwnership");
        Assert.Equal(
            ["ClaimedAtUtc", "CustomerId", "RoomId", "StayDate"],
            rno.GetProperties().Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal("PK_RoomNightOwnership", rno.FindPrimaryKey()!.GetName());
        Assert.Contains(rno.GetKeys(), k => !k.IsPrimaryKey() && k.GetName() == "AK_RoomNightOwnership_Owner");
        Assert.Contains(rno.GetIndexes(), i => i.GetDatabaseName() == "IX_RoomNightOwnership_Customer_Date");

        var booking = db.Model.GetEntityTypes().Single(e => e.GetTableName() == "Booking");
        Assert.DoesNotContain(booking.GetProperties(), p => p.Name == "ApprovedAtUtc");

        var designModel = db.GetService<IDesignTimeModel>().Model;

        // C2 seed checks via design-time model
        var roleSeeds = designModel.FindEntityType(typeof(ApplicationRole))!.GetSeedData().ToList();
        Assert.Equal(3, roleSeeds.Count);

        var userSeeds = designModel.FindEntityType(typeof(ApplicationUser))!.GetSeedData().ToList();
        Assert.Empty(userSeeds);

        var hotelSeeds = designModel.GetEntityTypes().Single(e => e.GetTableName() == "HotelProfileSetting").GetSeedData().ToList();
        Assert.Single(hotelSeeds);
        Assert.Equal(1, hotelSeeds[0]["Id"]);
        Assert.Equal("Pet Hotel Saigon — Khách sạn & Chăm sóc Nội trú Thú cưng", hotelSeeds[0]["HotelName"]);

        var policySeeds = designModel.GetEntityTypes().Single(e => e.GetTableName() == "PolicyFaqEntry").GetSeedData().ToList();
        Assert.Equal(2, policySeeds.Count);
        Assert.Equal(1568, PolicyFaqEntryConfiguration.PrivacyPolicyV1Body.Length);
        Assert.Equal(979, PolicyFaqEntryConfiguration.MarketingConsentTermsV1Body.Length);
        Assert.DoesNotContain("\r", PolicyFaqEntryConfiguration.PrivacyPolicyV1Body, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", PolicyFaqEntryConfiguration.MarketingConsentTermsV1Body, StringComparison.Ordinal);

        // Canonical CHECK constraints present on design-time model (including exact signed C2 names)
        var allCheckNames = designModel.GetEntityTypes()
            .SelectMany(e => e.GetCheckConstraints())
            .Select(c => c.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("CK_BookingChargeLine_RoomNightContract", allCheckNames);
        Assert.Contains("CK_RoomAllocation_StatusLifecycle", allCheckNames);
        Assert.Contains("CK_RoomAllocation_Slot", allCheckNames);
        Assert.Contains("CK_Night_InRange", allCheckNames);
        Assert.Contains("CK_AspNetRoles_SystemCatalog", allCheckNames);
        Assert.DoesNotContain("CK_AspNetRoles_SystemRoles", allCheckNames);
        Assert.Contains("CK_HotelProfileSetting_Singleton", allCheckNames);
        Assert.Contains("CK_HotelProfileSetting_GeoBounds", allCheckNames);
        Assert.DoesNotContain("CK_HotelProfileSetting_Coordinates", allCheckNames);
        Assert.Contains("CK_PolicyFaqEntry_ContentType", allCheckNames);
        Assert.Contains("CK_PolicyFaqEntry_CurrentMustBePublished", allCheckNames);
        Assert.Contains("CK_UserConsent_PolicyCodeMatch", allCheckNames);

        Assert.Contains("CK_StayReview_RevisionNumbers", allCheckNames);
        Assert.Contains("CK_ReviewRevision_ExactlyOneRoot", allCheckNames);
        Assert.Contains("CK_GroomingReview_RevisionNumbers", allCheckNames);

        // Snapshot sync check
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
