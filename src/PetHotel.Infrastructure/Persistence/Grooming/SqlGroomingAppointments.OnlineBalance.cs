using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed partial class SqlGroomingAppointments
{
    private async Task<(GroomingBalance Balance, bool Hold, bool Reconciliation)> SettlementBalance(
        GroomingAppointment row, CancellationToken ct)
    {
        var balance = GroomingBalance.From(row);
        if (!db.GroomingOnlineReceiptsEnabled || row.BookingAddonItemId is not null)
            return (balance, false, false);
        var online = await db.Set<VnPaySandboxPayment>().AsNoTracking()
            .Where(p => p.GroomingAppointmentId == row.Id && !p.IsSimulated &&
                (p.Status == "PENDING_PROVIDER" || p.Status == "SUCCEEDED" || p.Status == "DISCREPANCY"))
            .Include(p => p.Refunds).ToArrayAsync(ct);
        var paid = online.Where(p => p.Status == "SUCCEEDED" && p.ProviderTransactionId != null);
        balance = balance with
        {
            Received = balance.Received + paid.Sum(p => p.Amount -
                p.Refunds.Where(r => r.Status == "SUCCEEDED" && r.ProviderRefundId != null).Sum(r => r.Amount))
        };
        var reconcile = online.Any(p => p.Refunds.Any(r => r.Status is "PROCESSING" or "NEEDS_REVIEW") ||
            p.Status == "DISCREPANCY" && p.Amount > p.Refunds.Where(r => r.Status == "SUCCEEDED").Sum(r => r.Amount));
        return (balance, reconcile || online.Any(p => p.Status == "PENDING_PROVIDER" && p.ExpiresAtUtc > Now), reconcile);
    }
}
