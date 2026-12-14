using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Analytics;

[Collection("IsolatedSqlServer")]
public sealed class DashboardSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    [Trait("Milestone", "M7")]
    public async Task RoomCapacityHistoryIgnoresMetadataAndRecordsRealAvailabilityTransitions()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var room = await db.Rooms.SingleAsync(x => x.Id == graph.RoomR201.Id);
        var events = db.RoomCapacityEvents.AsNoTracking().Where(x => x.RoomId == room.Id);
        Assert.True(await db.RoomCapacityEvents.AnyAsync(x => x.RoomId == null));
        Assert.True((await events.OrderByDescending(x => x.Id).FirstAsync()).InService);
        var initial = await events.CountAsync();
        room.Notes = "QA metadata only";
        room.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        Assert.Equal(initial, await events.CountAsync());
        room.OperationalStatus = "CLEANING";
        await db.SaveChangesAsync();
        Assert.Equal(initial, await events.CountAsync());
        room.OperationalStatus = "MAINTENANCE";
        await db.SaveChangesAsync();
        Assert.False((await events.OrderByDescending(x => x.Id).FirstAsync()).InService);
        room.OperationalStatus = "AVAILABLE";
        await db.SaveChangesAsync();
        Assert.True((await events.OrderByDescending(x => x.Id).FirstAsync()).InService);
        room.IsActive = false;
        await db.SaveChangesAsync();
        Assert.False((await events.OrderByDescending(x => x.Id).FirstAsync()).InService);
        Assert.Equal(initial + 3, await events.CountAsync());
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    [Trait("Milestone", "M7")]
    public async Task OwnerFinanceAndAdminLedgerUseConfirmedEventsAndExcludeForeignAndSandboxMoney()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        var day = new DateOnly(2021, 1, 1).AddDays(Random.Shared.Next(0, 1400));
        var moment = AnalyticsPeriod.AtHotelMidnight(day).AddHours(12);
        var code = Guid.NewGuid().ToString("N")[..12];
        var admin = SqlFixture.NewActiveUser("m7adm");
        var booking = Order(graph.CustomerA.Id, $"{code}-A", 250_000);
        var other = Order(graph.CustomerB.Id, $"{code}-B", 800_000);
        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var adminRole = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
            var customerRole = await db.Roles.SingleAsync(r => r.NormalizedName == "CUSTOMER");
            db.Users.Add(admin);
            await db.SaveChangesAsync();
            db.UserRoles.AddRange(new IdentityUserRole<Guid> { UserId = admin.Id, RoleId = adminRole.Id },
                new IdentityUserRole<Guid> { UserId = graph.CustomerAUser.Id, RoleId = customerRole.Id });
            db.Bookings.AddRange(booking, other);
            await db.SaveChangesAsync();

            var deposit = Receipt(booking, "A1", 100_000, "MANUAL", "SUCCEEDED", "MATCHED");
            db.PaymentTransactions.AddRange(deposit,
                Receipt(booking, "A2", 20_000, "SANDBOX", "SUCCEEDED", "MATCHED"),
                Receipt(booking, "A3", 40_000, "MANUAL", "INITIATED", "UNRECONCILED"),
                Receipt(booking, "A4", 10_000, "MANUAL", "FAILED", "UNRECONCILED"),
                Receipt(booking, "A5", 30_000, "MANUAL", "SUCCEEDED", "DISCREPANCY"),
                Receipt(other, "B1", 800_000, "MANUAL", "SUCCEEDED", "MATCHED"));
            await db.SaveChangesAsync();
            db.RefundTransactions.AddRange(Refund("R1", 10_000, "SUCCEEDED"), Refund("R2", 20_000, "PENDING_APPROVAL"));
            await db.SaveChangesAsync();

            RefundTransaction Refund(string suffix, decimal amount, string status) => new()
            {
                BookingId = booking.Id, OriginalPaymentTransactionId = deposit.Id, RefundCode = $"M7-{code}-{suffix}",
                IdempotencyKey = $"M7-{code}-{suffix}", RefundAmount = amount, RefundMethod = "MANUAL_BANK_TRANSFER",
                EnvironmentMode = "MANUAL", RefundStatus = status, RequestedByUserId = admin.Id, Reason = "M7 isolated test",
                ApprovedByUserId = status == "SUCCEEDED" ? admin.Id : null, RefundedAtUtc = status == "SUCCEEDED" ? moment : null,
                CreatedAtUtc = moment, UpdatedAtUtc = moment, ReconciliationStatus = "NOT_REQUIRED"
            };
        }

        await using var services = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IDashboardReader>();
        Assert.True(AnalyticsPeriod.TryCreate(day, day, DateOnly.FromDateTime(DateTime.UtcNow), out var period));
        var owner = new WorkspaceActor(graph.CustomerAUser.Id, graph.CustomerAUser.SecurityStamp!, "CUSTOMER", "m7-sql");
        var dashboard = await reader.Customer(owner, period, CancellationToken.None);
        Assert.NotNull(dashboard);
        Assert.Equal(100_000m, dashboard.Finances.Received);
        Assert.Equal(10_000m, dashboard.Finances.Refunded);
        Assert.Equal(90_000m, dashboard.Finances.NetCash);
        Assert.Equal(160_000m, dashboard.Finances.Outstanding);
        Assert.Equal(70_000m, dashboard.Finances.Pending);
        Assert.Equal(20_000m, dashboard.Finances.RefundPending);
        Assert.Contains(dashboard.Pets, p => p.Id == graph.PetA1.Id);
        Assert.DoesNotContain(dashboard.Pets, p => p.Id == graph.PetB1.Id);
        Assert.Null(await reader.Customer(owner with { Stamp = "stale" }, period, CancellationToken.None));
        Assert.Null(await reader.Ledger(owner with { Role = "ADMIN" }, period, "stay", 1, CancellationToken.None));

        var adminActor = new WorkspaceActor(admin.Id, admin.SecurityStamp!, "ADMIN", "m7-sql");
        var analytics = await reader.Admin(adminActor, period, "all", CancellationToken.None);
        Assert.NotNull(analytics);
        Assert.True(analytics.Current.Received >= 900_000m);
        var ledger = await reader.Ledger(adminActor, period, "stay", 1, CancellationToken.None);
        Assert.NotNull(ledger);
        Assert.Equal(2, ledger.Rows.Count(p => p.OrderId == booking.Id));
        Assert.Equal(100_000m, ledger.Rows.Single(p => p.OrderId == booking.Id && !p.Refund).Amount);
        Assert.Equal(10_000m, ledger.Rows.Single(p => p.OrderId == booking.Id && p.Refund).Amount);

        Booking Order(Guid customer, string suffix, decimal amount) => new()
        {
            BookingCode = $"M7-{suffix}", CustomerId = customer, BookingStatus = "CONFIRMED",
            PaymentStatus = "DEPOSIT_PENDING", CheckInDate = day, CheckOutDate = day.AddDays(1), NightsCount = 1,
            FinalTotalAmount = amount, SubtotalRoomAmount = amount, RequiredDepositAmount = amount / 5,
            SubmittedAtUtc = moment, UpdatedAtUtc = moment
        };

        PaymentTransaction Receipt(Booking order, string suffix, decimal amount, string environment, string state, string recon) => new()
        {
            BookingId = order.Id, PaymentCode = $"M7-{code}-{suffix}", IdempotencyKey = $"M7-{code}-{suffix}",
            PaymentPurpose = "DEPOSIT", PaymentMethod = "BANK_TRANSFER_VERIFIED", ProviderName = "M7",
            EnvironmentMode = environment, Amount = amount, TransactionStatus = state, ReconciliationStatus = recon,
            PaidAtUtc = state == "SUCCEEDED" ? moment : null, CreatedAtUtc = moment, UpdatedAtUtc = moment
        };
    }
}
