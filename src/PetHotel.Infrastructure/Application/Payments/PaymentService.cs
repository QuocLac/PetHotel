namespace PetHotel.Infrastructure.Application.Payments;

public interface IPaymentService
{
    Task<BookingPaymentView?> GetAsync(PaymentActor actor, Guid bookingId, CancellationToken ct = default);
    Task<TransferQueue?> GetTransfersAsync(PaymentActor actor, int page, CancellationToken ct = default);
    Task<PaymentResult> RecordAsync(PaymentActor actor, Guid bookingId, RecordPayment request, CancellationToken ct = default);
    Task<PaymentResult> ReviewAsync(PaymentActor actor, Guid bookingId, Guid paymentId, ReviewTransfer request, CancellationToken ct = default);
}

public sealed record PaymentActor(Guid UserId, string Role);
public enum ReceiptMethod { Cash = 1, Transfer }
public sealed record RecordPayment(Guid RequestId, ReceiptMethod Method, decimal Amount, bool Deposit, string? Reference, bool CashReceived);
public sealed record ReviewTransfer(bool Approve, bool StatementMatched, string? Reason);

public enum PaymentOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record PaymentResult(PaymentOutcome Outcome, string Message = "");

public sealed record PaymentEntry(Guid Id, string Code, decimal Amount, string Purpose, string Method, string Status,
    string Mode, string? Reference, DateTime CreatedAtUtc, DateTime? PaidAtUtc, string? FailureReason);

public sealed record PaymentBalance(decimal Total, decimal RequiredDeposit, decimal Received, decimal Refunded,
    decimal Pending, decimal PendingDeposit)
{
    public decimal NetReceived => Received - Refunded;
    public decimal Outstanding => Math.Max(0, Total - NetReceived);
    public decimal Overpaid => Math.Max(0, NetReceived - Total);
    public decimal DepositOutstanding => Math.Max(0, RequiredDeposit - Math.Max(0, NetReceived));
    public decimal Available => Math.Max(0, Outstanding - Pending);
    public decimal DepositUnderReview => Math.Min(Pending, DepositOutstanding);
    public decimal AvailableDeposit => Math.Min(Available, DepositOutstanding - DepositUnderReview);
    public decimal BalanceAfterDeposit => Math.Max(0, Outstanding - DepositOutstanding);

    public string Status => Overpaid > 0 ? "REFUND_PENDING"
        : Outstanding == 0 ? "PAID_IN_FULL"
        : NetReceived <= 0 ? RequiredDeposit > 0 ? "DEPOSIT_PENDING" : "UNPAID"
        : RequiredDeposit > 0 && NetReceived == RequiredDeposit ? "DEPOSIT_PAID"
        : "PARTIALLY_PAID";
}

public sealed record BookingPaymentView(Guid BookingId, PaymentBalance Balance, bool DepositOnly, bool CanRecordCash,
    bool CanReportTransfer, bool IsPayable, bool IsRefundInProgress, IReadOnlyList<PaymentEntry> Entries)
{
    public string? BookingStatus { get; init; }
    public string? BookingCode { get; init; }
    public DateTime? DepositDueAtUtc { get; init; }
    public DateTime? ConfirmedAtUtc { get; init; }
    public DateTime? CheckedOutAtUtc { get; init; }
    public DateTime? CancelledAtUtc { get; init; }
    public bool HasUnresolvedServices { get; init; }
    public bool HasOnlineSettlementHold { get; init; }
    public bool IncludesOnlineReceipts { get; init; }
}

public sealed record PendingTransfer(Guid BookingId, string BookingCode, string CustomerName, PaymentEntry Entry);
public sealed record TransferQueue(int Page, bool HasNext, IReadOnlyList<PendingTransfer> Items);
