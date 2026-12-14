using System.Security.Claims;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;

namespace PetHotel.Web.Models.Payments;

public sealed record BookingPaymentsPanel(BookingPaymentView Payment, string Area, int? RequestedPage = null)
{
    public IReadOnlyList<StayChargeRow> Charges { get; init; } = [];
    public ManualTransferDestination? TransferDestination { get; init; }
    public bool HasOpenTiming { get; init; }
    public IReadOnlyList<OrderOnlinePayment> OnlinePayments { get; init; } = [];
    public Guid? ReturnedPayment { get; init; }
    public PaymentBalance Balance
    {
        get
        {
            var actual = Payment.Balance;
            if (Payment.IncludesOnlineReceipts) return actual;
            var confirmed = OnlinePayments.Where(entry => entry.Status == "SUCCEEDED").ToArray();
            return actual with
            {
                Received = actual.Received + confirmed.Sum(entry => entry.Payment.Amount),
                Refunded = actual.Refunded + confirmed.Sum(entry => OnlinePaymentDisplay.Refunded(entry.Payment))
            };
        }
    }
    public OrderOnlinePayment? PendingOnline => OnlinePayments.FirstOrDefault(entry => entry.Status == "PENDING_PROVIDER");
    private const int PageSize = 10;
    private IEnumerable<PaymentEntry> Ledger => Payment.Entries.Where(entry => entry.Mode != "SANDBOX");
    private IEnumerable<(DateTime When, PaymentEntry? Receipt, OrderOnlinePayment? Online)> History => Ledger
        .Select(entry => (entry.PaidAtUtc ?? entry.CreatedAtUtc, (PaymentEntry?)entry, (OrderOnlinePayment?)null))
        .Concat(OnlinePayments.Select(entry => (entry.Payment.ConfirmedAtUtc ?? entry.Payment.CreatedAtUtc, (PaymentEntry?)null, (OrderOnlinePayment?)entry)))
        .OrderByDescending(entry => entry.Item1);
    public int HistoryCount => Ledger.Count() + OnlinePayments.Count;
    public int TotalPages => Math.Max(1, (HistoryCount - 1) / PageSize + 1);
    public int Page => Math.Clamp(RequestedPage ?? (ReturnedPayment is Guid returned
        ? History.TakeWhile(entry => entry.Online?.Payment.Id != returned).Count() / PageSize + 1 : 1), 1, TotalPages);
    public IEnumerable<(DateTime When, PaymentEntry? Receipt, OrderOnlinePayment? Online)> VisibleEntries =>
        History.Skip((Page - 1) * PageSize).Take(PageSize);

    public static bool IsHistoryQuery(IQueryCollection query) => query.Count == 0 || ReadHistoryPage(query).HasValue;

    public static int? ReadHistoryPage(IQueryCollection query) =>
        query.Count == 1 && query.TryGetValue("paymentPage", out var values) && values.Count == 1 &&
        int.TryParse(values[0], out var page) && page > 0 ? page : null;
}
public sealed record PaymentForm(string Action, ReceiptMethod Method, PaymentBalance Balance, bool DepositOnly,
    bool PreferDeposit = false);

public sealed record BankTransferInstructions(ManualTransferDestination Destination, decimal Amount, string? Reference);

public sealed record ManualTransferDestination(string Bank, string AccountNumber, string AccountHolder)
{
    public static ManualTransferDestination? Read(IConfiguration configuration)
    {
        var section = configuration.GetSection("Payments:ManualTransfer");
        if (!bool.TryParse(section["Verified"], out var verified) || !verified) return null;
        var bank = section["Bank"]?.Trim();
        var account = section["AccountNumber"]?.Trim();
        var holder = section["AccountHolder"]?.Trim();
        return bank is { Length: > 0 and <= 100 } && holder is { Length: > 0 and <= 150 } &&
            account is { Length: >= 6 and <= 34 } && account.All(char.IsAsciiDigit)
            ? new(bank, account, holder)
            : null;
    }
}

public static class PaymentDisplay
{
    public static PaymentActor? Actor(ClaimsPrincipal user, string role) =>
        user.IsInRole(role) && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? new(id, role) : null;

    public static string Method(string method) => method switch
    {
        "BANK_TRANSFER_VERIFIED" => "Chuyển khoản",
        "CASH_AT_COUNTER" => "Tiền mặt",
        "GATEWAY_ONLINE" => "Thanh toán trực tuyến",
        _ => "Phương thức khác"
    };

    public static string Purpose(string purpose) => purpose switch
    {
        "DEPOSIT" => "Đặt cọc",
        "FULL_PAYMENT" => "Thanh toán toàn bộ",
        "ADDITIONAL_CHARGE" => "Phụ thu",
        _ => "Thanh toán số dư"
    };

    public static string Status(PaymentEntry entry) => entry.Status switch
    {
        "PENDING_REVIEW" => "Chờ đối soát",
        "SUCCEEDED" => "Đã thu",
        "FAILED" when entry.FailureReason is not null => "Đối soát bị từ chối",
        "FAILED" => "Thất bại",
        "EXPIRED" => "Hết hạn",
        "CANCELLED" => "Đã hủy",
        "PENDING_PROVIDER" => "Chờ xác nhận",
        _ => "Đã khởi tạo"
    };

    public static string Time(DateTime utc) => utc.AddHours(7).ToString("HH:mm dd/MM/yyyy");
}
