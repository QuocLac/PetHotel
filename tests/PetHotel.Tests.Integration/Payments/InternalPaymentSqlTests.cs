using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Payments;

[Collection("IsolatedSqlServer")]
public sealed class InternalPaymentSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task RealLedgerSeparatesPendingCashAndSandboxAndSerializesCompetingReceipts()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var now = DateTime.UtcNow;
        var admin = SqlFixture.NewActiveUser("pay-admin");
        db.Users.Add(admin);
        foreach (var group in new[] { (Role: "ADMIN", Users: new[] { admin }), (Role: "STAFF", Users: new[] { graph.StaffUser }),
                     (Role: "CUSTOMER", Users: new[] { graph.CustomerAUser, graph.CustomerBUser }) })
        {
            var role = await db.Roles.SingleOrDefaultAsync(r => r.NormalizedName == group.Role);
            if (role is null)
            {
                role = new ApplicationRole { Id = Guid.NewGuid(), Name = group.Role, NormalizedName = group.Role, Description = "Internal payment SQL test" };
                db.Roles.Add(role);
            }
            foreach (var user in group.Users) db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        }
        db.StaffProfiles.Add(new StaffProfile
        {
            UserId = graph.StaffUser.Id, StaffCode = $"PAY-{Guid.NewGuid():N}"[..16].ToUpperInvariant(), IsActiveDuty = true,
            CreatedByUserId = admin.Id, CreatedAtUtc = now, UpdatedAtUtc = now
        });
        var id = Guid.NewGuid();
        var day = DateOnly.FromDateTime(now);
        db.Bookings.Add(new Booking
        {
            Id = id, BookingCode = $"BK-{id:N}"[..22], CustomerId = graph.CustomerA.Id,
            CheckInDate = day, CheckOutDate = day.AddDays(2), BookingStatus = "CONFIRMED", ResponsibleStaffUserId = graph.StaffUser.Id,
            SubtotalRoomAmount = 1_000_000, FinalTotalAmount = 1_000_000, RequiredDepositAmount = 300_000,
            PaymentStatus = "DEPOSIT_PENDING", SubmittedAtUtc = now, UpdatedAtUtc = now
        });
        db.PaymentTransactions.Add(new PaymentTransaction
        {
            BookingId = id, PaymentCode = $"QA-{id:N}", IdempotencyKey = $"QA:{id:N}", Amount = 1_000_000,
            PaymentPurpose = "FULL_PAYMENT", PaymentMethod = "GATEWAY_ONLINE", ProviderName = "QA",
            EnvironmentMode = "SANDBOX", TransactionStatus = "SUCCEEDED", PaidAtUtc = now, CreatedAtUtc = now, UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = Service(db);
        var manager = new PaymentActor(admin.Id, "ADMIN");
        var staff = new PaymentActor(graph.StaffUser.Id, "STAFF");
        var owner = new PaymentActor(graph.CustomerAUser.Id, "CUSTOMER");
        var outsider = new PaymentActor(graph.CustomerBUser.Id, "CUSTOMER");
        Assert.Null(await service.GetAsync(outsider, id));
        Assert.Null(await service.GetTransfersAsync(staff, 1));
        Assert.Equal(0, (await service.GetAsync(owner, id))!.Balance.Received);
        Assert.Equal("SANDBOX", Assert.Single((await service.GetAsync(owner, id))!.Entries).Mode);

        var transfer = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Transfer, 300_000, true, $"FT-{id:N}", false);
        Assert.Equal(PaymentOutcome.NotFound, (await service.RecordAsync(outsider, id, transfer)).Outcome);
        Saved(await service.RecordAsync(owner, id, transfer));
        Saved(await service.RecordAsync(owner, id, transfer));
        Assert.Equal(PaymentOutcome.Conflict, (await service.RecordAsync(owner, id, transfer with { RequestId = Guid.NewGuid(), Deposit = false })).Outcome);
        var pending = (await service.GetAsync(owner, id))!.Balance;
        Assert.Equal(0, pending.Received);
        Assert.Equal(1_000_000, pending.Outstanding);
        Assert.Equal(300_000, pending.Pending);
        Assert.Equal(700_000, pending.Available);
        var waiting = Assert.Single((await service.GetTransfersAsync(manager, 1))!.Items, x => x.BookingId == id);
        Assert.Equal(PaymentOutcome.NotFound, (await service.ReviewAsync(staff, id, waiting.Entry.Id, new(true, true, null))).Outcome);
        Assert.Equal(PaymentOutcome.Invalid, (await service.ReviewAsync(manager, id, waiting.Entry.Id, new(true, false, null))).Outcome);
        Saved(await service.ReviewAsync(manager, id, waiting.Entry.Id, new(false, false, "Sai số tiền trên sao kê")));
        Assert.Equal(0, (await service.GetAsync(owner, id))!.Balance.Pending);
        Saved(await service.RecordAsync(owner, id, transfer with { RequestId = Guid.NewGuid() }));
        waiting = Assert.Single((await service.GetTransfersAsync(manager, 1))!.Items, x => x.BookingId == id);
        Saved(await service.ReviewAsync(manager, id, waiting.Entry.Id, new(true, true, null)));
        Saved(await service.ReviewAsync(manager, id, waiting.Entry.Id, new(true, true, null)));
        Assert.Equal("DEPOSIT_PAID", (await service.GetAsync(owner, id))!.Balance.Status);

        var cash = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Cash, 500_000, false, null, true);
        Assert.Equal(PaymentOutcome.Conflict, (await service.RecordAsync(staff, id, cash)).Outcome);
        db.ChangeTracker.Clear();
        await db.Bookings.Where(b => b.Id == id).ExecuteUpdateAsync(b => b.SetProperty(x => x.BookingStatus, "CHECKED_IN"));
        Assert.Equal(PaymentOutcome.Invalid, (await service.RecordAsync(owner, id, cash)).Outcome);
        db.ChangeTracker.Clear();
        await using var otherDb = await fixture.CreateAppDbContextAsync();
        var receipts = await Task.WhenAll(service.RecordAsync(staff, id, cash),
            Service(otherDb).RecordAsync(staff, id, cash with { RequestId = Guid.NewGuid() }));
        Assert.Single(receipts, r => r.Outcome == PaymentOutcome.Saved);
        Assert.Single(receipts, r => r.Outcome == PaymentOutcome.Conflict);
        db.ChangeTracker.Clear();
        var partial = (await service.GetAsync(owner, id))!.Balance;
        Assert.Equal(200_000, partial.Outstanding);
        Assert.Equal("PARTIALLY_PAID", partial.Status);

        Saved(await service.RecordAsync(staff, id, cash with { RequestId = Guid.NewGuid(), Amount = 200_000 }));
        Assert.Equal(PaymentOutcome.Conflict, (await service.RecordAsync(staff, id, cash with { RequestId = Guid.NewGuid(), Amount = 1 })).Outcome);
        var settled = (await service.GetAsync(owner, id))!;
        Assert.Equal(0, settled.Balance.Outstanding);
        Assert.Equal(1_000_000, settled.Balance.Received);
        Assert.Equal("PAID_IN_FULL", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id)).PaymentStatus);
        Assert.Equal(5, settled.Entries.Count);
        Assert.All(settled.Entries.Where(x => x.Mode == "MANUAL"), x => Assert.StartsWith("PAY-", x.Code));
        Assert.Equal(2, await db.PaymentTransactions.CountAsync(p => p.BookingId == id && p.ConfirmedByStaffUserId == staff.UserId));
    }

    private static SqlPaymentService Service(AppDbContext db) =>
        new(db, new SqlServerApplicationLockManager(db, NullLogger<SqlServerApplicationLockManager>.Instance), TimeProvider.System);

    private static void Saved(PaymentResult result) => Assert.True(result.Outcome == PaymentOutcome.Saved, result.Message);
}
