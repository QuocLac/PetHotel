namespace PetHotel.Infrastructure.Application.Payments;

public sealed record GatewayReceipt(Guid RequestId, long AmountInMinorUnits, string ResponseCode,
    string TransactionStatus, string? ProviderTransactionId, DateTime? PaidAtUtc, string Digest, string Source,
    string? TransactionType = null)
{
    public bool Succeeded => ResponseCode == "00" && TransactionStatus == "00" &&
        ProviderTransactionId is { Length: > 0 and <= 15 } id && id.Any(c => c != '0') && id.All(char.IsAsciiDigit);
}

public sealed record SandboxPaymentPolicy(bool CanSimulate, bool HasLocalReturnUrl,
    bool AllowCustomerCheckout = false, bool AllowLocalProviderQuery = false,
    bool ProtectStagingBookingPayments = false, bool ApplyBookingOnlineReceipts = false, bool ApplyGroomingOnlineReceipts = false)
{
    public bool CanUseProviderBackOffice => !HasLocalReturnUrl;
    public bool CanQueryProvider => CanUseProviderBackOffice || AllowLocalProviderQuery;
}

public interface ISandboxGateway
{
    bool Enabled { get; }
    Uri PaymentUrl(Guid id, decimal amount, DateTime createdAtUtc, DateTime expiresAtUtc, string ip);
    GatewayReceipt? ReadCallback(IReadOnlyDictionary<string, string> fields);
    Task<GatewayReceipt?> Query(Guid id, DateTime createdAtUtc, string? transactionNo, CancellationToken ct);
    Task<GatewayReceipt?> Refund(Guid refundId, Guid originalId, DateTime originalCreatedAtUtc,
        string originalTransactionNo, decimal amount, bool full, CancellationToken ct);
}
