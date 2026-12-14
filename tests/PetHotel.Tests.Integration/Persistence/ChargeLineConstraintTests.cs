using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class ChargeLineConstraintTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac006_And_Ac007_Price_B_Physical_Filtered_Uniques_3Branch_Check_And_SameBooking_Supersedes_Are_Enforced()
    {
        var graph = await fixture.SeedIsolatedGraphAsync();
        var stayDate = new DateOnly(2026, 11, 11);
        var checkIn = new DateOnly(2026, 11, 11);
        var checkOut = new DateOnly(2026, 11, 12);
        var now = new DateTime(2026, 10, 31, 5, 0, 0, DateTimeKind.Utc);
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        Guid booking1Id;
        Guid booking2Id;
        Guid booking3Id;
        Guid item1Id;
        Guid item2Id;
        Guid item3Id;
        Guid baseLineB1Id;
        Guid sharedLineB2Id;

        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            // Dedicated 3rd pet for CustomerA with zero active charge lines on stayDate so Negative 1
            // isolates UX_BookingChargeLine_SingleActiveBasePerRoomNight without colliding on UX_BookingChargeLine_SingleActiveRoomRatePerPetNight
            var petA3 = new Pet
            {
                CustomerId = graph.CustomerA.Id,
                PetCode = $"PET-A3-{tag}",
                Name = "Matcha",
                NormalizedName = "MATCHA",
                Species = "DOG",
                Breed = "Pug",
                Sex = "MALE",
                WeightKg = 6.40m,
                IsNeutered = true,
                CoatColor = "Kem",
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Pets.Add(petA3);
            await db.SaveChangesAsync();

            var b1 = new Booking
            {
                BookingCode = $"BK-CHG1-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                BookingStatus = "CONFIRMED",
                PaymentStatus = "PAID_IN_FULL",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 400_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 400_000m,
                RequiredDepositAmount = 200_000m,
                SubmittedAtUtc = now,
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now,
                UpdatedAtUtc = now
            };

            var b2 = new Booking
            {
                BookingCode = $"BK-CHG2-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                BookingStatus = "CONFIRMED",
                PaymentStatus = "UNPAID",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 120_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 120_000m,
                RequiredDepositAmount = 60_000m,
                SubmittedAtUtc = now.AddMinutes(5),
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now.AddMinutes(5),
                UpdatedAtUtc = now.AddMinutes(5)
            };

            var b3 = new Booking
            {
                BookingCode = $"BK-CHG3-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                BookingStatus = "CONFIRMED",
                PaymentStatus = "UNPAID",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 400_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 400_000m,
                RequiredDepositAmount = 200_000m,
                SubmittedAtUtc = now.AddMinutes(6),
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now.AddMinutes(6),
                UpdatedAtUtc = now.AddMinutes(6)
            };

            db.Bookings.AddRange(b1, b2, b3);
            await db.SaveChangesAsync();
            booking1Id = b1.Id;
            booking2Id = b2.Id;
            booking3Id = b3.Id;

            var p1 = new BookingPetItem
            {
                BookingId = booking1Id,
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

            var p2 = new BookingPetItem
            {
                BookingId = booking2Id,
                CustomerId = graph.CustomerA.Id,
                PetId = graph.PetA2.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                RoomShareGroupNo = 1,
                TargetSharedRoomId = graph.RoomR201.Id,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 5.20m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "ALLOCATED"
            };

            var p3 = new BookingPetItem
            {
                BookingId = booking3Id,
                CustomerId = graph.CustomerA.Id,
                PetId = petA3.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                RoomShareGroupNo = 1,
                TargetSharedRoomId = graph.RoomR201.Id,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 6.40m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "ALLOCATED"
            };

            db.BookingPetItems.AddRange(p1, p2, p3);
            await db.SaveChangesAsync();
            item1Id = p1.Id;
            item2Id = p2.Id;
            item3Id = p3.Id;

            // AC-DBA-007 Branch 1: Valid INITIAL_QUOTE room line (PhysicalRoomId NULL, StayDate NULL) superseded before CONFIRMATION
            var quoteLine = new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = item1Id,
                PhysicalRoomId = null,
                StayDate = null,
                LineType = "ROOM_BASE",
                Description = "Initial quote preview",
                Quantity = 1m,
                UnitAmount = 400_000m,
                LineAmount = 400_000m,
                IsActive = false,
                CreatedStage = "INITIAL_QUOTE",
                CreatedByUserId = graph.CustomerAUser.Id,
                CreatedAtUtc = now,
                SupersededAtUtc = now.AddMinutes(1),
                PricingMutationKey = $"mut-quote-{tag}"
            };

            // AC-DBA-006 + AC-DBA-007 Branch 2: Active ROOM_BASE (400k) on B1 + Active ROOM_SHARED_PET (120k) on B2 = 520,000 VND
            var baseLine = new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = item1Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                LineType = "ROOM_BASE",
                Description = "Room R201 base pet night",
                Quantity = 1m,
                UnitAmount = 400_000m,
                LineAmount = 400_000m,
                IsActive = true,
                CreatedStage = "CONFIRMATION",
                CreatedByUserId = graph.StaffUser.Id,
                CreatedAtUtc = now.AddMinutes(1),
                PricingMutationKey = $"mut-b1-base-{tag}"
            };

            var sharedLine = new BookingChargeLine
            {
                BookingId = booking2Id,
                BookingPetItemId = item2Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                LineType = "ROOM_SHARED_PET",
                Description = "Room R201 shared pet night",
                Quantity = 1m,
                UnitAmount = 120_000m,
                LineAmount = 120_000m,
                IsActive = true,
                CreatedStage = "CONFIRMATION",
                CreatedByUserId = graph.StaffUser.Id,
                CreatedAtUtc = now.AddMinutes(5),
                PricingMutationKey = $"mut-b2-shared-{tag}"
            };

            // AC-DBA-007 Branch 3: Non-room lines (HOLIDAY_SURCHARGE >= 0, PROMO_DISCOUNT < 0) with PhysicalRoomId/StayDate NULL
            var surchargeLine = new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = null,
                PhysicalRoomId = null,
                StayDate = null,
                LineType = "HOLIDAY_SURCHARGE",
                Description = "Holiday surcharge",
                Quantity = 1m,
                UnitAmount = 50_000m,
                LineAmount = 50_000m,
                IsActive = true,
                CreatedStage = "CONFIRMATION",
                CreatedByUserId = graph.StaffUser.Id,
                CreatedAtUtc = now.AddMinutes(1)
            };

            var promoLine = new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = null,
                PhysicalRoomId = null,
                StayDate = null,
                LineType = "PROMO_DISCOUNT",
                Description = "Promo discount",
                Quantity = 1m,
                UnitAmount = 0m,
                LineAmount = -40_000m,
                IsActive = true,
                CreatedStage = "CONFIRMATION",
                CreatedByUserId = graph.StaffUser.Id,
                CreatedAtUtc = now.AddMinutes(1)
            };

            db.BookingChargeLines.AddRange(quoteLine, baseLine, sharedLine, surchargeLine, promoLine);
            await db.SaveChangesAsync();

            baseLineB1Id = baseLine.Id;
            sharedLineB2Id = sharedLine.Id;

            var activeRoomSum = await db.BookingChargeLines
                .Where(l => l.PhysicalRoomId == graph.RoomR201.Id && l.StayDate == stayDate && l.IsActive)
                .SumAsync(l => l.LineAmount);
            Assert.Equal(520_000m, activeRoomSum);
        }

        // AC-DBA-006 Negative 1: Second active ROOM_BASE on (R201, 2026-11-11) across bookings using a 3rd pet/item
        // with NO existing active line on stayDate — isolates UX_BookingChargeLine_SingleActiveBasePerRoomNight cleanly
        await using (var dbDupBase = await fixture.CreateAppDbContextAsync())
        {
            dbDupBase.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking3Id,
                BookingPetItemId = item3Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                LineType = "ROOM_BASE",
                Description = "Illegal second base",
                Quantity = 1m,
                UnitAmount = 400_000m,
                LineAmount = 400_000m,
                IsActive = true,
                CreatedStage = "MODIFICATION",
                CreatedAtUtc = now.AddMinutes(6)
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbDupBase.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Contains(sqlEx.Number, new[] { 2601, 2627 });
            Assert.Contains("UX_BookingChargeLine_SingleActiveBasePerRoomNight", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-006 Negative 2: Active ROOM_SHARED_PET on same (item1Id, 2026-11-11) while ROOM_BASE is active rejected by UX_BookingChargeLine_SingleActiveRoomRatePerPetNight
        await using (var dbDupPetNight = await fixture.CreateAppDbContextAsync())
        {
            dbDupPetNight.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = item1Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                LineType = "ROOM_SHARED_PET",
                Description = "Illegal dual rate for same pet-night",
                Quantity = 1m,
                UnitAmount = 120_000m,
                LineAmount = 120_000m,
                IsActive = true,
                CreatedStage = "MODIFICATION",
                CreatedAtUtc = now.AddMinutes(6)
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbDupPetNight.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Contains(sqlEx.Number, new[] { 2601, 2627 });
            Assert.Contains("UX_BookingChargeLine_SingleActiveRoomRatePerPetNight", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-007 Negative: INITIAL_QUOTE with PhysicalRoomId NOT NULL rejected by CK_BookingChargeLine_RoomNightContract
        await using (var dbBadQuote = await fixture.CreateAppDbContextAsync())
        {
            dbBadQuote.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = item1Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = null,
                LineType = "ROOM_BASE",
                Description = "Invalid quote with room",
                Quantity = 1m,
                UnitAmount = 400_000m,
                LineAmount = 400_000m,
                IsActive = false,
                SupersededAtUtc = now,
                CreatedStage = "INITIAL_QUOTE",
                CreatedAtUtc = now
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbBadQuote.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("CK_BookingChargeLine_RoomNightContract", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-007 Negative: Post-quote room line with PhysicalRoomId NULL or Quantity != 1 rejected
        await using (var dbBadConfirm = await fixture.CreateAppDbContextAsync())
        {
            dbBadConfirm.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = item1Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                LineType = "ROOM_BASE",
                Description = "Invalid multi-night post-quote line",
                Quantity = 2m,
                UnitAmount = 400_000m,
                LineAmount = 800_000m,
                IsActive = false,
                SupersededAtUtc = now,
                CreatedStage = "CONFIRMATION",
                CreatedAtUtc = now
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbBadConfirm.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("CK_BookingChargeLine_RoomNightContract", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-007 Negative: Non-room line with StayDate NOT NULL rejected
        await using (var dbBadNonRoom = await fixture.CreateAppDbContextAsync())
        {
            dbBadNonRoom.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking1Id,
                BookingPetItemId = null,
                PhysicalRoomId = null,
                StayDate = stayDate,
                LineType = "ADDON_SERVICE",
                Description = "Invalid addon with StayDate",
                Quantity = 1m,
                UnitAmount = 50_000m,
                LineAmount = 50_000m,
                IsActive = true,
                CreatedStage = "CONFIRMATION",
                CreatedAtUtc = now
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbBadNonRoom.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("CK_BookingChargeLine_RoomNightContract", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-007 Negative: Cross-booking SupersedesChargeLineId rejected by FK_BookingChargeLine_Supersedes_SameBooking (547)
        await using (var dbCrossSupersede = await fixture.CreateAppDbContextAsync())
        {
            dbCrossSupersede.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking2Id,
                BookingPetItemId = null,
                PhysicalRoomId = null,
                StayDate = null,
                LineType = "ADJUSTMENT",
                Description = "Cross-booking supersede attempt",
                Quantity = 1m,
                UnitAmount = 10_000m,
                LineAmount = 10_000m,
                IsActive = true,
                CreatedStage = "MODIFICATION",
                CreatedAtUtc = now,
                SupersedesChargeLineId = baseLineB1Id // belongs to booking1Id, not booking2Id!
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbCrossSupersede.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("FK_BookingChargeLine_Supersedes_SameBooking", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-007 Negative: Duplicate PricingMutationKey rejected by UX_BookingChargeLine_MutationKey
        await using (var dbDupMutation = await fixture.CreateAppDbContextAsync())
        {
            dbDupMutation.BookingChargeLines.Add(new BookingChargeLine
            {
                BookingId = booking1Id,
                LineType = "ADJUSTMENT",
                Description = "Duplicate mutation key",
                Quantity = 1m,
                UnitAmount = 10_000m,
                LineAmount = 10_000m,
                IsActive = true,
                CreatedStage = "MODIFICATION",
                CreatedAtUtc = now,
                PricingMutationKey = $"mut-b1-base-{tag}"
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbDupMutation.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Contains(sqlEx.Number, new[] { 2601, 2627 });
            Assert.Contains("UX_BookingChargeLine_MutationKey", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        // AC-DBA-006 + AC-DBA-007 Positive: Flush IsActive = 0 first, then promote B2 to ROOM_BASE with same-booking SupersedesChargeLineId
        await using (var dbPromote = await fixture.CreateAppDbContextAsync())
        await using (var tx = await dbPromote.Database.BeginTransactionAsync())
        {
            var oldBase = await dbPromote.BookingChargeLines.SingleAsync(x => x.Id == baseLineB1Id);
            var oldShared = await dbPromote.BookingChargeLines.SingleAsync(x => x.Id == sharedLineB2Id);
            var supersedeTime = now.AddMinutes(10);

            oldBase.IsActive = false;
            oldBase.SupersededAtUtc = supersedeTime;
            oldShared.IsActive = false;
            oldShared.SupersededAtUtc = supersedeTime;
            await dbPromote.SaveChangesAsync(); // Mandatory flush before replacement INSERT!

            var promotedBase = new BookingChargeLine
            {
                BookingId = booking2Id,
                BookingPetItemId = item2Id,
                PhysicalRoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                LineType = "ROOM_BASE",
                Description = "Promoted to ROOM_BASE after B1 cancelled",
                Quantity = 1m,
                UnitAmount = 400_000m,
                LineAmount = 400_000m,
                IsActive = true,
                CreatedStage = "MODIFICATION",
                CreatedByUserId = graph.StaffUser.Id,
                CreatedAtUtc = supersedeTime,
                SupersedesChargeLineId = sharedLineB2Id,
                PricingMutationKey = $"mut-b2-promoted-{tag}"
            };

            dbPromote.BookingChargeLines.Add(promotedBase);
            await dbPromote.SaveChangesAsync();
            await tx.CommitAsync();
        }
    }
}
