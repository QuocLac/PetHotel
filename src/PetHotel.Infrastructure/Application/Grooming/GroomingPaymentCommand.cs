namespace PetHotel.Infrastructure.Application.Grooming;

public enum GroomingPaymentAction { RecordCash, ReportTransfer, VerifyTransfer, RejectTransfer, RecordRefund, ReduceCharge }
public sealed record GroomingPaymentCommand(GroomingPaymentAction Action, Guid RequestKey, decimal? Amount,
    string? Reference, Guid? PaymentId, bool EvidenceConfirmed, string? Reason = null, bool ReopenBalance = false);
