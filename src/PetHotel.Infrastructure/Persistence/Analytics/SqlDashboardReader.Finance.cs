using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    private sealed class CashEvent
    {
        public Guid Id { get; init; }
        public Guid OrderId { get; init; }
        public string Code { get; init; } = "";
        public DateTime At { get; init; }
        public string Method { get; init; } = string.Empty;
        public decimal Amount { get; init; }
        public required bool Refund { get; init; }
    }
    private const int MaxDetailedRows = 25_000;

    private async Task<FinancialSummary> Finance(AnalyticsPeriod period, string service, Guid? customerId, CancellationToken ct)
    {
        var lower = period.StartUtc;
        var upper = period.EndUtc;
        var now = clock.GetUtcNow().UtcDateTime;
        var stays = db.Bookings.AsNoTracking().Where(b => customerId == null || b.CustomerId == customerId);
        var spa = Grooming.Where(g => g.BookingAddonItemId == null && (customerId == null || g.CustomerId == customerId));
        var receipts = db.PaymentTransactions.AsNoTracking().Where(p => p.EnvironmentMode != "SANDBOX");
        var refunds = db.RefundTransactions.AsNoTracking().Where(p => p.EnvironmentMode != "SANDBOX");
        var spaPayments = db.Set<GroomingPayment>().AsNoTracking();
        var days = new List<FinancialDay>();
        decimal delivered = 0, addons = 0, discount = 0, pending = 0, refundPending = 0;
        decimal? outstanding = 0;
        var unknownDate = 0;

        if (Includes(service, "stay"))
        {
            var scopedReceipts = from p in receipts join b in stays on p.BookingId equals b.Id select p;
            var scopedRefunds = from p in refunds join b in stays on p.BookingId equals b.Id select p;
            var completed = RecognizedServices.Hotel(db, lower, upper, customerId);
            var charges = await completed.GroupBy(_ => 1).Select(g => new
            {
                Total = g.Sum(b => b.Net), Addons = g.Sum(b => b.Addons),
                Discounts = g.Sum(b => b.Discount)
            }).FirstOrDefaultAsync(ct);
            delivered += charges?.Total ?? 0;
            addons += charges?.Addons ?? 0;
            discount += charges?.Discounts ?? 0;
            await AddCashDays(days, ReceiptEvents(scopedReceipts, lower, upper), "stay", ct);
            await AddCashDays(days, RefundEvents(scopedRefunds, lower, upper), "stay", ct);

            unknownDate += await scopedReceipts.CountAsync(p => p.TransactionStatus == "SUCCEEDED" && (p.ReconciliationStatus == "MATCHED" || p.ReconciliationStatus == "NOT_REQUIRED") && p.PaidAtUtc == null &&
                p.CreatedAtUtc >= lower && p.CreatedAtUtc < upper, ct);
            unknownDate += await scopedRefunds.CountAsync(r => r.RefundStatus == "SUCCEEDED" && (r.ReconciliationStatus == "MATCHED" || r.ReconciliationStatus == "NOT_REQUIRED") && r.RefundedAtUtc == null &&
                r.CreatedAtUtc >= lower && r.CreatedAtUtc < upper, ct);
            pending += await scopedReceipts.Where(p => p.CreatedAtUtc >= lower && p.CreatedAtUtc < upper &&
                (p.ReconciliationStatus == "DISCREPANCY" || p.ReconciliationStatus == "UNRECONCILED" && p.TransactionStatus == "SUCCEEDED" || p.TransactionStatus == "INITIATED" ||
                 p.TransactionStatus == "PENDING_PROVIDER" && (p.ExpiresAtUtc == null || p.ExpiresAtUtc > now)))
                .SumAsync(p => p.Amount, ct);
            refundPending += await scopedRefunds.Where(r => r.CreatedAtUtc >= lower && r.CreatedAtUtc < upper &&
                (r.RefundStatus == "PENDING_APPROVAL" || r.RefundStatus == "APPROVED_PROCESSING"))
                .SumAsync(r => r.RefundAmount, ct);

            var balances = await stays.Where(b => b.SubmittedAtUtc >= lower && b.SubmittedAtUtc < upper &&
                    (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN" || b.BookingStatus == "CHECKED_OUT"))
                .OrderBy(b => b.Id).Select(b => new
                {
                    Charge = b.FinalTotalAmount,
                    Paid = receipts.Where(p => p.BookingId == b.Id && p.TransactionStatus == "SUCCEEDED" && (p.ReconciliationStatus == "MATCHED" || p.ReconciliationStatus == "NOT_REQUIRED"))
                        .Sum(p => (decimal?)p.Amount) ?? 0,
                    Refund = refunds.Where(r => r.BookingId == b.Id && r.RefundStatus == "SUCCEEDED" && (r.ReconciliationStatus == "MATCHED" || r.ReconciliationStatus == "NOT_REQUIRED"))
                        .Sum(r => (decimal?)r.RefundAmount) ?? 0
                }).Take(MaxDetailedRows + 1).ToArrayAsync(ct);
            outstanding = balances.Length > MaxDetailedRows ? null : balances.Sum(b => Math.Max(0, b.Charge - b.Paid + b.Refund));
        }

        if (Includes(service, "spa"))
        {
            var payments = from p in spaPayments join a in spa on p.AppointmentId equals a.Id select p;
            delivered += await RecognizedServices.Spa(db, lower, upper, customerId).SumAsync(a => a.Net, ct);
            await AddCashDays(days, SpaEvents(payments, lower, upper), "spa", ct);
            unknownDate += await payments.CountAsync(p => p.Status == GroomingPaymentStatus.Confirmed && p.ConfirmedAtUtc == null &&
                p.RecordedAtUtc >= lower && p.RecordedAtUtc < upper, ct);
            pending += await payments.Where(p => p.Status == GroomingPaymentStatus.Pending && p.Kind != GroomingPaymentKind.Refund &&
                p.RecordedAtUtc >= lower && p.RecordedAtUtc < upper).SumAsync(p => p.Amount, ct);
            refundPending += await payments.Where(p => p.Status == GroomingPaymentStatus.Pending && p.Kind == GroomingPaymentKind.Refund &&
                p.RecordedAtUtc >= lower && p.RecordedAtUtc < upper).SumAsync(p => p.Amount, ct);

            var balances = await spa.Where(a => a.CreatedAtUtc >= lower && a.CreatedAtUtc < upper && a.FinalAmount != null &&
                    (a.Status == GroomingStatus.ReadyForPickup || a.Status == GroomingStatus.Completed || a.Status == GroomingStatus.Interrupted))
                .OrderBy(a => a.Id).Select(a => new
                {
                    Charge = a.FinalAmount!.Value - (a.Adjustments.Sum(x => (decimal?)x.Reduction) ?? 0),
                    Paid = spaPayments.Where(p => p.AppointmentId == a.Id && p.Status == GroomingPaymentStatus.Confirmed)
                        .Sum(p => (decimal?)(p.Kind == GroomingPaymentKind.Refund ? -p.Amount : p.Amount)) ?? 0
                }).Take(MaxDetailedRows + 1).ToArrayAsync(ct);
            outstanding = balances.Length > MaxDetailedRows ? null : outstanding + balances.Sum(a => Math.Max(0, a.Charge - a.Paid));
        }

        return new(delivered, addons, discount, days.Sum(x => x.Received), days.Sum(x => x.Refunded), outstanding,
            pending, refundPending, unknownDate, days.OrderBy(d => d.Date).ThenBy(d => d.Service).ThenBy(d => d.Method).ToArray());
    }

    private static async Task AddCashDays(List<FinancialDay> days, IQueryable<CashEvent> events, string service, CancellationToken ct)
    {
        var sums = await events.GroupBy(e => new { Day = e.At.AddHours(7).Date, e.Method })
            .Select(g => new { g.Key.Day, g.Key.Method, Received = g.Sum(e => e.Refund ? 0 : e.Amount),
                Refunded = g.Sum(e => e.Refund ? e.Amount : 0) }).ToArrayAsync(ct);
        days.AddRange(sums.Select(x => new FinancialDay(DateOnly.FromDateTime(x.Day), service, x.Method, x.Received, x.Refunded)));
    }
}
