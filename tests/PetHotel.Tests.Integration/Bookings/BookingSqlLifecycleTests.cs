using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Bookings;

[Collection("IsolatedSqlServer")]
public sealed class BookingSqlLifecycleTests(SqlFixture isolatedFixture, BookingLocalDbFixture localFixture)
    : IClassFixture<BookingLocalDbFixture>
{
    private readonly SqlFixture fixture = localFixture.Sql ?? isolatedFixture;

    private static (DateOnly From, DateOnly To) Future() {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).Date);
        return (today.AddDays(14), today.AddDays(17));
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task HistoryFiltersBeforePagingAndKeepsCustomerOwnership()
    {
        var g = await fixture.SeedIsolatedGraphAsync();
        var (from, to) = Future();
        var prefix = "HIST-" + Guid.NewGuid().ToString("N")[..12];
        var now = DateTime.UtcNow;
        await using var db = await fixture.CreateAppDbContextAsync();
        var pet = await db.Pets.SingleAsync(p => p.Id == g.PetA1.Id);
        pet.Name = "Đốm Mây";
        pet.NormalizedName = "ĐỐM MÂY";
        var owned = Enumerable.Range(1, 105).Select(number => new Booking
        {
            BookingCode = $"{prefix}-{number:D3}", CustomerId = g.CustomerA.Id,
            CheckInDate = from, CheckOutDate = to, BookingStatus = "CONFIRMED", PaymentStatus = "DEPOSIT_PAID",
            SubmittedAtUtc = now.AddMinutes(number), UpdatedAtUtc = now
        }).ToArray();
        db.Bookings.AddRange(owned);
        db.Bookings.Add(new Booking
        {
            BookingCode = $"{prefix}-OTHER", CustomerId = g.CustomerB.Id,
            CheckInDate = from, CheckOutDate = to, BookingStatus = "CONFIRMED", PaymentStatus = "DEPOSIT_PAID",
            SubmittedAtUtc = now.AddDays(1), UpdatedAtUtc = now
        });
        db.BookingPetItems.Add(new BookingPetItem
        {
            BookingId = owned[0].Id, CustomerId = g.CustomerA.Id, PetId = pet.Id, RequestedRoomTypeId = g.RoomType.Id,
            PetSpeciesSnapshot = pet.Species, PetWeightKgSnapshot = pet.WeightKg,
            StayItemStatus = "ALLOCATED", IntakeHoldReason = "Chờ xác minh hồ sơ"
        });
        await db.SaveChangesAsync();

        await using var sp = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = sp.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<SqlBookingService>();
        var query = new BookingListQuery { Q = prefix, Status = "CONFIRMED", Payment = "DEPOSIT_PAID", From = from.AddDays(1), To = from.AddDays(1) };
        var first = await svc.List("CUSTOMER", g.CustomerAUser.Id, query);
        Assert.Null(first.Error);
        Assert.Equal(105, first.Total);
        Assert.Equal(11, first.TotalPages);
        Assert.Equal(10, first.Items.Count);
        Assert.Equal(owned[^1].Id, first.Items[0].Id);
        var last = await svc.List("CUSTOMER", g.CustomerAUser.Id, query with { Page = int.MaxValue });
        Assert.Equal(11, last.Query.Page);
        Assert.Equal(5, last.Items.Count);
        Assert.Equal(owned[0].Id, last.Items[^1].Id);

        var byName = await svc.List("CUSTOMER", g.CustomerAUser.Id, query with { Q = "dom may" });
        Assert.Equal("Đốm Mây", Assert.Single(Assert.Single(byName.Items).Pets));
        Assert.Empty((await svc.List("CUSTOMER", g.CustomerAUser.Id, query with { From = to, To = to })).Items);
        Assert.Empty((await svc.List("CUSTOMER", g.CustomerAUser.Id, query with { Payment = "UNPAID" })).Items);
        var held = await svc.List("ADMIN", g.StaffUser.Id, query with { Status = BookingListQuery.NeedsAttention });
        Assert.Equal(owned[0].Id, Assert.Single(held.Items).Id);
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task PendingHasNoRoomNightQuoteHasSharedRateAndCustomerOwnerIsolation()
    {
        var g = await fixture.SeedIsolatedGraphAsync();
        var (from, to) = Future();
        await using var sp = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = sp.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<SqlBookingService>();
        var availability = scope.ServiceProvider.GetRequiredService<SqlStayAvailabilityService>();
        var quote = await availability.Quote(g.CustomerAUser.Id, g.RoomType.Id, from, to,
            [g.PetA1.Id, g.PetA2.Id]);
        Assert.Equal(200, quote.Status);
        Assert.NotNull(quote.Quote);
        Assert.Equal(3 * (400_000m + 120_000m), quote.Quote.Total);
        Assert.Equal(120_000m, quote.Quote.Lines[1].ChargedNightlyRate);

        var other = await availability.Quote(g.CustomerAUser.Id, g.RoomType.Id, from, to, [g.PetB1.Id]);
        Assert.Equal(403, other.Status);
        var key = Guid.NewGuid().ToString("N")[..24];
        var request = new BookingSubmission(g.RoomType.Id, from, to, [g.PetA1.Id, g.PetA2.Id],
            "Unit integration", key, quote.Quote.Fingerprint);
        var submitted = await svc.Submit(g.CustomerAUser.Id, request);
        Assert.Equal(201, submitted.Status);
        var duplicate = await svc.Submit(g.CustomerAUser.Id, request);
        Assert.Equal(submitted.BookingId, duplicate.BookingId);
        var mismatch = await svc.Submit(g.CustomerAUser.Id, request with {
            SubmissionKey = Guid.NewGuid().ToString("N")[..24],
            ExpectedQuoteFingerprint = new string('A', 64)
        });
        Assert.Equal(409, mismatch.Status);
        var otherRequest = await svc.Submit(g.CustomerAUser.Id, request with
        {
            SubmissionKey = Guid.NewGuid().ToString("N")[..24]
        });
        Assert.Equal(409, otherRequest.Status);
        Assert.Contains("bị trùng", otherRequest.Message);
        Assert.NotNull(submitted.BookingId);

        await using var check = await fixture.CreateAppDbContextAsync();
        var booking = await check.Bookings.SingleAsync(x => x.Id == submitted.BookingId);
        Assert.Equal("PENDING", booking.BookingStatus);
        Assert.Equal("UNPAID", booking.PaymentStatus);
        Assert.StartsWith("BK-", booking.BookingCode);
        Assert.Equal(468_000m, booking.RequiredDepositAmount);
        Assert.Null(booking.ResponsibleStaffUserId);
        Assert.Equal(0, await check.RoomAllocationNights.CountAsync(x =>
            check.BookingPetItems.Any(i => i.BookingId == booking.Id && i.PetId == x.PetId)));
        var initial = await check.BookingChargeLines.Where(x => x.BookingId == booking.Id).ToArrayAsync();
        Assert.Equal(2, initial.Length);
        Assert.All(initial, x => {
            Assert.True(x.IsActive); Assert.Equal("INITIAL_QUOTE", x.CreatedStage);
        });
        Assert.Equal(quote.Quote.Total, initial.Sum(x => x.LineAmount));
        Assert.Null(await svc.Detail("CUSTOMER", g.CustomerBUser.Id, booking.Id));
        Assert.NotNull(await svc.Detail("CUSTOMER", g.CustomerAUser.Id, booking.Id));
        Assert.Null(await svc.Detail("STAFF", g.StaffUser.Id, booking.Id));
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task PetPickerUsesTheSameTimeOverlapAndBookingOwnerAsTheQuote()
    {
        var g = await fixture.SeedIsolatedGraphAsync();
        var (day, _) = Future();
        var first = new TimedStay(day.ToDateTime(new(10, 0)), day.ToDateTime(new(12, 0)));
        var overlapping = new TimedStay(day.ToDateTime(new(11, 0)), day.ToDateTime(new(13, 0)));
        var adjacent = new TimedStay(first.End, day.ToDateTime(new(15, 0)));
        await using var sp = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = sp.CreateAsyncScope();
        var availability = scope.ServiceProvider.GetRequiredService<SqlStayAvailabilityService>();
        var bookings = scope.ServiceProvider.GetRequiredService<SqlBookingService>();
        var petIds = new[] { g.PetA1.Id };
        var owner = g.CustomerAUser.Id;
        var quote = (await availability.Quote(owner, g.RoomType.Id, day, first.InventoryEnd, petIds, timing: first)).Quote;
        Assert.NotNull(quote);
        var result = await bookings.Submit(owner, new(g.RoomType.Id, day, first.InventoryEnd, petIds,
            null, Guid.NewGuid().ToString("N")[..24], quote.Fingerprint) { Timing = first });
        Assert.Equal(201, result.Status);
        var notices = await availability.PetStayNotices(owner, [g.PetA1.Id, g.PetA2.Id], overlapping, default);
        var notice = Assert.Single(notices).Value;
        Assert.Equal(result.BookingId, notice.BookingId);
        Assert.Equal("PENDING", notice.Status);
        Assert.True(notice.BlocksSelection);
        Assert.Equal(first, notice.Timing);
        Assert.Equal(409, (await availability.Quote(owner, g.RoomType.Id, day, overlapping.InventoryEnd, petIds,
            timing: overlapping)).Status);
        Assert.Empty(await availability.PetStayNotices(owner, petIds, adjacent, default));
        Assert.Empty(await availability.PetStayNotices(g.CustomerBUser.Id, petIds, overlapping, default));
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task ConfirmIsAtomicThenRevokesOldAssigneeAndNeverDoubleCountsCharges()
    {
        var g = await fixture.SeedIsolatedGraphAsync();
        var (from, to) = Future();
        await using var db = await fixture.CreateAppDbContextAsync();

        var role = await db.Roles.SingleOrDefaultAsync(r => r.NormalizedName == "STAFF");
        if (role is null) {
            role = new ApplicationRole { Name = "STAFF", NormalizedName = "STAFF",
                Description = "M1 isolated test role" };
            db.Roles.Add(role);
        }
        var alternate = SqlFixture.NewActiveUser("staff-m1");
        db.Users.Add(alternate);
        await db.SaveChangesAsync();

        db.UserRoles.Add(new IdentityUserRole<Guid>{ UserId = g.StaffUser.Id, RoleId = role.Id });
        db.UserRoles.Add(new IdentityUserRole<Guid>{ UserId = alternate.Id, RoleId = role.Id });
        var now = DateTime.UtcNow;
        db.StaffProfiles.AddRange(
            new StaffProfile { UserId = g.StaffUser.Id, StaffCode = "M1-" + Guid.NewGuid().ToString("N")[..12],
                CreatedByUserId = g.StaffUser.Id, CreatedAtUtc = now, UpdatedAtUtc = now, IsActiveDuty = true },
            new StaffProfile { UserId = alternate.Id, StaffCode = "M1-" + Guid.NewGuid().ToString("N")[..12],
                CreatedByUserId = g.StaffUser.Id, CreatedAtUtc = now, UpdatedAtUtc = now, IsActiveDuty = true });
        await db.SaveChangesAsync();

        await using var sp = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = sp.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<SqlBookingService>();
        var availability = scope.ServiceProvider.GetRequiredService<SqlStayAvailabilityService>();
        var quote = (await availability.Quote(g.CustomerAUser.Id, g.RoomType.Id, from, to,
            [g.PetA1.Id, g.PetA2.Id])).Quote!;
        var request = new BookingSubmission(g.RoomType.Id, from, to, [g.PetA1.Id, g.PetA2.Id],
            null, Guid.NewGuid().ToString("N")[..24], quote.Fingerprint);
        var pending = await svc.Submit(g.CustomerAUser.Id, request);
        Assert.Equal(201, pending.Status);

        // Simulate an overlapping legacy request accepted before the duplicate guard.
        var legacy = new Booking
        {
            CustomerId = g.CustomerA.Id, CheckInDate = from.AddDays(1), CheckOutDate = to.AddDays(2),
            BookingStatus = "PENDING", PaymentStatus = "UNPAID", SubmittedAtUtc = now, UpdatedAtUtc = now
        };
        db.Bookings.Add(legacy);
        db.BookingPetItems.Add(new BookingPetItem
        {
            BookingId = legacy.Id, CustomerId = g.CustomerA.Id, PetId = g.PetA1.Id,
            RequestedRoomTypeId = g.RoomType.Id, PetSpeciesSnapshot = g.PetA1.Species,
            PetWeightKgSnapshot = g.PetA1.WeightKg, StayItemStatus = "PENDING"
        });
        await db.SaveChangesAsync();
        var first = await svc.Confirm(g.StaffUser.Id, pending.BookingId!.Value,
            g.RoomR201.Id, g.StaffUser.Id, default);
        Assert.Equal(200, first.Status);
        var again = await svc.Confirm(g.StaffUser.Id, pending.BookingId.Value,
            g.RoomR201.Id, alternate.Id, default);
        Assert.Equal(409, again.Status);

        await using var verify = await fixture.CreateAppDbContextAsync();
        var booking = await verify.Bookings.SingleAsync(x => x.Id == pending.BookingId.Value);
        Assert.Equal("CONFIRMED", booking.BookingStatus);
        Assert.Equal("DEPOSIT_PENDING", booking.PaymentStatus);
        var closed = await verify.Bookings.SingleAsync(x => x.Id == legacy.Id);
        Assert.Equal("REJECTED", closed.BookingStatus);
        Assert.Contains(booking.BookingCode, closed.RejectionReason);
        Assert.Equal("CANCELLED", (await verify.BookingPetItems.SingleAsync(x => x.BookingId == legacy.Id)).StayItemStatus);
        Assert.Single(await verify.BookingStatusHistories.Where(h => h.BookingId == legacy.Id && h.ToStatus == "REJECTED").ToListAsync());
        var fees = await verify.BookingChargeLines.Where(x => x.BookingId == booking.Id).ToArrayAsync();
        Assert.Equal(quote.Total, fees.Where(x => x.IsActive).Sum(x => x.LineAmount));
        Assert.All(fees.Where(x => x.CreatedStage == "INITIAL_QUOTE"), x => {
            Assert.False(x.IsActive); Assert.NotNull(x.SupersededAtUtc);
        });
        Assert.Equal(quote.Nights * 2, await verify.RoomAllocationNights
            .CountAsync(x => x.CustomerId == g.CustomerA.Id && x.StayDate >= from && x.StayDate < to &&
                x.RoomId == g.RoomR201.Id));
        Assert.NotNull(await svc.Detail("STAFF", g.StaffUser.Id, booking.Id));
        Assert.Null(await svc.Detail("STAFF", alternate.Id, booking.Id));
        var shifted = await svc.Reassign(g.StaffUser.Id, booking.Id, alternate.Id, default);
        Assert.Equal(200, shifted.Status);
        Assert.Null(await svc.Detail("STAFF", g.StaffUser.Id, booking.Id));
        Assert.NotNull(await svc.Detail("STAFF", alternate.Id, booking.Id));
        var assigned = new BookingListQuery { Q = booking.BookingCode };
        Assert.Empty((await svc.List("STAFF", g.StaffUser.Id, assigned)).Items);
        Assert.Equal(booking.Id, Assert.Single((await svc.List("STAFF", alternate.Id, assigned)).Items).Id);
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task ConcurrentConfirmationOfTwoOwnersCannotClaimSameRoomNight()
    {
        var g = await fixture.SeedIsolatedGraphAsync();
        var (from, to) = Future();
        await using (var seed = await fixture.CreateAppDbContextAsync())
        {
            var role = await seed.Roles.SingleOrDefaultAsync(r => r.NormalizedName == "STAFF");
            if (role is null) { role = new ApplicationRole { Name = "STAFF", NormalizedName = "STAFF" }; seed.Roles.Add(role); }
            await seed.SaveChangesAsync();
            seed.UserRoles.Add(new IdentityUserRole<Guid> { UserId = g.StaffUser.Id, RoleId = role.Id });
            seed.StaffProfiles.Add(new StaffProfile { UserId = g.StaffUser.Id,
                StaffCode = "M1-" + Guid.NewGuid().ToString("N")[..12],
                CreatedByUserId = g.StaffUser.Id, CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow, IsActiveDuty = true });
            await seed.SaveChangesAsync();
        }

        await using var sp = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scopeA = sp.CreateAsyncScope();
        await using var scopeB = sp.CreateAsyncScope();
        var a = scopeA.ServiceProvider.GetRequiredService<SqlBookingService>();
        var b = scopeB.ServiceProvider.GetRequiredService<SqlBookingService>();
        var priceA = await scopeA.ServiceProvider.GetRequiredService<SqlStayAvailabilityService>()
            .Quote(g.CustomerAUser.Id, g.RoomType.Id, from, to, [g.PetA1.Id]);
        var priceB = await scopeB.ServiceProvider.GetRequiredService<SqlStayAvailabilityService>()
            .Quote(g.CustomerBUser.Id, g.RoomType.Id, from, to, [g.PetB1.Id]);
        Assert.NotNull(priceA.Quote); Assert.NotNull(priceB.Quote);
        var pendingA = await a.Submit(g.CustomerAUser.Id, new(g.RoomType.Id, from, to,
            [g.PetA1.Id], null, Guid.NewGuid().ToString("N")[..24], priceA.Quote.Fingerprint));
        var pendingB = await b.Submit(g.CustomerBUser.Id, new(g.RoomType.Id, from, to,
            [g.PetB1.Id], null, Guid.NewGuid().ToString("N")[..24], priceB.Quote.Fingerprint));
        Assert.Equal(201, pendingA.Status); Assert.Equal(201, pendingB.Status);

        var decisions = await Task.WhenAll(
            a.Confirm(g.StaffUser.Id, pendingA.BookingId!.Value, g.RoomR201.Id, g.StaffUser.Id, default),
            b.Confirm(g.StaffUser.Id, pendingB.BookingId!.Value, g.RoomR201.Id, g.StaffUser.Id, default));
        Assert.Single(decisions, x => x.Status == 200);
        Assert.Single(decisions, x => x.Status == 409);
        await using var verify = await fixture.CreateAppDbContextAsync();
        Assert.Equal(to.DayNumber - from.DayNumber,
            await verify.RoomNightOwnerships.CountAsync(x => x.RoomId == g.RoomR201.Id &&
                x.StayDate >= from && x.StayDate < to));
    }
}
