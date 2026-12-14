using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Infrastructure.Persistence.Payments;

public sealed class SqlPaymentService(AppDbContext db, IApplicationLockManager locks, TimeProvider clock,
    SandboxPaymentPolicy? sandboxPolicy = null) : IPaymentService
{
    private const string InternalProvider = "INTERNAL";
    private const string Manual = "MANUAL";
    private const string Sandbox = "SANDBOX";
    private const string Cash = "CASH_AT_COUNTER";
    private const string Bank = "BANK_TRANSFER_VERIFIED";
    private const string Pending = "INITIATED";
    private const string Received = "SUCCEEDED";
    private const string Failed = "FAILED";
    private const string Deposit = "DEPOSIT";
    private const int PageSize = 20;
    private const decimal MaxAmount = 999_999_999_999_999_999m;

    public async Task<BookingPaymentView?> GetAsync(PaymentActor actor, Guid bookingId, CancellationToken ct = default)
    {
        if (!await IsActiveAsync(actor, ct)) return null;
        var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b => b.Id == bookingId, ct);
        if (booking is null || !await CanAccessAsync(actor, booking, ct)) return null;

        var entries = await db.PaymentTransactions.AsNoTracking().Where(p => p.BookingId == bookingId)
            .OrderByDescending(p => p.CreatedAtUtc).ThenByDescending(p => p.Id).ToListAsync(ct);
        var (balance, refundInProgress) = await GetBalanceAsync(db, booking, entries, clock.GetUtcNow().UtcDateTime, ct);
        var servicesPending = IsPayable(booking) && await HasUnresolvedServices(db, bookingId, ct);
        var depositOnly = RequiresDepositOnly(actor, booking) || servicesPending;
        var onlineHold = await BookingOnlineSettlementHold.Exists(db, sandboxPolicy, bookingId, clock.GetUtcNow().UtcDateTime, ct);
        return new(bookingId, balance, depositOnly,
            !refundInProgress && !onlineHold && CanRecord(actor, booking, ReceiptMethod.Cash),
            !refundInProgress && !onlineHold && CanRecord(actor, booking, ReceiptMethod.Transfer), IsPayable(booking), refundInProgress,
            entries.Select(Map).ToArray())
        {
            BookingStatus = booking.BookingStatus,
            BookingCode = booking.BookingCode,
            DepositDueAtUtc = booking.DepositDueAtUtc,
            ConfirmedAtUtc = IsPayable(booking) ? booking.ReviewedAtUtc : null,
            CheckedOutAtUtc = booking.ActualCheckOutAtUtc,
            CancelledAtUtc = booking.CancelledAtUtc,
            HasUnresolvedServices = servicesPending,
            HasOnlineSettlementHold = onlineHold,
            IncludesOnlineReceipts = db.BookingOnlineReceiptsEnabled
        };
    }

    public async Task<TransferQueue?> GetTransfersAsync(PaymentActor actor, int page, CancellationToken ct = default)
    {
        if (actor.Role != "ADMIN" || !await IsActiveAsync(actor, ct)) return null;
        page = Math.Clamp(page, 1, int.MaxValue / PageSize - 1);
        var rows = await (from payment in db.PaymentTransactions.AsNoTracking()
                          join booking in db.Bookings on payment.BookingId equals booking.Id
                          join customer in db.CustomerProfiles on booking.CustomerId equals customer.Id
                          join user in db.Users on customer.UserId equals user.Id
                          where payment.ProviderName == InternalProvider && payment.EnvironmentMode == Manual
                              && payment.PaymentMethod == Bank && payment.TransactionStatus == Pending
                          orderby payment.CreatedAtUtc, payment.Id
                          select new { booking.Id, booking.BookingCode, user.FullName, Payment = payment })
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToArrayAsync(ct);
        return new(page, rows.Length > PageSize, rows.Take(PageSize)
            .Select(row => new PendingTransfer(row.Id, row.BookingCode, row.FullName, Map(row.Payment))).ToArray());
    }

    public Task<PaymentResult> RecordAsync(PaymentActor actor, Guid bookingId, RecordPayment request, CancellationToken ct = default)
    {
        if (request.RequestId == Guid.Empty || !IsAmount(request.Amount) || request.Amount == 0 ||
            request.Method is not (ReceiptMethod.Cash or ReceiptMethod.Transfer))
            return Task.FromResult(Invalid("Nhập số tiền nguyên lớn hơn 0 và chọn phương thức thu hợp lệ."));

        var isCash = request.Method == ReceiptMethod.Cash;
        var method = isCash ? Cash : Bank;
        var reference = isCash ? null : request.Reference?.Trim().ToUpperInvariant();
        if (isCash && !request.CashReceived)
            return Task.FromResult(Invalid("Hãy xác nhận đã nhận đủ số tiền mặt ghi trên phiếu."));
        if (!isCash && !IsBankReference(reference))
            return Task.FromResult(Invalid("Nhập mã giao dịch ngân hàng từ 3 đến 100 ký tự, gồm chữ Latin, số, khoảng trắng, dấu chấm, gạch hoặc gạch chéo."));

        return WriteAsync(actor, bookingId, async (booking, entries, balance, refundInProgress, now) =>
        {
            if (!CanRecord(actor, booking, request.Method))
                return Invalid("Booking hoặc quyền hiện tại chưa cho phép ghi nhận phương thức thanh toán này.");

            var key = $"internal:{bookingId:N}:{request.RequestId:N}";
            var deposit = request.Deposit || RequiresDepositOnly(actor, booking);
            var existing = entries.SingleOrDefault(p => p.IdempotencyKey == key);
            if (existing is not null)
            {
                return existing.InitiatedByUserId == actor.UserId && existing.PaymentMethod == method &&
                    existing.Amount == request.Amount &&
                    (existing.PaymentPurpose == Deposit) == deposit &&
                    existing.ProviderReferenceCode == reference
                    ? Saved("Yêu cầu này đã được lưu. Có thể kiểm tra lại trong lịch sử.")
                    : Conflict("Phiếu này đã được dùng. Hãy mở lại biểu mẫu trước khi ghi yêu cầu mới.");
            }

            if (await BookingOnlineSettlementHold.Exists(db, sandboxPolicy, bookingId, now, ct))
                return Conflict(BookingOnlineSettlementHold.Message);
            if (refundInProgress) return Conflict("Booking đang có hồ sơ hoàn tiền. Vui lòng kiểm tra trước khi ghi khoản thu.");
            if (!deposit && await HasUnresolvedServices(db, bookingId, ct))
                return Conflict("Cần xác nhận kết quả dịch vụ thêm trước khi thu phần còn lại.");
            var available = deposit ? balance.AvailableDeposit : balance.Available;
            if (request.Amount > available)
                return Conflict("Số tiền vượt mức có thể ghi nhận. Hãy kiểm tra số dư và giao dịch đang chờ.");
            if (reference is not null && await db.PaymentTransactions.AnyAsync(
                p => p.ProviderName == InternalProvider && p.ProviderTransactionId == reference, ct))
                return Conflict("Mã giao dịch này đã được khai báo. Hãy kiểm tra lại lịch sử hoặc danh sách đối soát.");

            var paymentId = Guid.NewGuid();
            var payment = new PaymentTransaction
            {
                Id = paymentId,
                BookingId = booking.Id,
                PaymentPurpose = deposit ? Deposit : balance.NetReceived == 0 && request.Amount == balance.Total
                    ? "FULL_PAYMENT" : "BALANCE_SETTLEMENT",
                PaymentMethod = method,
                EnvironmentMode = Manual,
                ProviderName = InternalProvider,
                Amount = request.Amount,
                TransactionStatus = isCash ? Received : Pending,
                ReconciliationStatus = isCash ? "NOT_REQUIRED" : "UNRECONCILED",
                ProviderReferenceCode = reference,
                ProviderTransactionId = reference,
                IdempotencyKey = key,
                InitiatedByUserId = actor.UserId,
                ConfirmedByStaffUserId = isCash ? actor.UserId : null,
                PaidAtUtc = isCash ? now : null,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.PaymentTransactions.Add(payment);
            if (isCash)
            {
                UpdateStatus(booking, balance with { Received = balance.Received + request.Amount }, now);
                await SqlStayNotifications.Owner(db, booking, "PAYMENT_CONFIRMED", paymentId, null,
                    "Đã ghi nhận thanh toán", "Mở kỳ lưu trú để kiểm tra lịch sử thanh toán.", now, ct);
            }
            Audit(actor, now, isCash ? "PAYMENT_CASH_RECEIVED" : "PAYMENT_TRANSFER_REPORTED",
                "PaymentTransaction", paymentId, $"Khoản thanh toán {request.Amount:0} VND");
            return Saved(isCash ? "Đã ghi nhận tiền mặt đã thu." : "Đã gửi chuyển khoản để Admin đối soát.");
        }, ct);
    }

    public Task<PaymentResult> ReviewAsync(PaymentActor actor, Guid bookingId, Guid paymentId, ReviewTransfer request, CancellationToken ct = default)
    {
        if (actor.Role != "ADMIN") return Task.FromResult(new PaymentResult(PaymentOutcome.NotFound));
        var reason = request.Reason?.Trim();
        if (request.Approve && !request.StatementMatched)
            return Task.FromResult(Invalid("Hãy đối chiếu số tiền, mã giao dịch và khoản tiền thực vào tài khoản."));
        if (!request.Approve && (string.IsNullOrWhiteSpace(reason) || reason.Length > 300))
            return Task.FromResult(Invalid("Nhập lý do từ chối từ 1 đến 300 ký tự."));

        return WriteAsync(actor, bookingId, async (booking, entries, balance, refundInProgress, now) =>
        {
            var payment = entries.SingleOrDefault(p => p.Id == paymentId && IsInternalBank(p));
            if (payment is null) return new PaymentResult(PaymentOutcome.NotFound);
            var targetStatus = request.Approve ? Received : Failed;
            if (payment.TransactionStatus == targetStatus) return Saved("Giao dịch đã có kết quả đối soát này.");
            if (payment.TransactionStatus != Pending)
                return Conflict("Giao dịch đã được xử lý. Hãy kiểm tra lại lịch sử.");
            if (request.Approve && await BookingOnlineSettlementHold.Exists(db, sandboxPolicy, bookingId, now, ct))
                return Conflict(BookingOnlineSettlementHold.Message);
            if (request.Approve && (refundInProgress || !IsPayable(booking) || payment.Amount > balance.Outstanding))
                return Conflict("Booking hoặc số dư hiện tại chưa cho phép xác nhận khoản chuyển này.");

            payment.TransactionStatus = targetStatus;
            payment.ConfirmedByStaffUserId = actor.UserId;
            payment.UpdatedAtUtc = now;
            if (request.Approve)
            {
                payment.PaidAtUtc = now;
                payment.ReconciliationStatus = "MATCHED";
                UpdateStatus(booking, balance with { Received = balance.Received + payment.Amount }, now);
                await SqlStayNotifications.Owner(db, booking, "PAYMENT_CONFIRMED", payment.Id, null,
                    "Đã đối soát thanh toán", "Mở kỳ lưu trú để kiểm tra lịch sử thanh toán.", now, ct);
            }
            else
            {
                // Release the unique bank reference so a corrected report can be filed.
                payment.ProviderTransactionId = null;
                payment.ReconciliationStatus = "DISCREPANCY";
                payment.FailureCode = "TRANSFER_REJECTED";
                payment.FailureMessage = reason;
            }
            Audit(actor, now, request.Approve ? "PAYMENT_TRANSFER_CONFIRMED" : "PAYMENT_TRANSFER_REJECTED",
                "PaymentTransaction", payment.Id, $"{payment.PaymentCode} · {payment.Amount:0} VND");
            return Saved(request.Approve ? "Đã xác nhận chuyển khoản đã vào tài khoản." : "Đã từ chối và cập nhật lý do trong lịch sử.");
        }, ct);
    }

    private async Task<PaymentResult> WriteAsync(PaymentActor actor, Guid bookingId,
        Func<Booking, List<PaymentTransaction>, PaymentBalance, bool, DateTime, Task<PaymentResult>> update, CancellationToken ct)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            // Use the same lock order as changes to account roles and booking assignment.
            var accessLock = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
            if (!accessLock.IsAcquired) return Conflict("Hệ thống đang cập nhật quyền. Hãy thử lại.");
            if (!await IsActiveAsync(actor, ct)) return new(PaymentOutcome.NotFound);
            var booking = await db.Bookings
                .FromSqlInterpolated($"SELECT * FROM [dbo].[Booking] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {bookingId}")
                .SingleOrDefaultAsync(ct);
            if (booking is null || !await CanAccessAsync(actor, booking, ct)) return new(PaymentOutcome.NotFound);

            var entries = await db.PaymentTransactions.Where(p => p.BookingId == bookingId).ToListAsync(ct);
            var now = clock.GetUtcNow().UtcDateTime;
            var (balance, refundInProgress) = await GetBalanceAsync(db, booking, entries, now, ct);
            var result = await update(booking, entries, balance, refundInProgress, now);
            if (result.Outcome != PaymentOutcome.Saved) return result;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Booking vừa thay đổi. Hãy tải lại trước khi thao tác.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Mã giao dịch hoặc phiếu này đã được ghi nhận. Hãy kiểm tra lại lịch sử hoặc danh sách đối soát.");
        }
        catch (SqlException ex) when (ex.Number is 1205 or 1222)
        {
            return Conflict("Booking đang được cập nhật. Hãy thử lại.");
        }
    }

    internal static async Task<(PaymentBalance Balance, bool RefundInProgress)> ReadBookingBalanceAsync(
        AppDbContext db, Booking booking, DateTime now, CancellationToken ct)
    {
        var entries = await db.PaymentTransactions.AsNoTracking()
            .Where(p => p.BookingId == booking.Id).ToListAsync(ct);
        return await GetBalanceAsync(db, booking, entries, now, ct);
    }

    private static async Task<(PaymentBalance Balance, bool RefundInProgress)> GetBalanceAsync(
        AppDbContext db, Booking booking, IReadOnlyList<PaymentTransaction> entries, DateTime now, CancellationToken ct)
    {
        var refunds = await db.RefundTransactions.AsNoTracking()
            .Where(r => r.BookingId == booking.Id && r.EnvironmentMode != Sandbox)
            .Select(r => new { r.RefundStatus, r.RefundAmount }).ToArrayAsync(ct);
        var real = entries.Where(p => p.EnvironmentMode != Sandbox).ToArray();
        var reserved = real.Where(p => IsReserved(p, now)).ToArray();
        var refundInProgress = refunds.Any(r => r.RefundStatus is "PENDING_APPROVAL" or "APPROVED_PROCESSING");
        var balance = new PaymentBalance(booking.FinalTotalAmount, booking.RequiredDepositAmount,
            real.Where(p => p.TransactionStatus == Received).Sum(p => p.Amount),
            refunds.Where(r => r.RefundStatus == Received).Sum(r => r.RefundAmount),
            reserved.Sum(p => p.Amount), reserved.Where(p => p.PaymentPurpose == Deposit).Sum(p => p.Amount));
        if (!db.BookingOnlineReceiptsEnabled) return (balance, refundInProgress);

        // The provider receipt is the source of truth; never duplicate it in PaymentTransaction.
        var online = await db.Set<VnPaySandboxPayment>().AsNoTracking()
            .Where(p => p.BookingId == booking.Id && !p.IsSimulated && p.ProviderTransactionId != null &&
                (p.Status == "SUCCEEDED" || p.Status == "DISCREPANCY"))
            .Include(p => p.Refunds).ToArrayAsync(ct);
        var confirmed = online.Where(p => p.Status == Received).ToArray();
        balance = balance with
        {
            Received = balance.Received + confirmed.Sum(p => p.Amount),
            Refunded = balance.Refunded + confirmed.SelectMany(p => p.Refunds)
                .Where(r => r.Status == Received && r.ProviderRefundId != null).Sum(r => r.Amount)
        };
        refundInProgress |= online.SelectMany(p => p.Refunds).Any(r => r.Status is "PROCESSING" or "NEEDS_REVIEW");
        return (balance, refundInProgress);
    }

    private static Task<bool> HasUnresolvedServices(AppDbContext db, Guid bookingId, CancellationToken ct) =>
        (from addon in db.BookingAddonItems join item in db.BookingPetItems on addon.BookingPetItemId equals item.Id
         where item.BookingId == bookingId && (addon.FulfillmentStatus == "SCHEDULED" || addon.FulfillmentStatus == "IN_PROGRESS")
         select addon.Id).AnyAsync(ct);

    private Task<bool> IsActiveAsync(PaymentActor actor, CancellationToken ct) =>
        (from user in db.Users
         join membership in db.UserRoles on user.Id equals membership.UserId
         join role in db.Roles on membership.RoleId equals role.Id
         where user.Id == actor.UserId && user.AccountStatus == "ACTIVE" && role.NormalizedName == actor.Role
         select user.Id).AnyAsync(ct);

    private Task<bool> CanAccessAsync(PaymentActor actor, Booking booking, CancellationToken ct) => actor.Role switch
    {
        "ADMIN" => Task.FromResult(true),
        "CUSTOMER" => db.CustomerProfiles.AnyAsync(c => c.Id == booking.CustomerId && c.UserId == actor.UserId, ct),
        "STAFF" when booking.ResponsibleStaffUserId == actor.UserId && IsPayable(booking) =>
            db.StaffProfiles.AnyAsync(s => s.UserId == actor.UserId && s.IsActiveDuty, ct),
        _ => Task.FromResult(false)
    };

    private static bool RequiresDepositOnly(PaymentActor actor, Booking booking) =>
        actor.Role == "STAFF" && booking.BookingStatus == "CONFIRMED";

    private static bool CanRecord(PaymentActor actor, Booking booking, ReceiptMethod method) => IsPayable(booking) && actor.Role switch
    {
        "ADMIN" => true,
        "CUSTOMER" => method == ReceiptMethod.Transfer,
        "STAFF" => true,
        _ => false
    };

    private static bool IsPayable(Booking booking) => booking.BookingStatus is "CONFIRMED" or "CHECKED_IN" or "CHECKED_OUT";

    private static bool IsInternalBank(PaymentTransaction payment) =>
        payment.ProviderName == InternalProvider && payment.EnvironmentMode == Manual && payment.PaymentMethod == Bank;

    private static bool IsReserved(PaymentTransaction payment, DateTime now) =>
        (IsInternalBank(payment) && payment.TransactionStatus == Pending) ||
        (payment.TransactionStatus == "PENDING_PROVIDER" && (payment.ExpiresAtUtc is null || payment.ExpiresAtUtc > now));

    private static bool IsAmount(decimal amount) => amount >= 0 && amount <= MaxAmount && decimal.Truncate(amount) == amount;

    private static bool IsBankReference(string? reference) => reference is { Length: >= 3 and <= 100 }
        && reference.Any(char.IsAsciiLetterOrDigit)
        && reference.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' or '/');

    private static void UpdateStatus(Booking booking, PaymentBalance balance, DateTime now)
    {
        booking.PaymentStatus = balance.Status;
        booking.UpdatedAtUtc = now;
    }

    internal static PaymentEntry Map(PaymentTransaction payment) => new(payment.Id, payment.PaymentCode, payment.Amount,
        payment.PaymentPurpose, payment.PaymentMethod, IsInternalBank(payment) && payment.TransactionStatus == Pending
            ? "PENDING_REVIEW" : payment.TransactionStatus, payment.EnvironmentMode, payment.ProviderReferenceCode,
        payment.CreatedAtUtc, payment.PaidAtUtc, IsInternalBank(payment) ? payment.FailureMessage : null);

    private void Audit(PaymentActor actor, DateTime now, string action, string entity, Guid id, string summary) =>
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAtUtc = now,
            ActorUserId = actor.UserId,
            ActorType = "USER",
            ActorRoleSnapshot = actor.Role,
            ActionCode = action,
            EntityType = entity,
            EntityId = id.ToString(),
            Summary = summary
        });

    private static PaymentResult Saved(string message) => new(PaymentOutcome.Saved, message);
    private static PaymentResult Invalid(string message) => new(PaymentOutcome.Invalid, message);
    private static PaymentResult Conflict(string message) => new(PaymentOutcome.Conflict, message);
}
