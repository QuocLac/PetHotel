using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed partial class SqlGroomingAppointments
{
    public Task<GroomingResult> Payment(GroomingActor actor, Guid id, GroomingPaymentCommand input, CancellationToken ct) =>
        Write(actor, id, async row =>
        {
            if (row.BookingAddonItemId is not null)
                return GroomingResult.Conflict("Dịch vụ này được thanh toán cùng kỳ lưu trú.");
            if (row.FinalAmount is null)
                return GroomingResult.Conflict("Khoản phải thu sẽ có sau khi chốt các dịch vụ đã thực hiện.");
            var admin = actor.Role == "ADMIN";
            var reference = GroomingRules.Clean(input.Reference)?.ToUpperInvariant();
            if (reference?.Length > 100) return GroomingResult.Invalid("Mã tham chiếu tối đa 100 ký tự.");

            GroomingEventKind kind;
            string message;
            var selected = row.Payments.SingleOrDefault(p => p.Id == input.PaymentId);
            var (balance, hold, _) = await SettlementBalance(row, ct);
            if (hold && input.Action != GroomingPaymentAction.RejectTransfer)
                return GroomingResult.Conflict("Đang đối chiếu thanh toán. Vui lòng kiểm tra giao dịch trước khi ghi nhận hoặc điều chỉnh.");
            switch (input.Action)
            {
                case GroomingPaymentAction.VerifyTransfer when admin && selected is
                    { Kind: GroomingPaymentKind.BankTransfer, Status: GroomingPaymentStatus.Pending }:
                    if (!input.EvidenceConfirmed)
                        return GroomingResult.Invalid("Xác nhận đã đối chiếu sao kê và đúng số tiền.");
                    if (balance.Received + selected.Amount > balance.Total || await db.Set<GroomingPayment>().AnyAsync(p =>
                        p.Reference == selected.Reference && p.Status == GroomingPaymentStatus.Confirmed, ct))
                        return GroomingResult.Conflict("Mã tham chiếu đã dùng hoặc khoản thu vượt giá trị còn phải trả.");
                    selected.Status = GroomingPaymentStatus.Confirmed;
                    selected.ConfirmedByUserId = actor.UserId;
                    selected.ConfirmedAtUtc = Now;
                    kind = GroomingEventKind.TransferVerified;
                    message = "MyPet đã xác nhận khoản chuyển khoản.";
                    break;
                case GroomingPaymentAction.RejectTransfer when admin && selected is
                    { Kind: GroomingPaymentKind.BankTransfer, Status: GroomingPaymentStatus.Pending }:
                    if (reference is null) return GroomingResult.Invalid("Nhập lý do từ chối để đối soát.");
                    selected.Status = GroomingPaymentStatus.Rejected;
                    selected.ConfirmedByUserId = actor.UserId;
                    selected.ConfirmedAtUtc = Now;
                    await Record(row, actor.UserId, GroomingEventKind.TransferRejected, reference, ct, visible: false);
                    kind = GroomingEventKind.TransferRejected;
                    message = "MyPet chưa thể đối soát khoản chuyển khoản. Vui lòng kiểm tra lại thông tin.";
                    break;
                case GroomingPaymentAction.ReduceCharge when admin:
                {
                    if (input.RequestKey == Guid.Empty || input.Amount is not decimal reduction || reduction <= 0 ||
                        !GroomingRules.Dong(reduction) || GroomingRules.Clean(input.Reason) is not { Length: <= 400 } reason ||
                        reference is null)
                        return GroomingResult.Invalid("Nhập số giảm, lý do và mã căn cứ điều chỉnh.");
                    var adjustment = row.Adjustments.SingleOrDefault(a => a.RequestKey == input.RequestKey);
                    if (adjustment is not null)
                        return adjustment.Reduction == reduction && adjustment.Reason == reason && adjustment.EvidenceReference == reference
                            ? GroomingResult.Saved(row.Id)
                            : GroomingResult.Conflict("Yêu cầu điều chỉnh này đã được dùng với dữ liệu khác.");
                    if (reduction > balance.Total || balance.Pending > 0)
                        return GroomingResult.Conflict("Số giảm vượt nghĩa vụ còn hiệu lực hoặc còn khoản thu chờ đối soát.");
                    db.Add(new GroomingChargeAdjustment
                    {
                        AppointmentId = row.Id, RequestKey = input.RequestKey, Reduction = reduction,
                        Reason = reason, EvidenceReference = reference, RecordedByUserId = actor.UserId, RecordedAtUtc = Now
                    });
                    await Record(row, actor.UserId, GroomingEventKind.ChargeReduced, reason, ct, visible: false);
                    kind = GroomingEventKind.ChargeReduced;
                    message = "MyPet đã điều chỉnh giảm chi phí. Xem giá trị mới trong mục thanh toán.";
                    break;
                }
                case GroomingPaymentAction.RecordCash when actor.Role is "ADMIN" or "STAFF":
                case GroomingPaymentAction.ReportTransfer when actor.Role == "CUSTOMER":
                case GroomingPaymentAction.RecordRefund when admin:
                {
                    if (input.RequestKey == Guid.Empty || input.Amount is not decimal amount ||
                        !GroomingRules.Dong(amount) || amount == 0)
                        return GroomingResult.Invalid("Nhập số tiền nguyên dương theo VND.");
                    var prior = row.Payments.SingleOrDefault(p => p.RequestKey == input.RequestKey);
                    var isRefund = input.Action == GroomingPaymentAction.RecordRefund;
                    var isTransfer = input.Action == GroomingPaymentAction.ReportTransfer;
                    var paymentKind = isRefund ? GroomingPaymentKind.Refund
                        : isTransfer ? GroomingPaymentKind.BankTransfer : GroomingPaymentKind.Cash;
                    if (prior is not null)
                        return prior.Kind == paymentKind && prior.Amount == amount && prior.Reference == reference &&
                            prior.RefundedPaymentId == (isRefund ? input.PaymentId : null)
                            ? GroomingResult.Saved(row.Id)
                            : GroomingResult.Conflict("Yêu cầu giao dịch này đã được dùng với dữ liệu khác.");
                    if ((!isTransfer && !input.EvidenceConfirmed) || (isTransfer || isRefund) && reference is null)
                        return GroomingResult.Invalid("Xác nhận khoản tiền thực tế và nhập mã tham chiếu nếu cần.");
                    if (isRefund)
                    {
                        if (selected is not { Kind: not GroomingPaymentKind.Refund, Status: GroomingPaymentStatus.Confirmed } ||
                            amount > GroomingBalance.Refundable(row.Payments, selected))
                            return GroomingResult.Conflict("Số hoàn vượt số có thể hoàn của khoản thu đã chọn.");
                        if (GroomingRules.Clean(input.Reason) is not { Length: <= 400 } refundReason)
                            return GroomingResult.Invalid("Ghi lý do ghi nhận khoản tiền đã hoàn.");
                        if (balance.Received - amount < balance.Total && !input.ReopenBalance)
                            return GroomingResult.Conflict("Khoản hoàn sẽ phát sinh số phải thu. Điều chỉnh chi phí hoặc xác nhận rõ công nợ.");
                        await Record(row, actor.UserId, GroomingEventKind.RefundRecorded, refundReason, ct, visible: false);
                    }
                    else if (amount > balance.Unreported)
                    {
                        return GroomingResult.Conflict("Số tiền lớn hơn phần chưa được ghi nhận hoặc đang chờ đối soát.");
                    }
                    if (reference is not null && (row.Payments.Any(p => p.Reference == reference && p.Status == GroomingPaymentStatus.Pending) ||
                        await db.Set<GroomingPayment>().AnyAsync(p => p.Reference == reference && p.Status == GroomingPaymentStatus.Confirmed, ct)))
                        return GroomingResult.Conflict("Mã tham chiếu đã được sử dụng.");
                    db.Add(new GroomingPayment
                    {
                        AppointmentId = row.Id, RequestKey = input.RequestKey, Amount = amount,
                        Kind = paymentKind,
                        Status = isTransfer ? GroomingPaymentStatus.Pending : GroomingPaymentStatus.Confirmed,
                        RecordedAtUtc = Now, RecordedByUserId = actor.UserId, Reference = reference,
                        RefundedPaymentId = isRefund ? selected!.Id : null,
                        ConfirmedAtUtc = isTransfer ? null : Now, ConfirmedByUserId = isTransfer ? null : actor.UserId
                    });
                    kind = isRefund ? GroomingEventKind.RefundRecorded :
                        isTransfer ? GroomingEventKind.TransferReported : GroomingEventKind.ReceiptRecorded;
                    message = isRefund ? "MyPet đã ghi nhận số tiền thực tế đã hoàn." :
                        isTransfer ? "Đã báo chuyển khoản. MyPet sẽ đối chiếu sao kê." : "MyPet đã ghi nhận khoản tiền mặt.";
                    break;
                }
                default:
                    return GroomingResult.Invalid("Thao tác thanh toán chưa hợp lệ.");
            }
            await Record(row, actor.UserId, kind, message, ct, notify: actor.Role != "CUSTOMER");
            return GroomingResult.Saved(row.Id);
        }, ct);
}
