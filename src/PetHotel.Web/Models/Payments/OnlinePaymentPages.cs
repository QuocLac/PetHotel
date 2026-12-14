using PetHotel.Infrastructure.Domain;

namespace PetHotel.Web.Models.Payments;

public sealed record OnlinePaymentPage(VnPaySandboxPayment[] Entries, int Page);
public sealed record OnlinePaymentDetail(VnPaySandboxPayment Payment,
    bool CanUseProviderBackOffice, bool CanSimulate, DateTime NowUtc);
public sealed record SandboxPaymentOffer(Guid Target, string Purpose, bool Resume = false);
public sealed record OrderOnlinePayment(VnPaySandboxPayment Payment, string Status, bool CanCheck);

public static class OnlinePaymentDisplay
{
    public const string ReturnedPaymentKey = "ReturnedVnPayPayment";
    public const string ProviderReturnKey = "SignedVnPayReturn";
    public static string Anchor(Guid id) => $"payment-{id:N}";
    public static decimal Refunded(VnPaySandboxPayment payment) =>
        payment.Refunds.Where(refund => refund.Status == "SUCCEEDED").Sum(refund => refund.Amount);
    public static string CustomerOrderPath(VnPaySandboxPayment payment, bool showTransaction) => payment.BookingId is Guid booking
        ? $"/Customer/Bookings/{booking:D}#{(showTransaction ? Anchor(payment.Id) : "booking-payment")}"
        : payment.GroomingAppointmentId is Guid spa
            ? $"/Customer/Grooming/{spa:D}#{(showTransaction ? Anchor(payment.Id) : "grooming-payment")}"
            : "/Customer/Bookings";

    public static OrderOnlinePayment ForOrder(VnPaySandboxPayment row, DateTime now, bool canCheck) =>
        new(row, row.Status == "PENDING_PROVIDER" && row.ExpiresAtUtc <= now ? "EXPIRED" : row.Status,
            canCheck && row.ProviderTransactionId is null && row.Status == "PENDING_PROVIDER");

    public static string Status(string status, bool simulated = false) => status switch
    {
        "PENDING_PROVIDER" => "Đang chờ xác nhận thanh toán",
        "SUCCEEDED" => "Giao dịch đã được xác nhận",
        "DISCREPANCY" => "Giao dịch cần kiểm tra",
        "FAILED" => "Thanh toán thất bại",
        "CANCELLED" => "Đã hủy thanh toán",
        "EXPIRED" => "Đã hết hạn thanh toán",
        "PROCESSING" => "Đang yêu cầu hoàn",
        "NEEDS_REVIEW" => "Khoản hoàn cần đối soát",
        "REJECTED" => "Yêu cầu hoàn bị từ chối",
        _ => "Đang cập nhật"
    };

    public static string Purpose(string purpose) => purpose switch
    {
        "DEPOSIT" => "Đặt cọc lưu trú",
        "BALANCE" => "Thanh toán kỳ lưu trú",
        _ => "Thanh toán Spa & Grooming"
    };
}
