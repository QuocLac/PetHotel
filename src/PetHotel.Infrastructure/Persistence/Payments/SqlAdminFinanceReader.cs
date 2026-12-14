using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Payments;

// Read-only registry. Each source is filtered and counted in SQL; merge bounded pages in memory.
// Existing receipt/refund commands remain the sole writers.
public sealed class SqlAdminFinanceReader(AppDbContext db, TimeProvider clock) : IAdminFinanceReader
{
    private const int PageSize = 25;

    public async Task<FinancePage?> Read(PaymentActor actor, FinanceFilter filter, CancellationToken ct)
    {
        if (actor.Role != "ADMIN" || !await (from u in db.Users
            join m in db.UserRoles on u.Id equals m.UserId
            join r in db.Roles on m.RoleId equals r.Id
            where u.Id == actor.UserId && u.AccountStatus == "ACTIVE" && r.NormalizedName == "ADMIN"
            select u.Id).AnyAsync(ct)) return null;

        filter = FinanceFilter.Normalize(filter);
        var now = clock.GetUtcNow().UtcDateTime;
        var bookingReceipts = from p in db.PaymentTransactions.AsNoTracking()
            join b in db.Bookings on p.BookingId equals b.Id
            join c in db.CustomerProfiles on b.CustomerId equals c.Id
            join u in db.Users on c.UserId equals u.Id
            where p.EnvironmentMode != "SANDBOX"
            select new FinanceRow
            {
                Id = p.Id, OnlinePaymentId = null, IsRefund = false, OrderId = b.Id, Customer = u.FullName, OrderLabel = b.BookingCode, Code = p.PaymentCode,
                Reference = p.ProviderReferenceCode ?? p.ProviderTransactionId, Service = "stay",
                Method = p.PaymentMethod == "CASH_AT_COUNTER" ? "cash" : p.PaymentMethod == "BANK_TRANSFER_VERIFIED" ? "transfer" : "online",
                Amount = p.Amount, CreatedAtUtc = p.CreatedAtUtc,
                Status = p.ReconciliationStatus == "DISCREPANCY" ? "DISCREPANCY" :
                    p.TransactionStatus == "INITIATED" && p.PaymentMethod == "BANK_TRANSFER_VERIFIED" ? "PENDING_REVIEW" :
                    p.TransactionStatus == "PENDING_PROVIDER" && p.ExpiresAtUtc <= now ? "EXPIRED" : p.TransactionStatus,
                Work = p.ReconciliationStatus == "DISCREPANCY" ? "attention" : p.TransactionStatus == "SUCCEEDED" ? "confirmed" :
                    p.TransactionStatus == "INITIATED" || p.TransactionStatus == "PENDING_PROVIDER" && (p.ExpiresAtUtc == null || p.ExpiresAtUtc > now)
                        ? "attention" : "closed"
            };
        var bookingRefunds = from p in db.RefundTransactions.AsNoTracking()
            join b in db.Bookings on p.BookingId equals b.Id
            join c in db.CustomerProfiles on b.CustomerId equals c.Id
            join u in db.Users on c.UserId equals u.Id
            where p.EnvironmentMode != "SANDBOX"
            select new FinanceRow
            {
                Id = p.Id, OnlinePaymentId = null, OrderId = b.Id, Customer = u.FullName, OrderLabel = b.BookingCode, Code = p.RefundCode,
                Reference = p.ProviderRefundId, Service = "stay", IsRefund = true,
                Method = p.RefundMethod == "CASH_AT_COUNTER" ? "cash" : p.RefundMethod == "MANUAL_BANK_TRANSFER" ? "transfer" : "online",
                Amount = p.RefundAmount, CreatedAtUtc = p.CreatedAtUtc, Status = p.RefundStatus,
                Work = p.RefundStatus == "PENDING_APPROVAL" || p.RefundStatus == "APPROVED_PROCESSING" || p.ReconciliationStatus == "DISCREPANCY"
                    ? "attention" : p.RefundStatus == "SUCCEEDED" ? "confirmed" : "closed"
            };
        var spaReceipts = from p in db.Set<GroomingPayment>().AsNoTracking()
            join a in db.Set<GroomingAppointment>() on p.AppointmentId equals a.Id
            join c in db.CustomerProfiles on a.CustomerId equals c.Id
            join u in db.Users on c.UserId equals u.Id
            join original in db.Set<GroomingPayment>() on p.RefundedPaymentId equals (Guid?)original.Id into originals
            from original in originals.DefaultIfEmpty()
            where a.BookingAddonItemId == null
            select new FinanceRow
            {
                Id = p.Id, OnlinePaymentId = null, OrderId = a.Id, Customer = u.FullName, OrderLabel = a.PetName, Code = p.Id.ToString(),
                Reference = p.Reference, Service = "spa", IsRefund = p.Kind == GroomingPaymentKind.Refund,
                Method = p.Kind == GroomingPaymentKind.Cash || p.Kind == GroomingPaymentKind.Refund && original != null && original.Kind == GroomingPaymentKind.Cash ? "cash" : "transfer",
                Amount = p.Amount, CreatedAtUtc = p.RecordedAtUtc,
                Status = p.Status == GroomingPaymentStatus.Confirmed ? "SUCCEEDED" : p.Status == GroomingPaymentStatus.Pending ? "PENDING_REVIEW" : "REJECTED",
                Work = p.Status == GroomingPaymentStatus.Confirmed ? "confirmed" : p.Status == GroomingPaymentStatus.Pending ? "attention" : "closed"
            };
        var refundTotals = from refund in db.Set<VnPaySandboxRefund>().AsNoTracking()
            where refund.Status == "SUCCEEDED"
            group refund by refund.PaymentId into g
            select new { PaymentId = g.Key, Amount = (decimal?)g.Sum(x => x.Amount) };
        var online = from p in db.Set<VnPaySandboxPayment>().AsNoTracking()
            join totalRefund in refundTotals on p.Id equals totalRefund.PaymentId into totals
            from totalRefund in totals.DefaultIfEmpty()
            join u in db.Users on p.CustomerUserId equals u.Id
            join b in db.Bookings on p.BookingId equals (Guid?)b.Id into bookings
            from b in bookings.DefaultIfEmpty()
            join a in db.Set<GroomingAppointment>() on p.GroomingAppointmentId equals (Guid?)a.Id into appointments
            from a in appointments.DefaultIfEmpty()
            where !p.IsSimulated
            select new FinanceRow
            {
                Id = p.Id, OnlinePaymentId = p.Id, OrderId = p.BookingId ?? p.GroomingAppointmentId ?? Guid.Empty,
                Customer = u.FullName, OrderLabel = b != null ? b.BookingCode : a != null ? a.PetName : "",
                Code = p.Id.ToString(), Reference = p.ProviderTransactionId,
                Service = p.BookingId != null ? "stay" : "spa", Method = "online", IsRefund = false,
                Amount = p.Amount, CreatedAtUtc = p.CreatedAtUtc,
                Status = p.Status == "DISCREPANCY" && p.Amount <= (totalRefund.Amount ?? 0) ? "RESOLVED" :
                    p.Status == "PENDING_PROVIDER" && p.ExpiresAtUtc <= now ? "EXPIRED" : p.Status,
                Work = p.Status == "DISCREPANCY" && p.Amount > (totalRefund.Amount ?? 0) ? "attention" :
                    p.Status == "PENDING_PROVIDER" && p.ExpiresAtUtc > now ? "attention" :
                    p.Status == "SUCCEEDED" ? "confirmed" : "closed"
            };
        var onlineRefunds = from r in db.Set<VnPaySandboxRefund>().AsNoTracking()
            join p in db.Set<VnPaySandboxPayment>() on r.PaymentId equals p.Id
            join u in db.Users on p.CustomerUserId equals u.Id
            join b in db.Bookings on p.BookingId equals (Guid?)b.Id into bookings
            from b in bookings.DefaultIfEmpty()
            join a in db.Set<GroomingAppointment>() on p.GroomingAppointmentId equals (Guid?)a.Id into appointments
            from a in appointments.DefaultIfEmpty()
            where !p.IsSimulated
            select new FinanceRow
            {
                Id = r.Id, OnlinePaymentId = p.Id, OrderId = p.BookingId ?? p.GroomingAppointmentId ?? Guid.Empty,
                Customer = u.FullName, OrderLabel = b != null ? b.BookingCode : a != null ? a.PetName : "",
                Code = r.Id.ToString(), Reference = r.ProviderRefundId,
                Service = p.BookingId != null ? "stay" : "spa", Method = "online", IsRefund = true,
                Amount = r.Amount, CreatedAtUtc = r.CreatedAtUtc, Status = r.Status,
                Work = r.Status == "PROCESSING" || r.Status == "NEEDS_REVIEW" ? "attention" :
                    r.Status == "SUCCEEDED" ? "confirmed" : "closed"
            };

        IQueryable<FinanceRow>[] sources = [bookingReceipts, bookingRefunds, spaReceipts, online, onlineRefunds];
        var attention = 0; var confirmed = 0; var refunds = 0; var closed = 0; var total = 0; var filtered = 0;
        var candidates = new List<FinanceRow>();
        foreach (var source in sources)
        {
            var q = Scope(source, filter);
            // Scalar counts avoid grouping by constant status fields or derived aggregate expressions.
            var count = await q.CountAsync(ct);
            if (count == 0) continue;
            var needsWork = await q.CountAsync(x => x.Work == "attention", ct);
            var paidCount = await q.CountAsync(x => x.Work == "confirmed" && !x.IsRefund, ct);
            var refundCount = await q.CountAsync(x => x.IsRefund, ct);
            var closedCount = await q.CountAsync(x => x.Work == "closed", ct);
            total += count;
            attention += needsWork;
            confirmed += paidCount;
            refunds += refundCount;
            closed += closedCount;
            var selectedCount = filter.Work switch
            {
                "attention" => needsWork, "confirmed" => paidCount, "refund" => refundCount,
                "closed" => closedCount, _ => count
            };
            filtered += selectedCount;
            if (selectedCount == 0) continue;
            if (filter.Work == "refund") q = q.Where(x => x.IsRefund);
            else if (filter.Work == "confirmed") q = q.Where(x => x.Work == "confirmed" && !x.IsRefund);
            else if (filter.Work is { } work) q = q.Where(x => x.Work == work);
            candidates.AddRange(await q.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
                .Take(filter.Page * PageSize).ToArrayAsync(ct));
        }
        // SQL Server sorts uniqueidentifier differently from .NET Guid. Use the same SQL ordering
        // for tie-breaks at page boundaries, then skip within the globally merged sequence.
        var rows = candidates.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => new System.Data.SqlTypes.SqlGuid(x.Id))
            .Skip((filter.Page - 1) * PageSize).Take(PageSize).ToArray();
        return new(filter, rows, attention, confirmed, refunds, closed, total, filtered, PageSize);
    }

    private static IQueryable<FinanceRow> Scope(IQueryable<FinanceRow> q, FinanceFilter f)
    {
        if (f.Service is { } service) q = q.Where(x => x.Service == service);
        if (f.Method is { } method) q = q.Where(x => x.Method == method);
        if (f.From is { } from)
        {
            var lower = from.ToDateTime(TimeOnly.MinValue).AddHours(-7);
            q = q.Where(x => x.CreatedAtUtc >= lower);
        }
        if (f.To is { } to)
        {
            var upper = to.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-7);
            q = q.Where(x => x.CreatedAtUtc < upper);
        }
        if (f.Search is { } term)
        {
            var isGuid = Guid.TryParse(term, out var id);
            q = q.Where(x => x.Customer.Contains(term) || x.OrderLabel.Contains(term) || x.Code.Contains(term) ||
                x.Reference != null && x.Reference.Contains(term) || isGuid && (x.Id == id || x.OrderId == id || x.OnlinePaymentId == id));
        }
        return q;
    }
}
