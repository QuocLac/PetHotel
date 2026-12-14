using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Integrations.VnPay;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Payments;

[Collection("IsolatedSqlServer")]
public sealed class VnPaySimulationSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task SimulationAndRefundDoNotTouchProviderAttemptOrActualBookingBalance()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var customer = await db.Roles.SingleAsync(r => r.NormalizedName == "CUSTOMER");
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = graph.CustomerAUser.Id, RoleId = customer.Id });
        var id = Guid.NewGuid();
        var day = DateOnly.FromDateTime(now);
        db.Bookings.Add(new Booking
        {
            Id = id, BookingCode = $"BK-{id:N}"[..22], CustomerId = graph.CustomerA.Id,
            CheckInDate = day, CheckOutDate = day.AddDays(2), BookingStatus = "CONFIRMED",
            ResponsibleStaffUserId = graph.StaffUser.Id, SubtotalRoomAmount = 500_000,
            FinalTotalAmount = 500_000, RequiredDepositAmount = 100_000, PaymentStatus = "DEPOSIT_PENDING",
            SubmittedAtUtc = now, UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var locks = new SqlServerApplicationLockManager(db, NullLogger<SqlServerApplicationLockManager>.Instance);
        var ledger = new SqlPaymentService(db, locks, TimeProvider.System);
        using var http = new HttpClient(new NoNetwork());
        var gateway = new VnPaySandboxGateway(http, new VnPayOptions
        {
            Environment = "Sandbox", TmnCode = "MYPET001", HashSecret = "fixture",
            PaymentUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html"
        }, TimeProvider.System);
        var service = new SqlVnPaySandboxPayments(db, locks, gateway, ledger, null!, TimeProvider.System,
            new SandboxPaymentPolicy(true, true, AllowCustomerCheckout: true));
        var owner = graph.CustomerAUser.Id;

        var external = await service.Start(owner, id, "DEPOSIT", false, default);
        var localPayment = await service.Start(owner, id, "DEPOSIT", true, default);
        Assert.NotNull(external);
        Assert.NotNull(localPayment);
        Assert.False(external.IsSimulated);
        Assert.True(localPayment.IsSimulated);
        Assert.NotEqual(external.Id, localPayment.Id);
        Assert.False(await service.Simulate(external.Id, owner, "SUCCEEDED", default));
        Assert.False(await service.Simulate(localPayment.Id, graph.CustomerBUser.Id, "SUCCEEDED", default));
        Assert.True(await service.Simulate(localPayment.Id, owner, "SUCCEEDED", default));

        await service.Query(external.Id, owner, false, default);
        var refundId = Guid.NewGuid();
        Assert.True(await service.Refund(localPayment.Id, refundId, graph.StaffUser.Id, 30_000, "Local fixture", default));
        Assert.True(await service.Refund(localPayment.Id, refundId, graph.StaffUser.Id, 30_000, "Local fixture", default));
        var result = await service.Detail(localPayment.Id, owner, false, default);
        Assert.NotNull(result);
        Assert.Equal("SUCCEEDED", result.Status);
        Assert.Null(result.ProviderTransactionId);
        var refund = Assert.Single(result.Refunds);
        Assert.Null(refund.ProviderRefundId);
        Assert.Equal(30_000, refund.Amount);
        Assert.Equal("PENDING_PROVIDER", (await service.Detail(external.Id, owner, false, default))!.Status);
        Assert.Equal(external.Id, Assert.Single(await service.ForCustomerOrder(owner, id, false, default)).Id);
        Assert.Empty(await service.ForCustomerOrder(graph.CustomerBUser.Id, id, false, default));
        Assert.Equal(500_000, (await ledger.GetAsync(new(owner, "CUSTOMER"), id))!.Balance.Outstanding);
        Assert.False(await db.PaymentTransactions.AnyAsync(p => p.BookingId == id));
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task StagingBookingHoldPreventsOverlappingReceiptsAndReleasesAfterConfirmedRefund()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var customer = await db.Roles.SingleAsync(r => r.NormalizedName == "CUSTOMER");
        var admin = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
        db.UserRoles.AddRange(
            new IdentityUserRole<Guid> { UserId = graph.CustomerAUser.Id, RoleId = customer.Id },
            new IdentityUserRole<Guid> { UserId = graph.StaffUser.Id, RoleId = admin.Id });
        var id = Guid.NewGuid();
        var day = DateOnly.FromDateTime(now);
        db.Bookings.Add(new Booking
        {
            Id = id, BookingCode = $"BK-{id:N}"[..22], CustomerId = graph.CustomerA.Id,
            CheckInDate = day, CheckOutDate = day.AddDays(2), BookingStatus = "CONFIRMED",
            ResponsibleStaffUserId = graph.StaffUser.Id, SubtotalRoomAmount = 500_000,
            FinalTotalAmount = 500_000, RequiredDepositAmount = 100_000, PaymentStatus = "DEPOSIT_PENDING",
            SubmittedAtUtc = now, UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var locks = new SqlServerApplicationLockManager(db, NullLogger<SqlServerApplicationLockManager>.Instance);
        var policy = new SandboxPaymentPolicy(false, false, AllowCustomerCheckout: true, ProtectStagingBookingPayments: true);
        var ledger = new SqlPaymentService(db, locks, TimeProvider.System, policy);
        var provider = new ReceiptGateway();
        var service = new SqlVnPaySandboxPayments(db, locks, provider, ledger, null!, TimeProvider.System, policy);
        var owner = new PaymentActor(graph.CustomerAUser.Id, "CUSTOMER");
        var operatorActor = new PaymentActor(graph.StaffUser.Id, "ADMIN");
        var cash = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Cash, 100_000, true, null, true);
        var transfer = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Transfer, 100_000, true, $"QA-{id:N}", false);

        // A live manual reservation must be resolved before the online channel starts.
        Assert.Equal(PaymentOutcome.Saved, (await ledger.RecordAsync(owner, id, transfer)).Outcome);
        Assert.Null(await service.Start(owner.UserId, id, "DEPOSIT", false, default));
        var manual = Assert.Single(await db.PaymentTransactions.AsNoTracking().Where(p => p.BookingId == id).ToArrayAsync());
        Assert.Equal(PaymentOutcome.Saved, (await ledger.ReviewAsync(operatorActor, id, manual.Id, new(false, false, "Fixture cancellation"))).Outcome);
        db.ChangeTracker.Clear();

        var external = await service.Start(owner.UserId, id, "DEPOSIT", false, default);
        Assert.NotNull(external);
        Assert.Equal(external.Id, (await service.Start(owner.UserId, id, "DEPOSIT", false, default))!.Id);
        Assert.Null(await service.Start(owner.UserId, id, "BALANCE", false, default));
        var held = (await ledger.GetAsync(operatorActor, id))!;
        Assert.True(held.HasOnlineSettlementHold);
        Assert.False(held.CanRecordCash);
        Assert.False(held.CanReportTransfer);
        Assert.Equal(PaymentOutcome.Conflict, (await ledger.RecordAsync(operatorActor, id, cash)).Outcome);

        var receipt = new GatewayReceipt(external.Id, (long)(external.Amount * 100), "00", "00",
            "918273645001", TimeProvider.System.GetUtcNow().UtcDateTime, new string('A', 64), "IPN");
        Assert.Equal("00", await service.Receive(receipt, default));
        Assert.Equal("02", await service.Receive(receipt, default));
        Assert.Equal("SUCCEEDED", (await service.Detail(external.Id, owner.UserId, false, default))!.Status);
        Assert.True((await ledger.GetAsync(owner, id))!.HasOnlineSettlementHold);
        Assert.Null(await service.Start(owner.UserId, id, "BALANCE", false, default));
        Assert.Equal(PaymentOutcome.Conflict, (await ledger.RecordAsync(operatorActor, id, cash)).Outcome);
        Assert.Equal(500_000m, (await ledger.GetAsync(owner, id))!.Balance.Outstanding);
        Assert.False(await db.PaymentTransactions.AnyAsync(p => p.BookingId == id && p.TransactionStatus == "SUCCEEDED"));

        // The provider response is a deterministic test double, not a live payment.
        var refundId = Guid.NewGuid();
        Assert.True(await service.Refund(external.Id, refundId, operatorActor.UserId, external.Amount, "Fixture refund", default));
        Assert.True(await service.Refund(external.Id, refundId, operatorActor.UserId, external.Amount, "Fixture refund", default));
        Assert.Equal(1, provider.RefundCalls);
        Assert.False((await ledger.GetAsync(operatorActor, id))!.HasOnlineSettlementHold);
        Assert.True((await ledger.GetAsync(operatorActor, id))!.CanRecordCash);
        Assert.Equal("SUCCEEDED", Assert.Single((await service.Detail(external.Id, owner.UserId, false, default))!.Refunds).Status);
        Assert.Equal(500_000m, (await ledger.GetAsync(owner, id))!.Balance.Outstanding);
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task LocalhostVerifiedOnlineReceiptsSettleBookingOnceAndRespectRefundLimit()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        var policy = new SandboxPaymentPolicy(true, true, AllowCustomerCheckout: true,
            AllowLocalProviderQuery: true, ProtectStagingBookingPayments: true, ApplyBookingOnlineReceipts: true);
        await using var db = await fixture.CreateAppDbContextAsync(paymentPolicy: policy);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var customer = await db.Roles.SingleAsync(r => r.NormalizedName == "CUSTOMER");
        var admin = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
        db.UserRoles.AddRange(
            new IdentityUserRole<Guid> { UserId = graph.CustomerAUser.Id, RoleId = customer.Id },
            new IdentityUserRole<Guid> { UserId = graph.StaffUser.Id, RoleId = admin.Id });
        var id = Guid.NewGuid();
        var day = DateOnly.FromDateTime(now);
        db.Bookings.Add(new Booking
        {
            Id = id, BookingCode = $"BK-{id:N}"[..22], CustomerId = graph.CustomerA.Id,
            CheckInDate = day, CheckOutDate = day.AddDays(2), BookingStatus = "CONFIRMED",
            ResponsibleStaffUserId = graph.StaffUser.Id, SubtotalRoomAmount = 500_000,
            FinalTotalAmount = 500_000, RequiredDepositAmount = 100_000, PaymentStatus = "DEPOSIT_PENDING",
            SubmittedAtUtc = now, UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var locks = new SqlServerApplicationLockManager(db, NullLogger<SqlServerApplicationLockManager>.Instance);
        var ledger = new SqlPaymentService(db, locks, TimeProvider.System, policy);
        var provider = new ReceiptGateway { RefundTransactionId = "918273645012" };
        var service = new SqlVnPaySandboxPayments(db, locks, provider, ledger, null!, TimeProvider.System, policy);
        var owner = new PaymentActor(graph.CustomerAUser.Id, "CUSTOMER");
        var operatorActor = new PaymentActor(graph.StaffUser.Id, "ADMIN");

        Assert.Null(await service.Start(owner.UserId, id, "BALANCE", false, default));
        Assert.Null(await service.Start(owner.UserId, id, "DEPOSIT", true, default));
        var deposit = await service.Start(owner.UserId, id, "DEPOSIT", false, default);
        Assert.NotNull(deposit);
        Assert.Equal(100_000m, deposit.Amount);
        Assert.Equal(deposit.Id, (await service.Start(owner.UserId, id, "DEPOSIT", false, default))!.Id);
        Assert.True((await ledger.GetAsync(operatorActor, id))!.HasOnlineSettlementHold);
        var cash = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Cash, 100_000, true, null, true);
        Assert.Equal(PaymentOutcome.Conflict, (await ledger.RecordAsync(operatorActor, id, cash)).Outcome);
        provider.QueryAnswer = new GatewayReceipt(deposit.Id, 10_000_000, "00", "00",
            "918273645011", TimeProvider.System.GetUtcNow().UtcDateTime, new string('C', 64), "QUERYDR", "01");
        await service.Query(deposit.Id, owner.UserId, false, default);
        await service.Query(deposit.Id, owner.UserId, false, default);

        var paid = (await ledger.GetAsync(owner, id))!;
        Assert.True(paid.IncludesOnlineReceipts);
        Assert.False(paid.HasOnlineSettlementHold);
        Assert.Equal(100_000m, paid.Balance.Received);
        Assert.Equal(0m, paid.Balance.DepositOutstanding);
        Assert.Equal(400_000m, paid.Balance.Outstanding);
        Assert.Equal("DEPOSIT_PAID", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id)).PaymentStatus);
        Assert.Equal(paid.Balance, (await ledger.GetAsync(operatorActor, id))!.Balance);
        Assert.Single(await service.ForBookingOrder(operatorActor, id, default));
        Assert.Empty(await service.ForBookingOrder(new(graph.CustomerBUser.Id, "CUSTOMER"), id, default));
        Assert.False(await service.Refund(deposit.Id, Guid.NewGuid(), operatorActor.UserId, 1_000, "No refund due", default));

        var remaining = await service.Start(owner.UserId, id, "BALANCE", false, default);
        Assert.NotNull(remaining);
        Assert.Equal(400_000m, remaining.Amount);
        provider.QueryAnswer = new GatewayReceipt(remaining.Id, 40_000_000, "00", "00",
            "918273645013", TimeProvider.System.GetUtcNow().UtcDateTime, new string('D', 64), "QUERYDR", "01");
        await service.Query(remaining.Id, owner.UserId, false, default);
        var settled = (await ledger.GetAsync(operatorActor, id))!;
        Assert.Equal(500_000m, settled.Balance.Received);
        Assert.Equal(0m, settled.Balance.Outstanding);
        Assert.Equal("PAID_IN_FULL", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id)).PaymentStatus);
        Assert.Equal(PaymentOutcome.Conflict, (await ledger.RecordAsync(operatorActor, id, cash)).Outcome);
        Assert.False(await db.PaymentTransactions.AnyAsync(p => p.BookingId == id));

        // Model a confirmed reduction of the order charge in this isolated fixture.
        var booking = await db.Bookings.SingleAsync(b => b.Id == id);
        booking.FinalTotalAmount = 450_000;
        booking.SubtotalRoomAmount = 450_000;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.False(await service.Refund(remaining.Id, Guid.NewGuid(), operatorActor.UserId, 50_001, "Too much", default));
        var refundId = Guid.NewGuid();
        Assert.True(await service.Refund(remaining.Id, refundId, operatorActor.UserId, 50_000, "Charge reduced", default));
        Assert.True(await service.Refund(remaining.Id, refundId, operatorActor.UserId, 50_000, "Charge reduced", default));
        Assert.Equal(1, provider.RefundCalls);
        var refunded = (await ledger.GetAsync(owner, id))!.Balance;
        Assert.Equal(50_000m, refunded.Refunded);
        Assert.Equal(450_000m, refunded.NetReceived);
        Assert.Equal(0m, refunded.Outstanding);
        Assert.Equal(0m, refunded.Overpaid);
        Assert.Equal("PAID_IN_FULL", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id)).PaymentStatus);
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task SpaVerifiedReceiptAllowsHandoverAndRefundOnlyOverpayment()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        var policy = new SandboxPaymentPolicy(false, false, AllowCustomerCheckout: true,
            ApplyGroomingOnlineReceipts: true);
        await using var db = await fixture.CreateAppDbContextAsync(paymentPolicy: policy);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var id = Guid.NewGuid();
        var offer = new GroomingService { Id = Guid.NewGuid(), Name = "Spa receipt test",
            Category = new() { Id = Guid.NewGuid(), Name = "Spa " + id.ToString("N") } };
        var rate = new GroomingRate { Id = Guid.NewGuid(), ServiceId = offer.Id, Species = graph.PetA1.Species,
            Coat = "SHORT", Price = 230_000, Minutes = 60, BufferMinutes = 15 };
        offer.Rates.Add(rate);
        db.Add(offer);
        var line = GroomingRules.Snapshot(offer, rate);
        line.Status = GroomingLineStatus.Completed;
        db.Add(new GroomingAppointment
        {
            Id = id, RequestKey = Guid.NewGuid(), CustomerId = graph.CustomerA.Id, PetId = graph.PetA1.Id,
            PetName = graph.PetA1.Name, Species = graph.PetA1.Species, Coat = "SHORT",
            QuotedWeightKg = graph.PetA1.WeightKg, IntakeWeightKg = graph.PetA1.WeightKg,
            StaffUserId = graph.StaffUser.Id, PerformedByUserId = graph.StaffUser.Id,
            Status = GroomingStatus.ReadyForPickup, StartsAtUtc = now.AddHours(-2), ReservedUntilUtc = now.AddHours(-1),
            CreatedAtUtc = now.AddDays(-1), ConfirmedAtUtc = now.AddHours(-3), CheckedInAtUtc = now.AddHours(-2),
            StartedAtUtc = now.AddHours(-2), WorkEndedAtUtc = now.AddHours(-1),
            OriginalQuote = 230_000, FinalAmount = 230_000, Lines = [line]
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var locks = new SqlServerApplicationLockManager(db, NullLogger<SqlServerApplicationLockManager>.Instance);
        var catalog = new SqlGroomingCatalog(db, locks, TimeProvider.System);
        var appointments = new SqlGroomingAppointments(db, catalog, null!, TimeProvider.System);
        var provider = new ReceiptGateway { RefundTransactionId = "918273645022" };
        var service = new SqlVnPaySandboxPayments(db, locks, provider, null!, appointments, TimeProvider.System, policy);
        var owner = new GroomingActor(graph.CustomerAUser.Id, "CUSTOMER");
        var admin = new GroomingActor(graph.StaffUser.Id, "ADMIN");
        var handover = new GroomingCommand(GroomingAction.HandOver, "Đã xác minh người đón", null, null, null, true, null, null);
        var cash = new GroomingPaymentCommand(GroomingPaymentAction.RecordCash, Guid.NewGuid(), 230_000, null, null, true);

        Assert.Equal(409, (await appointments.Operate(admin, id, handover, default)).Status);
        Assert.Null(await service.Start(graph.CustomerBUser.Id, id, "GROOMING", false, default));
        var payment = await service.Start(owner.UserId, id, "GROOMING", false, default);
        Assert.NotNull(payment);
        Assert.Equal(230_000m, payment.Amount);
        Assert.True((await appointments.Detail(owner, id, default))!.HasOnlineSettlementHold);
        Assert.Equal(409, (await appointments.Payment(admin, id, cash, default)).Status);
        var receipt = new GatewayReceipt(payment.Id, 23_000_000, "00", "00",
            "918273645021", TimeProvider.System.GetUtcNow().UtcDateTime, new string('E', 64), "IPN");
        Assert.Equal("00", await service.Receive(receipt, default));
        Assert.Equal("02", await service.Receive(receipt, default));
        var detail = (await appointments.Detail(owner, id, default))!;
        Assert.Equal(230_000m, detail.Received);
        Assert.Equal(0m, detail.Outstanding);
        Assert.False(detail.HasOnlineSettlementHold);
        Assert.Equal(detail.Received, (await appointments.Detail(admin, id, default))!.Received);
        Assert.Single(await service.ForGroomingOrder(admin, id, default));
        Assert.Empty(await service.ForGroomingOrder(new(graph.CustomerBUser.Id, "CUSTOMER"), id, default));
        Assert.Null(await service.Start(owner.UserId, id, "GROOMING", false, default));
        Assert.Equal(409, (await appointments.Payment(admin, id, cash, default)).Status);
        Assert.False(await service.Refund(payment.Id, Guid.NewGuid(), admin.UserId, 1_000, "No refund due", default));

        var reduction = new GroomingPaymentCommand(GroomingPaymentAction.ReduceCharge, Guid.NewGuid(), 30_000,
            "QA-ADJUST", null, false, "Giảm phí dịch vụ");
        Assert.True((await appointments.Payment(admin, id, reduction, default)).Succeeded);
        Assert.Equal(409, (await appointments.Operate(admin, id, handover, default)).Status);
        Assert.False(await service.Refund(payment.Id, Guid.NewGuid(), admin.UserId, 30_001, "Too much", default));
        var refundId = Guid.NewGuid();
        Assert.True(await service.Refund(payment.Id, refundId, admin.UserId, 30_000, "Charge reduction", default));
        Assert.True(await service.Refund(payment.Id, refundId, admin.UserId, 30_000, "Charge reduction", default));
        Assert.Equal(1, provider.RefundCalls);
        var adjusted = (await appointments.Detail(owner, id, default))!;
        Assert.Equal(200_000m, adjusted.Received);
        Assert.Equal(200_000m, adjusted.AmountDue);
        Assert.Equal(0m, adjusted.Overpaid);
        Assert.True((await appointments.Operate(admin, id, handover, default)).Succeeded);
        Assert.Equal(GroomingStatus.Completed, (await appointments.Detail(owner, id, default))!.Appointment.Status);
    }

    private sealed class ReceiptGateway : ISandboxGateway
    {
        public bool Enabled => true;
        public int RefundCalls { get; private set; }
        public GatewayReceipt? QueryAnswer { get; set; }
        public string RefundTransactionId { get; init; } = "918273645002";
        public Uri PaymentUrl(Guid id, decimal amount, DateTime createdAtUtc, DateTime expiresAtUtc, string ip)
            => throw new InvalidOperationException("No external checkout in SQL test.");
        public GatewayReceipt? ReadCallback(IReadOnlyDictionary<string, string> fields)
            => throw new InvalidOperationException("This test exercises the service after signature validation.");
        public Task<GatewayReceipt?> Query(Guid id, DateTime createdAtUtc, string? transactionNo, CancellationToken ct)
            => Task.FromResult(QueryAnswer);
        public Task<GatewayReceipt?> Refund(Guid refundId, Guid originalId, DateTime originalCreatedAtUtc,
            string originalTransactionNo, decimal amount, bool full, CancellationToken ct)
        {
            RefundCalls++;
            return Task.FromResult<GatewayReceipt?>(new GatewayReceipt(originalId, (long)(amount * 100), "00", "00",
                RefundTransactionId, TimeProvider.System.GetUtcNow().UtcDateTime,
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(refundId.ToString("N")))),
                "REFUND", full ? "02" : "03"));
        }
    }

    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new InvalidOperationException("Local simulation attempted to contact a provider.");
    }
}
