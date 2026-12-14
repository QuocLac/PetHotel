using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    private static IQueryable<CashEvent> ReceiptEvents(IQueryable<PaymentTransaction> payments, DateTime lower, DateTime upper) =>
        payments.Where(p => p.EnvironmentMode != "SANDBOX" && p.TransactionStatus == "SUCCEEDED" &&
            (p.ReconciliationStatus == "MATCHED" || p.ReconciliationStatus == "NOT_REQUIRED") && p.PaidAtUtc >= lower && p.PaidAtUtc < upper)
            .Select(p => new CashEvent { Id = p.Id, OrderId = p.BookingId, Code = p.PaymentCode,
                At = p.PaidAtUtc!.Value, Method = p.PaymentMethod, Amount = p.Amount, Refund = false });

    private static IQueryable<CashEvent> RefundEvents(IQueryable<RefundTransaction> refunds, DateTime lower, DateTime upper) =>
        refunds.Where(r => r.EnvironmentMode != "SANDBOX" && r.RefundStatus == "SUCCEEDED" &&
            (r.ReconciliationStatus == "MATCHED" || r.ReconciliationStatus == "NOT_REQUIRED") && r.RefundedAtUtc >= lower && r.RefundedAtUtc < upper)
            .Select(r => new CashEvent { Id = r.Id, OrderId = r.BookingId, Code = r.RefundCode,
                At = r.RefundedAtUtc!.Value, Method = r.RefundMethod, Amount = r.RefundAmount, Refund = true });

    private IQueryable<CashEvent> SpaEvents(IQueryable<GroomingPayment> payments, DateTime lower, DateTime upper) =>
        from p in payments
        join original in db.Set<GroomingPayment>().AsNoTracking() on p.RefundedPaymentId equals (Guid?)original.Id into originals
        from original in originals.DefaultIfEmpty()
        where p.Status == GroomingPaymentStatus.Confirmed && p.ConfirmedAtUtc >= lower && p.ConfirmedAtUtc < upper
        select new CashEvent
        {
            Id = p.Id, OrderId = p.AppointmentId,
            At = p.ConfirmedAtUtc!.Value, Method = p.Kind == GroomingPaymentKind.Cash ||
                p.Kind == GroomingPaymentKind.Refund && original != null && original.Kind == GroomingPaymentKind.Cash
                    ? "CASH_AT_COUNTER" : "BANK_TRANSFER_VERIFIED",
            Amount = p.Amount, Refund = p.Kind == GroomingPaymentKind.Refund
        };


    public async Task<CashLedgerPage?> Ledger(WorkspaceActor actor, AnalyticsPeriod period, string service, int page, CancellationToken ct)
    {
        if (service is not ("stay" or "spa") || await CheckActor(actor, "ADMIN", ct) is null) return null;
        const int size = 30;
        const int maxPages = 50;
        page = Math.Clamp(page, 1, maxPages);
        var lower = period.StartUtc;
        var upper = period.EndUtc;

        IQueryable<CashEvent>[] sources = service == "stay"
            ? [ReceiptEvents(db.PaymentTransactions.AsNoTracking(), lower, upper),
               RefundEvents(db.RefundTransactions.AsNoTracking(), lower, upper)]
            : [SpaEvents(from p in db.Set<GroomingPayment>().AsNoTracking()
                       join a in Grooming on p.AppointmentId equals a.Id
                       where a.BookingAddonItemId == null select p, lower, upper)];

        var total = 0;
        var candidates = new List<CashEvent>();
        foreach (var source in sources)
        {
            total += await source.CountAsync(ct);
            candidates.AddRange(await source.OrderByDescending(p => p.At).ThenBy(p => p.Id)
                .Take(page * size).ToArrayAsync(ct));
        }
        var rows = candidates.OrderByDescending(p => p.At).ThenBy(p => new System.Data.SqlTypes.SqlGuid(p.Id))
            .Skip((page - 1) * size).Take(size)
            .Select(p => new CashLedgerRow(p.OrderId, p.Code, p.At, p.Method, p.Amount, p.Refund)).ToArray();
        return new(period.From, service, page, Math.Min(maxPages, Math.Max(1, (total + size - 1) / size)), total, rows);
    }
}
