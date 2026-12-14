using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class AllocationLifecycleTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac005_Allocation_Flush_Reap_Shrink_Preserves_Ak_And_Lifecycle_Check_Rejects_Invalid_States()
    {
        var graph = await fixture.SeedIsolatedGraphAsync();
        var fromDate = new DateOnly(2026, 11, 10);
        var toDate = new DateOnly(2026, 11, 15);
        var shrinkDate = new DateOnly(2026, 11, 13);
        var now = new DateTime(2026, 10, 31, 4, 45, 0, DateTimeKind.Utc);
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        Guid allocationId;
        Guid itemId;

        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var booking = new Booking
            {
                BookingCode = $"BK-ALC-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = fromDate,
                CheckOutDate = toDate,
                BookingStatus = "CHECKED_IN",
                PaymentStatus = "PAID_IN_FULL",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 2_000_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 2_000_000m,
                RequiredDepositAmount = 600_000m,
                SubmittedAtUtc = now,
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();

            var item = new BookingPetItem
            {
                BookingId = booking.Id,
                CustomerId = graph.CustomerA.Id,
                PetId = graph.PetA1.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                RoomShareGroupNo = 1,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 8.50m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "CHECKED_IN"
            };
            db.BookingPetItems.Add(item);
            await db.SaveChangesAsync();
            itemId = item.Id;

            var alloc = new RoomAllocation
            {
                BookingPetItemId = item.Id,
                PetId = graph.PetA1.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 1,
                AllocatedFromDate = fromDate,
                AllocatedToDate = toDate,
                EffectiveToDate = toDate,
                AllocationStatus = "ACTIVE",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now
            };
            db.RoomAllocations.Add(alloc);
            await db.SaveChangesAsync();
            allocationId = alloc.Id;

            for (var d = fromDate; d < toDate; d = d.AddDays(1))
            {
                db.RoomNightOwnerships.Add(new RoomNightOwnership
                {
                    RoomId = graph.RoomR201.Id,
                    StayDate = d,
                    CustomerId = graph.CustomerA.Id,
                    ClaimedAtUtc = now
                });

                db.RoomAllocationNights.Add(new RoomAllocationNight
                {
                    RoomAllocationId = allocationId,
                    RoomId = graph.RoomR201.Id,
                    SlotNumber = 1,
                    PetId = graph.PetA1.Id,
                    CustomerId = graph.CustomerA.Id,
                    AllocatedFromDate = fromDate,
                    AllocatedToDate = toDate,
                    StayDate = d
                });
            }

            await db.SaveChangesAsync();
        }

        // 1. Mid-transaction fault injection test: delete nights + shrink, then rollback -> full state restored
        await using (var spFault = await fixture.BuildRuntimeServiceProviderAsync())
        await using (var scopeFault = spFault.CreateAsyncScope())
        {
            var dbFault = scopeFault.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr = scopeFault.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx = await dbFault.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var lockRes = await lockMgr.AcquireAsync(ApplicationLockResource.Inventory);
            Assert.True(lockRes.IsAcquired);

            var futureNights = await dbFault.RoomAllocationNights
                .Where(n => n.RoomAllocationId == allocationId && n.StayDate >= shrinkDate)
                .ToListAsync();
            dbFault.RoomAllocationNights.RemoveRange(futureNights);
            await dbFault.SaveChangesAsync();

            // Simulate mid-transaction failure -> Rollback
            await tx.RollbackAsync();
        }

        await using (var dbVerifyRollback = await fixture.CreateAppDbContextAsync())
        {
            var remainingAfterRollback = await dbVerifyRollback.RoomAllocationNights
                .CountAsync(n => n.RoomAllocationId == allocationId);
            Assert.Equal(5, remainingAfterRollback);
        }

        // 2. Canonical Flush -> Orphan Reap -> Shrink EffectiveToDate without mutating AK_RoomAllocation_NightKey
        await using (var sp = await fixture.BuildRuntimeServiceProviderAsync())
        await using (var scope = sp.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr = scope.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var lockRes = await lockMgr.AcquireAsync(ApplicationLockResource.Inventory);
            Assert.True(lockRes.IsAcquired);

            // Step A: Delete future RoomAllocationNight rows (StayDate >= 2026-11-13) and flush
            var nightsToDelete = await db.RoomAllocationNights
                .Where(n => n.RoomAllocationId == allocationId && n.StayDate >= shrinkDate)
                .ToListAsync();
            Assert.Equal(2, nightsToDelete.Count);
            db.RoomAllocationNights.RemoveRange(nightsToDelete);
            await db.SaveChangesAsync();

            // Step B: Reap orphan RoomNightOwnership rows on touched room/dates
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE rno
                FROM dbo.RoomNightOwnership AS rno
                WHERE rno.RoomId = {graph.RoomR201.Id}
                  AND rno.StayDate >= {shrinkDate}
                  AND NOT EXISTS (
                      SELECT 1
                      FROM dbo.RoomAllocationNight AS ran
                      WHERE ran.RoomId = rno.RoomId
                        AND ran.StayDate = rno.StayDate
                  );
                """);

            // Step C: Update EffectiveToDate = 2026-11-13 & AllocationStatus = COMPLETED without mutating AK columns
            var alloc = await db.RoomAllocations.SingleAsync(a => a.Id == allocationId);
            alloc.EffectiveToDate = shrinkDate;
            alloc.AllocationStatus = "COMPLETED";
            alloc.ReleasedAtUtc = null;
            alloc.ReleaseReason = null;
            await db.SaveChangesAsync();

            await tx.CommitAsync();
        }

        // Verify post-commit state
        await using (var dbCheck = await fixture.CreateAppDbContextAsync())
        {
            var alloc = await dbCheck.RoomAllocations.AsNoTracking().SingleAsync(a => a.Id == allocationId);
            Assert.Equal(fromDate, alloc.AllocatedFromDate);
            Assert.Equal(toDate, alloc.AllocatedToDate); // AK column unchanged!
            Assert.Equal(shrinkDate, alloc.EffectiveToDate);
            Assert.Equal("COMPLETED", alloc.AllocationStatus);

            var nights = await dbCheck.RoomAllocationNights
                .AsNoTracking()
                .Where(n => n.RoomAllocationId == allocationId)
                .OrderBy(n => n.StayDate)
                .ToListAsync();
            Assert.Equal(
                [new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 11), new DateOnly(2026, 11, 12)],
                nights.Select(n => n.StayDate).ToArray());

            var ownershipDates = await dbCheck.RoomNightOwnerships
                .AsNoTracking()
                .Where(o => o.RoomId == graph.RoomR201.Id)
                .OrderBy(o => o.StayDate)
                .Select(o => o.StayDate)
                .ToListAsync();
            Assert.Equal(
                [new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 11), new DateOnly(2026, 11, 12)],
                ownershipDates);
        }

        // 3. Negative CHECK constraint tests on CK_RoomAllocation_StatusLifecycle & CK_RoomAllocation_Slot
        await using (var dbInvalidRelease = await fixture.CreateAppDbContextAsync())
        {
            dbInvalidRelease.RoomAllocations.Add(new RoomAllocation
            {
                BookingPetItemId = itemId,
                PetId = graph.PetA1.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 2,
                AllocatedFromDate = fromDate,
                AllocatedToDate = toDate,
                EffectiveToDate = fromDate,
                AllocationStatus = "RELEASED",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now,
                ReleasedAtUtc = now,
                ReleaseReason = "   " // whitespace-only must fail CK_RoomAllocation_StatusLifecycle!
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbInvalidRelease.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("CK_RoomAllocation_StatusLifecycle", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }

        await using (var dbInvalidSlot = await fixture.CreateAppDbContextAsync())
        {
            dbInvalidSlot.RoomAllocations.Add(new RoomAllocation
            {
                BookingPetItemId = itemId,
                PetId = graph.PetA1.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 11, // > 10 violates CK_RoomAllocation_Slot
                AllocatedFromDate = fromDate,
                AllocatedToDate = toDate,
                EffectiveToDate = toDate,
                AllocationStatus = "ACTIVE",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dbInvalidSlot.SaveChangesAsync());
            var sqlEx = Assert.IsType<SqlException>(ex.InnerException);
            Assert.Equal(547, sqlEx.Number);
            Assert.Contains("CK_RoomAllocation_Slot", sqlEx.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}
