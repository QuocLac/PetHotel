using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Payments;

[Collection("IsolatedSqlServer")]
public sealed class AdminFinanceSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task RegistryCombinesSourcesWithoutCountingSimulatedRows()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var role = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = graph.StaffUser.Id, RoleId = role.Id });
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var id = Guid.NewGuid();
        var day = DateOnly.FromDateTime(now.AddHours(7));
        var tag = id.ToString("N")[..10];
        var booking = new Booking
        {
            Id = id, BookingCode = $"BK-{tag}", CustomerId = graph.CustomerA.Id,
            CheckInDate = day, CheckOutDate = day.AddDays(2), BookingStatus = "CONFIRMED",
            ResponsibleStaffUserId = graph.StaffUser.Id, SubtotalRoomAmount = 500_000,
            FinalTotalAmount = 500_000, RequiredDepositAmount = 100_000, PaymentStatus = "DEPOSIT_PENDING",
            SubmittedAtUtc = now, UpdatedAtUtc = now
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        var cash = new PaymentTransaction
        {
            Id = Guid.NewGuid(), BookingId = id, PaymentPurpose = "DEPOSIT", PaymentMethod = "CASH_AT_COUNTER",
            ProviderName = "INTERNAL", EnvironmentMode = "MANUAL", Amount = 100_000, TransactionStatus = "SUCCEEDED",
            IdempotencyKey = "QA-" + id.ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now, PaidAtUtc = now
        };
        db.PaymentTransactions.Add(cash);
        await db.SaveChangesAsync();
        db.RefundTransactions.Add(new RefundTransaction
        {
            BookingId = id, OriginalPaymentTransactionId = cash.Id, RefundAmount = 10_000,
            RefundMethod = "CASH_AT_COUNTER", EnvironmentMode = "MANUAL", IdempotencyKey = "QA-RF-" + id.ToString("N"),
            Reason = "Fixture", RequestedByUserId = graph.StaffUser.Id, CreatedAtUtc = now, UpdatedAtUtc = now
        });
        var onlineId = Guid.NewGuid();
        db.Add(new VnPaySandboxPayment
        {
            Id = onlineId, BookingId = id, CustomerUserId = graph.CustomerAUser.Id, Purpose = "BALANCE",
            Amount = 30_000, Status = "DISCREPANCY", CreatedAtUtc = now, ExpiresAtUtc = now.AddMinutes(15),
            Refunds = [new VnPaySandboxRefund { Id = Guid.NewGuid(), PaymentId = onlineId, Amount = 30_000,
                RequestedByUserId = graph.StaffUser.Id, Reason = "Fixture", Status = "NEEDS_REVIEW", CreatedAtUtc = now }]
        });
        db.Add(new VnPaySandboxPayment
        {
            Id = Guid.NewGuid(), BookingId = id, CustomerUserId = graph.CustomerAUser.Id, Purpose = "BALANCE",
            Amount = 10_000, Status = "SUCCEEDED", IsSimulated = true, CreatedAtUtc = now, ExpiresAtUtc = now.AddMinutes(15)
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var reader = new SqlAdminFinanceReader(db, TimeProvider.System);
        var actor = new PaymentActor(graph.StaffUser.Id, "ADMIN");
        var filter = new FinanceFilter(Search: id.ToString("D"), From: day, To: day);
        Assert.Null(await reader.Read(new(graph.CustomerAUser.Id, "ADMIN"), filter, default));
        var page = await reader.Read(actor, filter, default);
        Assert.NotNull(page);
        Assert.Equal(4, page.Total);
        Assert.Equal(3, page.Attention);
        Assert.Equal(1, page.Confirmed);
        Assert.Equal(2, page.Refunds);
        Assert.Equal(4, page.Rows.Length);
        Assert.All(page.Rows, row => Assert.Equal(id, row.OrderId));
        var refunds = await reader.Read(actor, filter with { Work = "refund" }, default);
        Assert.Equal(2, refunds!.FilteredTotal);
        Assert.All(refunds.Rows, row => Assert.True(row.IsRefund));
        var web = await reader.Read(actor, filter with { Method = "online" }, default);
        Assert.Equal(2, web!.Total);
        Assert.All(web.Rows, row => Assert.Equal(onlineId, row.OnlinePaymentId));
    }
}
