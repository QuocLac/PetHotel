using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Payments;

public sealed partial class SqlVnPaySandboxPayments(AppDbContext db, IApplicationLockManager locks, ISandboxGateway gateway,
    IPaymentService bookingPayments, SqlGroomingAppointments grooming, TimeProvider clock, SandboxPaymentPolicy policy)
{
    private const string Provider = "VNPAY_SANDBOX";
    private const string Pending = "PENDING_PROVIDER";
    private const string Paid = "SUCCEEDED";
    private const string Discrepancy = "DISCREPANCY";
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DbSet<VnPaySandboxPayment> Payments => db.Set<VnPaySandboxPayment>();

    public bool CanOpenCheckout => policy.AllowCustomerCheckout && gateway.Enabled && (!policy.HasLocalReturnUrl || policy.CanSimulate);
    public bool CanSimulate => policy.CanSimulate;
    public bool CanUseProviderBackOffice => gateway.Enabled && policy.CanUseProviderBackOffice;
    public bool CanQueryProvider => gateway.Enabled && policy.CanQueryProvider;
    public bool CanRefundProvider => CanUseProviderBackOffice || (db.BookingOnlineReceiptsEnabled && CanQueryProvider);

    public async Task<VnPaySandboxPayment?> Start(Guid userId, Guid target, string purpose, bool simulate, CancellationToken ct)
    {
        if (!(simulate ? CanSimulate : CanOpenCheckout) || userId == Guid.Empty || purpose is not ("GROOMING" or "DEPOSIT" or "BALANCE")) return null;
        if (simulate && (purpose == "GROOMING" ? db.GroomingOnlineReceiptsEnabled : db.BookingOnlineReceiptsEnabled)) return null;
        return await Write<VnPaySandboxPayment?>(null, async () =>
        {
            var now = Now;
            var purposeLimit = await Obligation(userId, target, purpose, ct);
            if (purposeLimit is null) return null;
            var rows = await Target(target, purpose).Include(p => p.Refunds)
                .Where(x => x.CustomerUserId == userId && x.IsSimulated == simulate && (x.Status == Pending || x.Status == Paid || x.Status == Discrepancy))
                .ToListAsync(ct);
            if (rows.Any(p => p.Status == Discrepancy &&
                p.Amount > p.Refunds.Where(r => r.Status == Paid).Sum(r => r.Amount))) return null;
            foreach (var expired in rows.Where(p => p.Status == Pending && p.ExpiresAtUtc <= now))
                expired.Status = "EXPIRED";
            var open = rows.SingleOrDefault(p => p.Status == Pending && p.ExpiresAtUtc > now);
            if (open is not null) return open.Purpose == purpose ? open : null;
            // Until staged settlement/refunds are unified, do not collect a second online
            // receipt against an order whose previous test receipt is still held separately.
            if (policy.ProtectStagingBookingPayments && !db.BookingOnlineReceiptsEnabled && !simulate && purpose != "GROOMING" && Net(rows) > 0)
                return null;

            var integrated = !simulate && (purpose == "GROOMING" ? db.GroomingOnlineReceiptsEnabled : db.BookingOnlineReceiptsEnabled);
            var amount = Math.Min(purposeLimit.Value.Overall - (integrated ? 0 : Net(rows)),
                purposeLimit.Value.ByPurpose - (integrated ? 0 : Net(rows, purpose == "DEPOSIT" ? purpose : null)));
            if (amount is < 5000 or > 1_000_000_000 || decimal.Truncate(amount) != amount) return null;

            var payment = new VnPaySandboxPayment
            {
                Id = Guid.NewGuid(), CustomerUserId = userId, BookingId = purpose == "GROOMING" ? null : target,
                GroomingAppointmentId = purpose == "GROOMING" ? target : null, Purpose = purpose, Amount = amount, IsSimulated = simulate,
                CreatedAtUtc = now, ExpiresAtUtc = now.AddMinutes(15)
            };
            Payments.Add(payment);
            return payment;
        }, ct);
    }

    public Uri Link(VnPaySandboxPayment payment, string ip) =>
        gateway.PaymentUrl(payment.Id, payment.Amount, payment.CreatedAtUtc, payment.ExpiresAtUtc, ip);

    public GatewayReceipt? Interpret(IReadOnlyDictionary<string, string> fields) => gateway.ReadCallback(fields);

    public Task<VnPaySandboxPayment?> Detail(Guid id, Guid user, bool admin, CancellationToken ct) =>
        Payments.AsNoTracking().Include(x => x.Refunds).SingleOrDefaultAsync(x => x.Id == id && (admin || x.CustomerUserId == user), ct);

    public Task<VnPaySandboxPayment[]> ForCustomerOrder(Guid user, Guid target, bool spa, CancellationToken ct) =>
        !CanOpenCheckout && !policy.ProtectStagingBookingPayments ? Task.FromResult(Array.Empty<VnPaySandboxPayment>()) : Target(target, spa ? "GROOMING" : "BALANCE").AsNoTracking().Include(x => x.Refunds)
            .Where(x => x.CustomerUserId == user && !x.IsSimulated)
            .OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToArrayAsync(ct);

    public async Task<VnPaySandboxPayment[]> ForBookingOrder(PaymentActor actor, Guid bookingId, CancellationToken ct)
    {
        if (!CanOpenCheckout && !policy.ProtectStagingBookingPayments || await bookingPayments.GetAsync(actor, bookingId, ct) is null) return [];
        return await Target(bookingId, "BALANCE").AsNoTracking().Include(p => p.Refunds)
            .Where(p => !p.IsSimulated).OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id).ToArrayAsync(ct);
    }

    public async Task<VnPaySandboxPayment[]> ForGroomingOrder(GroomingActor actor, Guid appointmentId, CancellationToken ct)
    {
        if (!CanOpenCheckout && !db.GroomingOnlineReceiptsEnabled || await grooming.Detail(actor, appointmentId, ct) is null) return [];
        return await Target(appointmentId, "GROOMING").AsNoTracking().Include(p => p.Refunds)
            .Where(p => !p.IsSimulated).OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id).ToArrayAsync(ct);
    }

    public Task<VnPaySandboxPayment[]> ListForReconciliation(int page, CancellationToken ct) =>
        Payments.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Skip((Math.Clamp(page, 1, 1000) - 1) * 30).Take(31).ToArrayAsync(ct);

    public Task<string> Receive(GatewayReceipt notice, CancellationToken ct) =>
        CanUseProviderBackOffice ? ApplyProviderResult(notice, ct) : Task.FromResult("99");

    private Task<string> ApplyProviderResult(GatewayReceipt notice, CancellationToken ct) => Write("99", async () =>
    {
        var payment = await Payments.SingleOrDefaultAsync(x => x.Id == notice.RequestId, ct);
        if (payment is null || payment.IsSimulated) return "01";
        if (notice.AmountInMinorUnits != payment.Amount * 100) return "04";
        if (payment.ProviderTransactionId is not null) return "02";
        if (notice.Source == "QUERYDR" && notice.TransactionType is not (null or "" or "01")) return "99";
        if (notice.Source == "QUERYDR" && notice.ResponseCode != "00" || notice.TransactionStatus == "01")
            return "99";

        var eventKey = $"{notice.Source}:{notice.Digest}";
        if (await db.PaymentWebhookInboxes.AnyAsync(x => x.ProviderName == Provider && x.ProviderEventId == eventKey, ct)) return "02";
        var now = Now;
        if (notice.Succeeded)
        {
            if (await Payments.AnyAsync(x => x.ProviderTransactionId == notice.ProviderTransactionId, ct)) return "02";
            payment.ProviderTransactionId = notice.ProviderTransactionId;
            await Confirm(payment, notice.PaidAtUtc ?? now, ct);
        }
        else if (payment.Status == Pending)
        {
            payment.Status = notice.ResponseCode == "24" ? "CANCELLED" : "FAILED";
            payment.Note = $"PROVIDER_{notice.ResponseCode}_{notice.TransactionStatus}";
        }
        AddInbox(eventKey, payment.Id, notice, now);
        return "00";
    }, ct);

    public Task<bool> Simulate(Guid id, Guid user, string? outcome, CancellationToken ct)
    {
        if (!CanSimulate || outcome is not ("SUCCEEDED" or "FAILED" or "CANCELLED") || user == Guid.Empty)
            return Task.FromResult(false);
        return Write(false, async () =>
        {
            var payment = await Payments.SingleOrDefaultAsync(x => x.Id == id && x.CustomerUserId == user && x.IsSimulated, ct);
            if (payment is null || payment.Status != Pending || payment.ExpiresAtUtc <= Now) return false;
            if (outcome == Paid)
                await Confirm(payment, Now, ct);
            else
                payment.Status = outcome;
            return true;
        }, ct);
    }

    private async Task Confirm(VnPaySandboxPayment payment, DateTime paidAt, CancellationToken ct)
    {
        var target = payment.BookingId ?? payment.GroomingAppointmentId!.Value;
        var current = await Obligation(payment.CustomerUserId, target, payment.Purpose, ct);
        var historical = await Target(target, payment.Purpose).AsNoTracking()
            .Where(x => x.Id != payment.Id && x.IsSimulated == payment.IsSimulated)
            .Include(x => x.Refunds).ToArrayAsync(ct);
        var integrated = !payment.IsSimulated && (payment.BookingId is not null ? db.BookingOnlineReceiptsEnabled : db.GroomingOnlineReceiptsEnabled);
        var credited = current is { } balance && payment.Amount <= balance.Overall - (integrated ? 0 : Net(historical)) &&
            payment.Amount <= balance.ByPurpose - (integrated ? 0 : Net(historical, payment.Purpose == "DEPOSIT" ? "DEPOSIT" : null));
        var inWindow = paidAt >= payment.CreatedAtUtc.AddSeconds(-1) && paidAt <= payment.ExpiresAtUtc && payment.Status == Pending;
        payment.ConfirmedAtUtc = paidAt;
        payment.Status = inWindow && credited ? Paid : Discrepancy;
        payment.Note = payment.Status == Discrepancy ? (!inWindow ? "OUTSIDE_PAYMENT_WINDOW" : "BALANCE_CHANGED") : null;
        if (integrated && payment.Status == Paid && payment.BookingId is Guid bookingId)
            await RefreshBookingPaymentStatus(bookingId, payment.Amount, 0, ct);
    }


    public async Task Query(Guid id, Guid user, bool admin, CancellationToken ct)
    {
        if (!CanQueryProvider) return;
        var now = Now;
        var since = now.AddSeconds(-30);
        var owned = Payments.Where(x => x.Id == id && !x.IsSimulated && (admin || x.CustomerUserId == user));
        if (await owned.Where(x => x.ProviderTransactionId == null && (x.LastQueryAtUtc == null || x.LastQueryAtUtc < since))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LastQueryAtUtc, now), ct) != 1) return;
        var row = await owned.AsNoTracking().SingleAsync(ct);
        var answer = await gateway.Query(id, row.CreatedAtUtc, null, ct);
        if (answer is { Source: "QUERYDR" } && answer.RequestId == id) await ApplyProviderResult(answer, ct);
    }

    private IQueryable<VnPaySandboxPayment> Target(Guid id, string purpose) => purpose == "GROOMING"
        ? Payments.Where(x => x.GroomingAppointmentId == id)
        : Payments.Where(x => x.BookingId == id);

    private async Task<(decimal Overall, decimal ByPurpose)?> Obligation(Guid userId, Guid target, string purpose, CancellationToken ct)
    {
        if (purpose == "GROOMING")
        {
            var detail = await grooming.Detail(new(userId, "CUSTOMER"), target, ct);
            if (detail?.Appointment is not { BookingAddonItemId: null, FinalAmount: not null }) return null;
            if (db.GroomingOnlineReceiptsEnabled && (detail.Pending > 0 || detail.HasOnlineReconciliation)) return null;
            var amount = Math.Max(0, detail.Outstanding - detail.Pending);
            return (amount, amount);
        }

        var stay = await bookingPayments.GetAsync(new(userId, "CUSTOMER"), target, ct);
        if (stay is null || !stay.IsPayable || stay.IsRefundInProgress || purpose == "BALANCE" && stay.DepositOnly) return null;
        // Avoid starting or crediting an overlapping channel while a manual receipt awaits review.
        if (policy.ProtectStagingBookingPayments && stay.Balance.Pending > 0) return null;
        if (db.BookingOnlineReceiptsEnabled && purpose == "BALANCE" && stay.Balance.DepositOutstanding > 0) return null;
        return (stay.Balance.Available, purpose == "DEPOSIT" ? stay.Balance.AvailableDeposit : stay.Balance.Available);
    }

    private async Task RefreshBookingPaymentStatus(Guid id, decimal receivedDelta, decimal refundDelta, CancellationToken ct)
    {
        var booking = await db.Bookings.SingleAsync(b => b.Id == id, ct);
        var (balance, _) = await SqlPaymentService.ReadBookingBalanceAsync(db, booking, Now, ct);
        var revised = balance with { Received = balance.Received + receivedDelta, Refunded = balance.Refunded + refundDelta };
        booking.PaymentStatus = booking.BookingStatus == "CANCELLED"
            ? revised.NetReceived == 0 ? "REFUNDED" : "PARTIALLY_REFUNDED"
            : revised.Status;
        booking.UpdatedAtUtc = Now;
    }

    private static decimal Net(IEnumerable<VnPaySandboxPayment> source, string? purpose = null) =>
        source.Where(p => (purpose is null || p.Purpose == purpose) && p.Status == Paid)
            .Sum(p => p.Amount - p.Refunds.Where(r => r.Status == Paid).Sum(r => r.Amount));

    private void AddInbox(string key, Guid id, GatewayReceipt notice, DateTime now) =>
        db.PaymentWebhookInboxes.Add(new PaymentWebhookInbox
        {
            ProviderName = Provider, ProviderEventId = key, EventType = notice.Source,
            SignatureVerified = true, PayloadSha256 = notice.Digest, SanitizedSummary = $"sandbox:{id:N}",
            ProcessingStatus = "PROCESSED", ReceivedAtUtc = now, ProcessedAtUtc = now
        });

    private async Task<T> Write<T>(T unavailable, Func<Task<T>> action, CancellationToken ct)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (!(await locks.AcquireMultipleAsync([ApplicationLockResource.Inventory, ApplicationLockResource.AdminInvariant],
                cancellationToken: ct)).IsAcquired) return unavailable;
            var result = await action();
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 1205 or 1222 or 2601 or 2627 })
        { return unavailable; }
        catch (SqlException e) when (e.Number is 1205 or 1222) { return unavailable; }
        finally { db.ChangeTracker.Clear(); }
    }
}
