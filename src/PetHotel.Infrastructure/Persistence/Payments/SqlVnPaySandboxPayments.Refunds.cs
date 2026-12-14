using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Payments;

public sealed partial class SqlVnPaySandboxPayments
{
    public async Task<bool> Refund(Guid paymentId, Guid refundId, Guid adminId, decimal amount, string? reason, CancellationToken ct)
    {
        reason = reason?.Trim();
        if ((!CanSimulate && !CanRefundProvider) || refundId == Guid.Empty || amount is <= 0 or > 1_000_000_000 ||
            decimal.Truncate(amount) != amount || reason is not { Length: > 0 and <= 300 }) return false;

        var request = await Write<RefundRequest?>(null, async () =>
        {
            var payment = await Payments.Include(p => p.Refunds).SingleOrDefaultAsync(p => p.Id == paymentId, ct);
            if (payment is null || payment.Status is not (Paid or Discrepancy) ||
                !(payment.IsSimulated ? CanSimulate : CanRefundProvider && payment.ProviderTransactionId is not null))
                return null;
            var old = await db.Set<VnPaySandboxRefund>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == refundId, ct);
            if (old is not null)
                return old.PaymentId == paymentId && old.Amount == amount && old.Reason == reason ? new(payment, old, false) : null;

            if (payment.Refunds.Any(r => r.Status is "PROCESSING" or "NEEDS_REVIEW")) return null;
            var max = payment.Amount - payment.Refunds.Where(r => r.Status != "REJECTED").Sum(r => r.Amount);
            if (amount > max) return null;
            if (db.BookingOnlineReceiptsEnabled && !payment.IsSimulated && payment.Status == Paid && payment.BookingId is Guid bookingId)
            {
                var booking = await db.Bookings.SingleAsync(b => b.Id == bookingId, ct);
                var (balance, reviewing) = await SqlPaymentService.ReadBookingBalanceAsync(db, booking, Now, ct);
                var allowed = booking.BookingStatus == "CANCELLED" ? balance.NetReceived : balance.Overpaid;
                if (reviewing || balance.Pending > 0 || await BookingOnlineSettlementHold.Exists(db, policy, bookingId, Now, ct) || amount > allowed)
                    return null;
            }
            if (db.GroomingOnlineReceiptsEnabled && !payment.IsSimulated && payment.Status == Paid && payment.GroomingAppointmentId is Guid appointmentId)
            {
                var detail = await grooming.Detail(new(adminId, "ADMIN"), appointmentId, ct);
                if (detail is null || detail.Pending > 0 || detail.HasOnlineSettlementHold || amount > detail.Overpaid) return null;
            }
            var refund = new VnPaySandboxRefund
            {
                Id = refundId, PaymentId = payment.Id, Amount = amount, Reason = reason,
                RequestedByUserId = adminId, CreatedAtUtc = Now
            };
            if (payment.IsSimulated)
            {
                refund.Status = Paid;
                refund.ConfirmedAtUtc = Now;
            }
            db.Add(refund);
            return new(payment, refund, !payment.IsSimulated);
        }, ct);
        if (request is null) return false;
        if (!request.Send) return true;

        // The request is committed before contacting the provider. Ambiguous replies stay reserved for reconciliation.
        var response = await gateway.Refund(request.Refund.Id, request.Payment.Id, request.Payment.CreatedAtUtc,
            request.Payment.ProviderTransactionId!, request.Refund.Amount, request.Payment.Amount == request.Refund.Amount, ct);
        await SetRefundResult(request.Refund, request.Payment, response, ct);
        return true;
    }

    public async Task QueryRefund(Guid paymentId, Guid refundId, string? providerRefundId, CancellationToken ct)
    {
        if (!CanRefundProvider || providerRefundId is not null && !ValidRefundNumber(providerRefundId)) return;
        var now = Now;
        var since = now.AddMinutes(-1);
        if (!await Payments.AnyAsync(p => p.Id == paymentId && !p.IsSimulated, ct)) return;
        var pending = db.Set<VnPaySandboxRefund>().Where(r => r.Id == refundId && r.PaymentId == paymentId &&
            (r.Status == "PROCESSING" || r.Status == "NEEDS_REVIEW") &&
            (r.ProviderRefundId != null || providerRefundId != null));
        if (await pending.Where(r => r.LastQueryAtUtc == null || r.LastQueryAtUtc < since)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LastQueryAtUtc, now), ct) != 1) return;
        var refund = await pending.AsNoTracking().SingleOrDefaultAsync(ct);
        if (refund is null) return;
        var payment = await Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId, ct);
        var reference = refund.ProviderRefundId ?? providerRefundId;
        var receipt = await gateway.Query(paymentId, payment.CreatedAtUtc, reference, ct);
        if (receipt is not null && receipt.ProviderTransactionId == reference)
            await SetRefundResult(refund, payment, receipt, ct);
    }

    private Task<bool> SetRefundResult(VnPaySandboxRefund sent, VnPaySandboxPayment payment, GatewayReceipt? receipt,
        CancellationToken ct) => Write(false, async () =>
    {
        var refund = await db.Set<VnPaySandboxRefund>().SingleAsync(r => r.Id == sent.Id, ct);
        if (refund.Status is Paid or "REJECTED") return true;
        if (receipt is null || receipt.RequestId != payment.Id || receipt.AmountInMinorUnits != refund.Amount * 100 ||
            receipt.TransactionType != (refund.Amount == payment.Amount ? "02" : "03") ||
            receipt.ProviderTransactionId == payment.ProviderTransactionId ||
            refund.ProviderRefundId is not null && refund.ProviderRefundId != receipt.ProviderTransactionId)
        {
            refund.Status = "NEEDS_REVIEW";
            return false;
        }

        var now = Now;
        if (receipt.ProviderTransactionId is { } id && ValidRefundNumber(id) && !await db.Set<VnPaySandboxRefund>().AnyAsync(r => r.Id != refund.Id && r.ProviderRefundId == id, ct))
            refund.ProviderRefundId = id;
        var key = $"{receipt.Source}:{receipt.Digest}";
        if (!await db.PaymentWebhookInboxes.AnyAsync(x => x.ProviderName == Provider && x.ProviderEventId == key, ct))
            AddInbox(key, refund.Id, receipt, now);

        if (receipt.Succeeded && refund.ProviderRefundId == receipt.ProviderTransactionId)
        {
            refund.Status = Paid;
            refund.ConfirmedAtUtc = receipt.PaidAtUtc ?? now;
            if (db.BookingOnlineReceiptsEnabled && !payment.IsSimulated && payment.Status == Paid && payment.BookingId is Guid bookingId)
                await RefreshBookingPaymentStatus(bookingId, 0, refund.Amount, ct);
        }
        else
            refund.Status = receipt.TransactionStatus == "09" || receipt.ResponseCode == "95" ? "REJECTED" : "NEEDS_REVIEW";
        return true;
    }, ct);

    private static bool ValidRefundNumber(string value) =>
        value.Length is > 0 and <= 15 && value.All(char.IsAsciiDigit) && value.Any(c => c != '0');

    private sealed record RefundRequest(VnPaySandboxPayment Payment, VnPaySandboxRefund Refund, bool Send);
}
