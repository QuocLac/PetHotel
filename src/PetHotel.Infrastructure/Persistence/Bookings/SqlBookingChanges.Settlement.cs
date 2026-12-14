using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Infrastructure.Persistence.Bookings;

public sealed partial class SqlBookingChanges
{
    public Task<BookingOutcome> Fulfill(PaymentActor actor, Guid id, Guid addonId, string stage, string? reason,
        CancellationToken ct, int? actualQuantity = null) => Write(actor, id, b =>
            FulfillCore(actor, b, addonId, stage, reason, ct, actualQuantity, groomed: false), ct);

    internal Task<BookingOutcome> FulfillGrooming(PaymentActor actor, Booking booking, Guid addonId, string stage,
        string note, CancellationToken ct) =>
        FulfillCore(actor, booking, addonId, stage, note, ct, null, groomed: true);

    private async Task<BookingOutcome> FulfillCore(PaymentActor actor, Booking b, Guid addonId, string stage,
        string? reason, CancellationToken ct, int? actualQuantity, bool groomed)
    {
        if (actor.Role is not ("ADMIN" or "STAFF")) return Missing();
        if (b.BookingStatus != "CHECKED_IN") return Conflict("Dịch vụ được xử lý trong kỳ lưu trú.");
        var row = await (from a in db.BookingAddonItems join i in db.BookingPetItems on a.BookingPetItemId equals i.Id
            where a.Id == addonId && i.BookingId == b.Id && i.StayItemStatus == "CHECKED_IN" select a).SingleOrDefaultAsync(ct);
        if (row is null) return Missing();
        if (!groomed && await db.Set<GroomingAppointment>().AnyAsync(a => a.BookingAddonItemId == addonId, ct))
            return Conflict("Hãy ghi nhận kết quả trong lịch Spa & Grooming đã liên kết.");
        if (stage is not ("IN_PROGRESS" or "COMPLETED" or "CANCELLED")) return Invalid("Chọn trạng thái dịch vụ hợp lệ.");
        var performed = stage == "COMPLETED" ? actualQuantity ?? row.Quantity : 0;
        if (stage == "COMPLETED" && (performed < 1 || performed > row.Quantity))
            return Invalid("Số lượng đã thực hiện phải nằm trong số lượng khách đã đặt.");
        if (row.FulfillmentStatus == stage)
            return stage == "COMPLETED" && (row.FulfilledQuantity ?? row.Quantity) != performed
                ? Conflict("Số lượng đã được chốt. Cần điều phối nếu có sai lệch.")
                : Saved(b.Id, "Dịch vụ đã có trạng thái này.");
        if (row.FulfillmentStatus is "COMPLETED" or "CANCELLED") return Conflict("Dịch vụ đã có kết quả khác.");
        if (stage != "CANCELLED" && row.ScheduledForDate > Today ||
            stage == "COMPLETED" && row.PricingUnitSnapshot == "PER_NIGHT" && Today < b.CheckOutDate.AddDays(-1))
            return Invalid("Chưa đến thời điểm xác nhận hoàn tất dịch vụ.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 300)
            return Invalid("Ghi kết quả thực hiện hoặc lý do không thực hiện.");
        var (balance, inProgress) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, Now, ct);
        var changesPrice = stage == "CANCELLED" || stage == "COMPLETED" && performed < row.Quantity;
        if (changesPrice && (balance.Pending > 0 || inProgress || await BookingOnlineSettlementHold.Exists(db, db.PaymentPolicy, b.Id, Now, ct)))
            return Conflict("Đối soát các giao dịch đang chờ trước khi điều chỉnh giá.");
        var line = await db.BookingChargeLines.SingleOrDefaultAsync(x => x.BookingId == b.Id && x.IsActive &&
            x.PricingMutationKey == $"ADDON:{addonId:N}", ct);
        if (line is null || line.LineAmount != row.LineTotalAmount) return Conflict("Dòng chi phí cần được MyPet đối chiếu.");
        row.FulfillmentStatus = stage;
        if (stage != "IN_PROGRESS") row.FulfilledQuantity = performed;
        if (changesPrice)
        {
            var actualAmount = row.UnitPriceSnapshot * performed;
            var reduced = line.LineAmount - actualAmount;
            line.IsActive = false;
            line.SupersededAtUtc = Now;
            if (performed > 0) db.BookingChargeLines.Add(new()
            {
                BookingId = b.Id, BookingPetItemId = row.BookingPetItemId, LineType = "ADDON_SERVICE",
                Description = row.ServiceNameSnapshot, Quantity = performed, UnitAmount = row.UnitPriceSnapshot,
                LineAmount = actualAmount, SourceRuleId = line.SourceRuleId, PriceSnapshot = line.PriceSnapshot,
                CreatedByUserId = actor.UserId, CreatedStage = "MODIFICATION", CreatedAtUtc = Now,
                SupersedesChargeLineId = line.Id, PricingMutationKey = $"ADDON:{addonId:N}:ACTUAL"
            });
            b.SubtotalAddonAmount -= reduced;
            b.FinalTotalAmount -= reduced;
            b.RequiredDepositAmount = Math.Min(b.RequiredDepositAmount, b.FinalTotalAmount);
            var revisedBalance = balance with { Total = b.FinalTotalAmount, RequiredDeposit = b.RequiredDepositAmount };
            b.PaymentStatus = revisedBalance.Status;
            await SqlStayNotifications.Owner(db, b, "BOOKING_ADDON_ADJUSTED", addonId, row.BookingPetItemId,
                "Đã điều chỉnh phí dịch vụ", revisedBalance.Overpaid > 0
                    ? "MyPet cần đối chiếu khoản thu dư. Xem bảng kê mới và theo dõi khoản hoàn trong chi tiết kỳ lưu trú."
                    : "Mở chi tiết kỳ lưu trú để xem số lượng đã thực hiện và bảng kê mới.", Now, ct);
        }
        b.UpdatedAtUtc = Now;
        var verb = stage == "IN_PROGRESS" ? "bắt đầu" : stage == "COMPLETED" ? $"đã thực hiện {performed}/{row.Quantity}" : "không thực hiện";
        History(b, actor.UserId, $"{row.ServiceNameSnapshot} ({addonId:N}) · {verb}. {reason.Trim()}");
        return Saved(b.Id, "Đã lưu kết quả dịch vụ.");
    }

    public Task<BookingOutcome> RecordTimeFee(PaymentActor actor, Guid id, Guid requestId, TimeOnly? observed,
        string? reason, CancellationToken ct, DateOnly? observedDate = null, bool resolvedException = false) => Write(actor, id, async b =>
    {
        if (actor.Role != "ADMIN") return Missing();
        if (b.BookingStatus != "CHECKED_IN" || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 300)
            return Invalid("Chỉ ghi phụ thu cho ca đang lưu trú và cần nêu căn cứ thực tế.");
        var approval = (await CurrentApprovals(db, b, ct)).SingleOrDefault(x => x.Request.Id == requestId);
        if (approval is null) return Conflict("Giờ hẹn này đã được thay thế hoặc không còn cần đối chiếu.");
        if (approval.Result is not null) return Saved(id, "Kết quả đối chiếu giờ đã được ghi nhận.");
        var accepted = approval.Fee;
        var early = accepted.Category == "EARLY_CHECKIN";
        DateTime? actual = early ? b.ActualCheckInAtUtc?.AddHours(7) :
            observed is { } time ? (observedDate ?? b.CheckOutDate).ToDateTime(time) : null;
        if (actual is null || actual > LocalNow || DateOnly.FromDateTime(actual.Value) < b.CheckInDate)
            return Invalid("Nhập thời điểm thực tế trong khoảng từ ngày nhận bé đến hiện tại.");
        var outsideBookedDay = DateOnly.FromDateTime(actual.Value) != (early ? b.CheckInDate : b.CheckOutDate);
        var clockTime = TimeOnly.FromDateTime(actual.Value);
        var terms = approval.Preview.TimeFeeTerms;
        QuotedFee? fee;
        if (outsideBookedDay) fee = null;
        else if (terms is not null) fee = terms.ForActual(accepted, clockTime);
        else
        {
            var hotel = (await publicInfo.Read(ct)).Hotel;
            var cutoff = early ? hotel?.CheckIn : hotel?.CheckOut;
            fee = cutoff is null ? null : (early ? clockTime >= cutoff : clockTime <= cutoff)
                ? accepted with { Quantity = 1, UnitAmount = 0 }
                : (await EstimateTimeFee(b, accepted.Category, clockTime, cutoff.Value, ct)).Fee;
            if (fee is not null && (fee.Id != accepted.Id || fee.Total > 0 && fee.UnitAmount != accepted.UnitAmount)) fee = null;
        }
        var outsideQuote = fee is null || fee.Total > accepted.Total;
        if (outsideQuote && !resolvedException)
            return Conflict("Giờ thực tế nằm ngoài báo giá đã chấp thuận. Chuyển điều phối và ghi căn cứ xử lý ngoại lệ.");
        if (!outsideQuote && resolvedException)
            return Invalid("Giờ này xử lý được theo báo giá đã duyệt. Hãy dùng nút đối chiếu thông thường.");
        var applied = outsideQuote ? accepted with { Quantity = 1, UnitAmount = 0 } : fee!;
        var (balance, refundInProgress) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, Now, ct);
        if (applied.Total > 0)
        {
            if (balance.Pending > 0 || refundInProgress || await BookingOnlineSettlementHold.Exists(db, db.PaymentPolicy, b.Id, Now, ct)) return Conflict("Đối soát giao dịch đang chờ trước khi ghi phụ thu.");
            db.BookingChargeLines.Add(new()
            {
                BookingId = id, LineType = "TIME_SURCHARGE", SourceRuleId = applied.Id,
                Description = $"{applied.Name} · {actual:dd/MM/yyyy HH:mm}", Quantity = applied.Quantity, UnitAmount = applied.UnitAmount,
                LineAmount = applied.Total, CreatedByUserId = actor.UserId, CreatedAtUtc = Now,
                CreatedStage = early ? "CHECKIN" : "CHECKOUT", PricingMutationKey = TimingKey(id, accepted.Category)
            });
            b.SubtotalSurchargeAmount += applied.Total;
            b.FinalTotalAmount += applied.Total;
            b.PaymentStatus = (balance with { Total = b.FinalTotalAmount }).Status;
        }
        var request = await db.BookingChangeRequests.SingleAsync(r => r.Id == requestId, ct);
        var outcome = resolvedException ? "COORDINATED" : applied.Total > 0 ? "CHARGED" : "NO_CHARGE";
        request.TimingSettlementSnapshot = JsonSerializer.Serialize(new StayTimeSettlement(outcome,
            applied.Total, DateTime.SpecifyKind(actual.Value.AddHours(-7), DateTimeKind.Utc), Now, actor.UserId, reason.Trim()));
        b.UpdatedAtUtc = Now;
        History(b, actor.UserId, $"Đối chiếu {applied.Name} · {outcome} · {applied.Total:N0} ₫. {reason.Trim()}");
        await SqlStayNotifications.Owner(db, b, "BOOKING_TIMING_FEE", requestId, null,
            "Đã đối chiếu giờ nhận hoặc trả bé", "Mở chi tiết kỳ lưu trú để xem kết quả đối chiếu và bảng kê.", Now, ct);
        return Saved(id, resolvedException ? "Đã lưu kết quả điều phối ngoại lệ. Bảng kê giữ nguyên." :
            applied.Total > 0 ? "Đã ghi phụ thu theo thời điểm thực tế." : "Đã đối chiếu giờ thực tế. Không phát sinh phụ thu.");
    }, ct);

    public Task<BookingOutcome> RequestRefund(PaymentActor actor, Guid id, Guid receiptId, Guid operation, decimal amount,
        string? reason, CancellationToken ct) => Write(actor, id, async b =>
    {
        if (actor.Role != "ADMIN") return Missing();
        if (operation == Guid.Empty || amount <= 0 || amount != decimal.Truncate(amount) ||
            string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) return Invalid("Nhập số tiền nguyên đồng và căn cứ hoàn.");
        var key = $"BOOKING-REFUND:{operation:N}";
        if (await db.RefundTransactions.AnyAsync(r => r.BookingId == id && r.IdempotencyKey == key, ct))
            return Saved(id, "Phiếu hoàn đã được ghi nhận.");
        var paid = await db.PaymentTransactions.AsNoTracking().SingleOrDefaultAsync(p => p.Id == receiptId &&
            p.BookingId == id && p.EnvironmentMode == "MANUAL" && p.TransactionStatus == "SUCCEEDED", ct);
        if (paid is null) return Invalid("Chọn một khoản đã thực nhận để đối chiếu.");
        var refunded = await db.RefundTransactions.Where(r => r.OriginalPaymentTransactionId == paid.Id &&
            r.EnvironmentMode != "SANDBOX" && r.RefundStatus != "FAILED" && r.RefundStatus != "REJECTED")
            .SumAsync(r => r.RefundAmount, ct);
        var (balance, reviewing) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, Now, ct);
        var maximum = b.BookingStatus == "CANCELLED" ? balance.NetReceived : balance.Overpaid;
        if (reviewing || balance.Pending > 0 || await BookingOnlineSettlementHold.Exists(db, db.PaymentPolicy, id, Now, ct) || amount > Math.Min(maximum, paid.Amount - refunded))
            return Conflict("Khoản hoàn vượt số đã thu có thể xét hoàn hoặc đang có giao dịch cần xử lý trước.");
        var request = await db.BookingChangeRequests.Where(x => x.BookingId == id && x.RequestStatus == "APPROVED")
            .OrderByDescending(x => x.ReviewedAtUtc).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
        db.RefundTransactions.Add(new()
        {
            BookingId = id, OriginalPaymentTransactionId = paid.Id, BookingChangeRequestId = request?.Id,
            RefundAmount = amount, RefundMethod = paid.PaymentMethod == "CASH_AT_COUNTER" ? "CASH_AT_COUNTER" : "MANUAL_BANK_TRANSFER",
            EnvironmentMode = "MANUAL", IdempotencyKey = key, Reason = reason.Trim(), RequestedByUserId = actor.UserId,
            CreatedAtUtc = Now, UpdatedAtUtc = Now
        });
        if (request is not null) request.CalculatedRefundableAmountSnapshot ??= amount;
        b.PaymentStatus = "REFUND_PENDING";
        b.UpdatedAtUtc = Now;
        History(b, actor.UserId, "Đã lập phiếu chờ duyệt hoàn tiền.");
        return Saved(id, "Đã lập phiếu chờ duyệt hoàn. Chưa ghi nhận chi tiền.");
    }, ct);

    public Task<BookingOutcome> RefundDecision(PaymentActor actor, Guid id, Guid refundId, string action, string? evidence,
        CancellationToken ct) => Write(actor, id, async b =>
    {
        if (actor.Role != "ADMIN") return Missing();
        var refund = await db.RefundTransactions.SingleOrDefaultAsync(r => r.Id == refundId && r.BookingId == id &&
            r.EnvironmentMode == "MANUAL", ct);
        if (refund is null) return Missing();
        if (string.IsNullOrWhiteSpace(evidence) || evidence.Trim().Length > 100)
            return Invalid("Nhập căn cứ duyệt hoặc mã chứng từ đã thực chi (tối đa 100 ký tự).");
        var note = evidence.Trim();
        var (balance, _) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, Now, ct);
        switch (action)
        {
            case "APPROVE" when refund.RefundStatus == "PENDING_APPROVAL":
                refund.RefundStatus = "APPROVED_PROCESSING";
                refund.ApprovedByUserId = actor.UserId;
                break;
            case "REJECT" when refund.RefundStatus == "PENDING_APPROVAL":
                refund.RefundStatus = "REJECTED";
                b.PaymentStatus = b.BookingStatus == "CANCELLED" ? (balance.NetReceived > 0 ? "PARTIALLY_PAID" : "UNPAID") : balance.Status;
                break;
            case "FAIL" when refund.RefundStatus == "APPROVED_PROCESSING":
                refund.RefundStatus = "FAILED";
                refund.ReconciliationStatus = "DISCREPANCY";
                b.PaymentStatus = b.BookingStatus == "CANCELLED" && balance.Refunded > 0 ? "PARTIALLY_REFUNDED" :
                    b.BookingStatus == "CANCELLED" ? (balance.NetReceived > 0 ? "PARTIALLY_PAID" : "UNPAID") : balance.Status;
                break;
            case "DISBURSE" when refund.RefundStatus == "APPROVED_PROCESSING" && refund.ApprovedByUserId is not null:
                var allowed = b.BookingStatus == "CANCELLED" ? balance.NetReceived : balance.Overpaid;
                if (balance.Pending > 0 || refund.RefundAmount > allowed) return Conflict("Cần đối soát lại số tiền có thể hoàn.");
                if (await db.RefundTransactions.AnyAsync(r => r.Id != refund.Id && r.RefundMethod == refund.RefundMethod &&
                    r.ProviderRefundId == note && r.RefundStatus == "SUCCEEDED", ct)) return Conflict("Mã chứng từ đã được dùng.");
                refund.RefundStatus = "SUCCEEDED";
                refund.ProviderRefundId = note;
                refund.RefundedAtUtc = Now;
                refund.ReconciliationStatus = "MATCHED";
                b.PaymentStatus = b.BookingStatus != "CANCELLED" ? (balance with { Refunded = balance.Refunded + refund.RefundAmount }).Status :
                    refund.RefundAmount == balance.NetReceived ? "REFUNDED" : "PARTIALLY_REFUNDED";
                break;
            default: return Conflict("Phiếu hoàn đã có kết quả hoặc chưa được duyệt.");
        }
        refund.UpdatedAtUtc = Now;
        b.UpdatedAtUtc = Now;
        History(b, actor.UserId, $"Phiếu hoàn {refund.RefundCode}: {action}. {note}");
        await SqlStayNotifications.Owner(db, b, "REFUND_" + action, refundId, null,
            "Đã cập nhật phiếu hoàn tiền", "Mở chi tiết kỳ lưu trú để theo dõi phiếu hoàn.", Now, ct);
        return Saved(id, "Đã cập nhật phiếu hoàn.");
    }, ct);

    private void History(Booking b, Guid actor, string text) => db.BookingStatusHistories.Add(new()
    {
        BookingId = b.Id, FromStatus = b.BookingStatus, ToStatus = b.BookingStatus, ChangedByUserId = actor,
        ChangedAtUtc = Now, Note = text
    });
}
