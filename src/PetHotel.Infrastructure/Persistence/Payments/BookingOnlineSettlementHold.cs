using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Payments;

// Cross-channel safety boundary. Confirmed receipts stop blocking when the common balance includes them.
internal static class BookingOnlineSettlementHold
{
    internal const string Message = "Đơn đang có khoản thanh toán trực tuyến cần xử lý. Chưa ghi thêm khoản thu hoặc duyệt thay đổi.";

    internal static async Task<bool> Exists(AppDbContext db, SandboxPaymentPolicy? policy,
        Guid bookingId, DateTime now, CancellationToken ct)
    {
        if (policy?.ProtectStagingBookingPayments != true) return false;

        var attempts = await db.Set<VnPaySandboxPayment>().AsNoTracking()
            .Where(p => p.BookingId == bookingId && !p.IsSimulated &&
                (p.Status == "PENDING_PROVIDER" || p.Status == "SUCCEEDED" || p.Status == "DISCREPANCY"))
            .Include(p => p.Refunds).ToArrayAsync(ct);

        return attempts.Any(p =>
            p.Status == "PENDING_PROVIDER" && p.ExpiresAtUtc > now ||
            (p.Status is "SUCCEEDED" or "DISCREPANCY") &&
                (p.Refunds.Any(r => r.Status is "PROCESSING" or "NEEDS_REVIEW") ||
                    (p.Status == "DISCREPANCY" || !db.BookingOnlineReceiptsEnabled) &&
                    p.Amount > p.Refunds.Where(r => r.Status == "SUCCEEDED").Sum(r => r.Amount)));
    }
}
