using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Configurations;

namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class OwnershipConstraintTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac004_CapB_Arch_B2_Allows_SameOwner_MultiPet_And_Blocks_CrossOwner_Or_ForgedOwner_On_RoomNight()
    {
        var graph = await fixture.SeedIsolatedGraphAsync();
        var stayDate = new DateOnly(2026, 11, 11);
        var checkIn = new DateOnly(2026, 11, 10);
        var checkOut = new DateOnly(2026, 11, 13);
        var now = new DateTime(2026, 10, 31, 4, 30, 0, DateTimeKind.Utc);
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        Guid allocA1Id;
        Guid allocA2Id;
        Guid allocB1Id;

        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var bookingA = new Booking
            {
                BookingCode = $"BK-OWN-A-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                BookingStatus = "CONFIRMED",
                PaymentStatus = "DEPOSIT_PAID",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 1_560_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 1_560_000m,
                RequiredDepositAmount = 500_000m,
                SubmittedAtUtc = now,
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now,
                UpdatedAtUtc = now
            };

            var bookingB = new Booking
            {
                BookingCode = $"BK-OWN-B-{tag}",
                CustomerId = graph.CustomerB.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                BookingStatus = "CONFIRMED",
                PaymentStatus = "DEPOSIT_PAID",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 1_200_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 1_200_000m,
                RequiredDepositAmount = 400_000m,
                SubmittedAtUtc = now,
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now,
                UpdatedAtUtc = now
            };

            db.Bookings.AddRange(bookingA, bookingB);
            await db.SaveChangesAsync();

            var itemA1 = new BookingPetItem
            {
                BookingId = bookingA.Id,
                CustomerId = graph.CustomerA.Id,
                PetId = graph.PetA1.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                RoomShareGroupNo = 1,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 8.50m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "ALLOCATED"
            };

            var itemA2 = new BookingPetItem
            {
                BookingId = bookingA.Id,
                CustomerId = graph.CustomerA.Id,
                PetId = graph.PetA2.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                RoomShareGroupNo = 1,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 5.20m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "ALLOCATED"
            };

            var itemB1 = new BookingPetItem
            {
                BookingId = bookingB.Id,
                CustomerId = graph.CustomerB.Id,
                PetId = graph.PetB1.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                RoomShareGroupNo = 1,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 9.00m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "ALLOCATED"
            };

            db.BookingPetItems.AddRange(itemA1, itemA2, itemB1);
            await db.SaveChangesAsync();

            var allocA1 = new RoomAllocation
            {
                BookingPetItemId = itemA1.Id,
                PetId = graph.PetA1.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 1,
                AllocatedFromDate = checkIn,
                AllocatedToDate = checkOut,
                EffectiveToDate = checkOut,
                AllocationStatus = "ACTIVE",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now
            };

            var allocA2 = new RoomAllocation
            {
                BookingPetItemId = itemA2.Id,
                PetId = graph.PetA2.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 2,
                AllocatedFromDate = checkIn,
                AllocatedToDate = checkOut,
                EffectiveToDate = checkOut,
                AllocationStatus = "ACTIVE",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now
            };

            var allocB1 = new RoomAllocation
            {
                BookingPetItemId = itemB1.Id,
                PetId = graph.PetB1.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 3,
                AllocatedFromDate = checkIn,
                AllocatedToDate = checkOut,
                EffectiveToDate = checkOut,
                AllocationStatus = "ACTIVE",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now
            };

            db.RoomAllocations.AddRange(allocA1, allocA2, allocB1);
            await db.SaveChangesAsync();

            allocA1Id = allocA1.Id;
            allocA2Id = allocA2.Id;
            allocB1Id = allocB1.Id;

            // Positive Option B: CustomerA claims RoomNightOwnership and allocates 2 pets (Slot 1 & Slot 2) on (R201, 2026-11-11)
            db.RoomNightOwnerships.Add(new RoomNightOwnership
            {
                RoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                CustomerId = graph.CustomerA.Id,
                ClaimedAtUtc = now
            });

            db.RoomAllocationNights.AddRange(
                new RoomAllocationNight
                {
                    RoomAllocationId = allocA1Id,
                    RoomId = graph.RoomR201.Id,
                    SlotNumber = 1,
                    PetId = graph.PetA1.Id,
                    CustomerId = graph.CustomerA.Id,
                    AllocatedFromDate = checkIn,
                    AllocatedToDate = checkOut,
                    StayDate = stayDate
                },
                new RoomAllocationNight
                {
                    RoomAllocationId = allocA2Id,
                    RoomId = graph.RoomR201.Id,
                    SlotNumber = 2,
                    PetId = graph.PetA2.Id,
                    CustomerId = graph.CustomerA.Id,
                    AllocatedFromDate = checkIn,
                    AllocatedToDate = checkOut,
                    StayDate = stayDate
                });

            await db.SaveChangesAsync();
        }

        // Negative 1: CustomerB attempting to claim the same (R201, 2026-11-11) fails PK_RoomNightOwnership (2627)
        await using (var dbCrossAnchor = await fixture.CreateAppDbContextAsync())
        {
            dbCrossAnchor.RoomNightOwnerships.Add(new RoomNightOwnership
            {
                RoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                CustomerId = graph.CustomerB.Id,
                ClaimedAtUtc = now
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbCrossAnchor.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Contains(sqlEx.Number, new[] { 2627, 2601 });
            Assert.Contains("PK_RoomNightOwnership", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // Negative 2: PetB1 (CustomerB) attempting to insert Slot 3 on (R201, 2026-11-11) fails FK_Night_RoomNightOwner (547)
        await using (var dbCrossNight = await fixture.CreateAppDbContextAsync())
        {
            dbCrossNight.RoomAllocationNights.Add(new RoomAllocationNight
            {
                RoomAllocationId = allocB1Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 3,
                PetId = graph.PetB1.Id,
                CustomerId = graph.CustomerB.Id,
                AllocatedFromDate = checkIn,
                AllocatedToDate = checkOut,
                StayDate = stayDate
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbCrossNight.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("FK_Night_RoomNightOwner", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // Negative 3: Forging CustomerId = CustomerA on PetB1 fails FK_Night_Pet_Customer (547)
        await using (var dbForgedOwner = await fixture.CreateAppDbContextAsync())
        {
            dbForgedOwner.RoomAllocationNights.Add(new RoomAllocationNight
            {
                RoomAllocationId = allocB1Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 3,
                PetId = graph.PetB1.Id,
                CustomerId = graph.CustomerA.Id,
                AllocatedFromDate = checkIn,
                AllocatedToDate = checkOut,
                StayDate = stayDate
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbForgedOwner.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("FK_Night_Pet_Customer", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac008_Identity_Unique_NormalizedEmail_NotNull_And_SingleRole_Per_User_Are_Enforced_By_SqlServer()
    {
        var user1 = SqlFixture.NewActiveUser("idcheck");
        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            db.Users.Add(user1);
            await db.SaveChangesAsync();

            db.UserRoles.Add(new IdentityUserRole<Guid>
            {
                UserId = user1.Id,
                RoleId = ApplicationRoleConfiguration.CustomerRoleId
            });
            await db.SaveChangesAsync();
        }

        // 1. Duplicate NormalizedEmail fails UX_AspNetUsers_NormalizedEmail
        await using (var dbDupEmail = await fixture.CreateAppDbContextAsync())
        {
            var userDup = SqlFixture.NewActiveUser("iddup");
            userDup.Email = user1.Email;
            userDup.NormalizedEmail = user1.NormalizedEmail;

            dbDupEmail.Users.Add(userDup);
            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbDupEmail.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Contains(sqlEx.Number, new[] { 2601, 2627 });
            Assert.Contains("UX_AspNetUsers_NormalizedEmail", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // 2. NULL NormalizedEmail fails NOT NULL (515) directly at SQL Server engine
        await using (var conn = await fixture.OpenAppConnectionAsync())
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO dbo.AspNetUsers (
                    Id, UserName, NormalizedUserName, Email, NormalizedEmail, EmailConfirmed,
                    SecurityStamp, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount,
                    FullName, AccountStatus, CreatedAtUtc, UpdatedAtUtc
                )
                VALUES (
                    NEWID(), N'nulltest@pethotel.example.com', N'NULLTEST@PETHOTEL.EXAMPLE.COM',
                    N'nulltest@pethotel.example.com', NULL, 1,
                    N'stamp', 0, 0, 1, 0,
                    N'Null Email Test', N'ACTIVE', SYSUTCDATETIME(), SYSUTCDATETIME()
                );
                """;
            var sqlEx = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());
            Assert.Equal(515, sqlEx.Number);
        }

        // 3. Second role for same UserId fails UX_AspNetUserRoles_SingleRole
        await using (var dbSecondRole = await fixture.CreateAppDbContextAsync())
        {
            dbSecondRole.UserRoles.Add(new IdentityUserRole<Guid>
            {
                UserId = user1.Id,
                RoleId = ApplicationRoleConfiguration.StaffRoleId
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbSecondRole.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Contains(sqlEx.Number, new[] { 2601, 2627 });
            Assert.Contains("UX_AspNetUserRoles_SingleRole", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}
