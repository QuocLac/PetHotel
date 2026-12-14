using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Bookings;

[Collection("IsolatedSqlServer")]
public sealed class ConsumerBookingSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task TwoPetsUseSinglePromoAndCancellationPreservesReceiptsUntilManualDisbursement()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var admin = SqlFixture.NewActiveUser("m4-admin");
        db.Users.Add(admin);
        var now = DateTime.UtcNow;
        foreach (var (name, users) in new[]
        {
            ("ADMIN", new[] { admin }), ("STAFF", new[] { graph.StaffUser }),
            ("CUSTOMER", new[] { graph.CustomerAUser, graph.CustomerBUser })
        })
        {
            var role = await db.Roles.SingleOrDefaultAsync(r => r.NormalizedName == name);
            if (role is null)
            {
                role = new() { Id = Guid.NewGuid(), Name = name, NormalizedName = name, Description = "M4 test" };
                db.Roles.Add(role);
            }
            db.UserRoles.AddRange(users.Select(user => new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id }));
        }
        db.StaffProfiles.Add(new()
        {
            UserId = graph.StaffUser.Id, StaffCode = $"M4-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            IsActiveDuty = true, CreatedByUserId = admin.Id, CreatedAtUtc = now, UpdatedAtUtc = now
        });
        var addon = new AddonService
        {
            Id = Guid.NewGuid(), Code = $"BATH-{Guid.NewGuid():N}", Name = "Tắm theo lịch", TargetSpecies = "DOG",
            PricingUnit = "PER_OCCURRENCE", UnitPrice = 70_000, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.AddonServices.Add(addon);
        db.RoomTypeAddons.Add(new() { RoomTypeId = graph.RoomType.Id, AddonServiceId = addon.Id });
        var promo = new PromotionCode
        {
            Code = $"M4-{Guid.NewGuid():N}".ToUpperInvariant(), Name = "Ưu đãi kiểm thử", DiscountType = "FIXED_AMOUNT",
            FlatAmountVnd = 100_000, ValidFromUtc = now.AddMinutes(-5), ValidToUtc = now.AddDays(1),
            MaxTotalUsageCount = 1, AllowOnHolidayDates = true, CreatedByUserId = admin.Id, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.PromotionCodes.Add(promo);
        await db.SaveChangesAsync();

        await using var provider = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var availability = services.GetRequiredService<SqlStayAvailabilityService>();
        var bookings = services.GetRequiredService<SqlBookingService>();
        var changes = services.GetRequiredService<SqlBookingChanges>();
        var payments = services.GetRequiredService<IPaymentService>();
        var from = DateOnly.FromDateTime(now.AddHours(7)).AddDays(14);
        var to = from.AddDays(2);
        Guid[] pets = [graph.PetA1.Id, graph.PetA2.Id];
        var owner = new PaymentActor(graph.CustomerAUser.Id, "CUSTOMER");
        var outsider = new PaymentActor(graph.CustomerBUser.Id, "CUSTOMER");
        var manager = new PaymentActor(admin.Id, "ADMIN");
        var options = new QuoteOptions([new(graph.PetA2.Id, addon.Id, 2, from)], promo.Code);
        var quote = (await availability.Quote(owner.UserId, graph.RoomType.Id, from, to, pets, options: options)).Quote!;
        Assert.Equal(quote.RoomAmount + 140_000 - 100_000, quote.Total);
        Assert.Equal(30m / 100m * quote.Total, quote.RequiredDeposit);
        var request = new BookingSubmission(graph.RoomType.Id, from, to, pets, null, Guid.NewGuid().ToString("N")[..24],
            quote.Fingerprint) { Options = options };
        var booking = await bookings.Submit(owner.UserId, request);
        Assert.Equal(201, booking.Status);
        var bookingId = booking.BookingId!.Value;
        Assert.Equal(bookingId, (await bookings.Submit(owner.UserId, request)).BookingId);
        Assert.Null(await changes.Read(outsider, bookingId, default));
        Assert.Equal(200, (await bookings.Confirm(admin.Id, bookingId, graph.RoomR201.Id, graph.StaffUser.Id, default)).Status);
        var deposit = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Cash, quote.RequiredDeposit, true, null, true);
        Assert.Equal(PaymentOutcome.Saved, (await payments.RecordAsync(manager, bookingId, deposit)).Outcome);

        var newFrom = from.AddDays(5);
        var newTo = newFrom.AddDays(3);
        var move = new StayChangeInput("DATE_CHANGE", newFrom, newTo, null, null, null, null);
        var revised = (await changes.Preview(owner, bookingId, move, default)).Preview!;
        Assert.Null(revised.ReviewBlock);
        Assert.Equal(revised.Proposed, revised.RevisedCharges.Sum(x => x.Total));
        Assert.Contains(revised.RevisedCharges, x => x.Type == "ADDON_SERVICE" && x.Total == 140_000);
        Assert.Contains(revised.RevisedCharges, x => x.Type == "PROMO_DISCOUNT" && x.Total == -100_000);
        var moveId = Guid.NewGuid();
        Assert.Equal(200, (await changes.Submit(owner, bookingId, moveId, move, revised.Fingerprint, "Đổi ngày", default)).Status);
        Assert.Equal(200, (await changes.Review(manager, bookingId, moveId, true, "Đã kiểm tra phòng và giá.", default)).Status);
        var moved = (await changes.Read(owner, bookingId, default))!;
        Assert.Equal(newFrom, moved.From);
        Assert.Equal(revised.Proposed, moved.Balance.Total);
        Assert.Equal(quote.RequiredDeposit, moved.Balance.NetReceived);
        Assert.Equal(newFrom, Assert.Single(moved.Addons, x => x.Item.FulfillmentStatus == "SCHEDULED").Item.ScheduledForDate);
        Assert.Single(moved.Addons, x => x.Item.FulfillmentStatus == "CANCELLED");
        Assert.Single(await db.PromotionRedemptions.Where(x => x.BookingId == bookingId).ToArrayAsync());
        Assert.Equal(quote.Total, (await changes.AcceptedTerms(owner, bookingId, default))!.Value.Terms.Total);
        Assert.Null(await changes.AcceptedTerms(outsider, bookingId, default));

        var cancel = new StayChangeInput("CANCELLATION", null, null, null, null, null, null);
        var preview = (await changes.Preview(owner, bookingId, cancel, default)).Preview!;
        var requestId = Guid.NewGuid();
        Assert.Equal(200, (await changes.Submit(owner, bookingId, requestId, cancel, preview.Fingerprint, "Đổi kế hoạch", default)).Status);
        Assert.Equal(200, (await changes.Submit(owner, bookingId, requestId, cancel, preview.Fingerprint, "Đổi kế hoạch", default)).Status);
        Assert.Equal(200, (await changes.Review(manager, bookingId, requestId, true, "Đã đối chiếu lịch.", default)).Status);
        var statement = (await changes.Read(manager, bookingId, default))!;
        Assert.Equal("CANCELLED", statement.Status);
        Assert.Equal(revised.Proposed, statement.Charges.Sum(x => x.Total));
        Assert.Equal(quote.RequiredDeposit, statement.Balance.NetReceived);
        Assert.False(await db.RoomNightOwnerships.AnyAsync(x => x.RoomId == graph.RoomR201.Id && x.StayDate == from));
        Assert.False(await db.RoomNightOwnerships.AnyAsync(x => x.RoomId == graph.RoomR201.Id && x.StayDate == newFrom));
        var receipt = Assert.Single(statement.Receipts);
        Assert.Equal(409, (await changes.RequestRefund(manager, bookingId, receipt.Id, Guid.NewGuid(), receipt.Amount + 1, "Quá số đã nhận", default)).Status);
        Assert.Equal(200, (await changes.RequestRefund(manager, bookingId, receipt.Id, Guid.NewGuid(), receipt.Amount, "Duyệt riêng theo hồ sơ", default)).Status);
        var refund = Assert.Single((await changes.Read(manager, bookingId, default))!.Refunds);
        Assert.Equal(409, (await changes.RefundDecision(manager, bookingId, refund.Id, "DISBURSE", "M4-QA", default)).Status);
        Assert.Equal(200, (await changes.RefundDecision(manager, bookingId, refund.Id, "APPROVE", "Đã duyệt hồ sơ", default)).Status);
        Assert.Equal(receipt.Amount, (await changes.Read(owner, bookingId, default))!.Balance.NetReceived);
        Assert.Equal(200, (await changes.RefundDecision(manager, bookingId, refund.Id, "FAIL", "Chưa thực chi được", default)).Status);
        Assert.Equal(receipt.Amount, (await changes.Read(owner, bookingId, default))!.Balance.NetReceived);
        Assert.Equal(200, (await changes.RequestRefund(manager, bookingId, receipt.Id, Guid.NewGuid(), receipt.Amount, "Lập phiếu mới sau đối soát", default)).Status);
        refund = Assert.Single((await changes.Read(manager, bookingId, default))!.Refunds, x => x.RefundStatus == "PENDING_APPROVAL");
        Assert.Equal(200, (await changes.RefundDecision(manager, bookingId, refund.Id, "APPROVE", "Đã duyệt lại", default)).Status);
        Assert.Equal(200, (await changes.RefundDecision(manager, bookingId, refund.Id, "DISBURSE", "M4-QA", default)).Status);
        Assert.Equal(0, (await changes.Read(owner, bookingId, default))!.Balance.NetReceived);
    }

}
