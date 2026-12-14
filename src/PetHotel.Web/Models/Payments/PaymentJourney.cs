using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Web.Models.Payments;

public sealed record PaymentJourneyStep(string Title, string State, string Detail);

public sealed record PaymentJourney(IReadOnlyList<PaymentJourneyStep> Steps, string Next, string? Action = null, string? Href = null)
{
    private const string Done = "done";
    private const string Current = "current";
    private const string Waiting = "waiting";
    private const string Closed = "closed";

    public static PaymentJourney For(BookingPaymentsPanel panel)
    {
        var payment = panel.Payment;
        var balance = payment.HasOnlineSettlementHold ? payment.Balance : panel.Balance;
        var pendingOnline = panel.PendingOnline;
        var customer = panel.Area == "Customer";
        if (payment.BookingStatus is "CANCELLED" or "REJECTED" or "NO_SHOW")
            return ClosedBooking(panel);
        if (!payment.IsPayable)
            return new([new("Xác nhận đơn", Current, "MyPet đang xét lịch và phòng"),
                new("Tiền cọc", Waiting, "Sau khi xác nhận"), new("Quyết toán", Waiting, "Khi kết thúc kỳ lưu trú"),
                new("Bàn giao", Waiting, "Sau khi chốt chi phí")], "Đang chờ MyPet xác nhận. Chưa đến bước thanh toán.");

        var handedOver = payment.BookingStatus == "CHECKED_OUT";
        var settling = payment.BookingStatus == "CHECKED_IN" || handedOver;
        var openCharges = payment.HasUnresolvedServices || panel.HasOpenTiming;
        var needsRefund = balance.Overpaid > 0 || payment.IsRefundInProgress;
        var depositDone = balance.DepositOutstanding == 0;
        var settlementDone = depositDone && balance.Outstanding == 0 && balance.Pending == 0 && !openCharges && !needsRefund && !payment.HasOnlineSettlementHold;
        var steps = new PaymentJourneyStep[]
        {
            new("Xác nhận đơn", Done, payment.ConfirmedAtUtc is { } confirmed ? PaymentDisplay.Time(confirmed) : "MyPet đã xác nhận"),
            new("Tiền cọc", depositDone ? Done : Current, balance.RequiredDeposit == 0 ? "Đơn không yêu cầu cọc"
                : depositDone ? $"Đã đủ {BookingDisplay.Money(balance.RequiredDeposit)}"
                : pendingOnline?.Payment.Purpose == "DEPOSIT" ? "Đang chờ xác nhận thanh toán"
                : balance.DepositUnderReview > 0 ? $"Chờ đối soát {BookingDisplay.Money(balance.DepositUnderReview)}"
                : $"Còn thiếu {BookingDisplay.Money(balance.DepositOutstanding)}"),
            new("Quyết toán", settlementDone ? Done : depositDone && (settling || balance.Pending > 0 || needsRefund || pendingOnline is not null) ? Current : Waiting,
                balance.Overpaid > 0 ? $"Thu dư {BookingDisplay.Money(balance.Overpaid)} cần xử lý"
                : needsRefund ? "Đang đối chiếu khoản hoàn"
                : openCharges ? "Chờ chốt dịch vụ hoặc phụ thu"
                : settlementDone ? settling ? "Đã quyết toán đủ" : "Đã nhận đủ theo bảng kê"
                : pendingOnline?.Payment.Purpose == "BALANCE" ? "Đang chờ xác nhận thanh toán"
                : balance.Pending > 0 && depositDone ? $"Chờ đối soát {BookingDisplay.Money(balance.Pending)}"
                : settling ? $"Còn lại {BookingDisplay.Money(balance.Outstanding)}" : "Theo dõi đến ngày trả bé"),
            new("Bàn giao", handedOver ? Done : settlementDone && settling ? Current : Waiting,
                handedOver ? payment.CheckedOutAtUtc is { } completed ? PaymentDisplay.Time(completed) : "Đã trả tất cả bé"
                : settlementDone && settling ? "Có thể tiếp tục kiểm tra bàn giao" : "Sau khi chốt ca")
        };
        if (needsRefund) return new(steps, "MyPet đang đối chiếu khoản nhận dư hoặc phiếu hoàn.",
            customer || panel.Area == "Admin" ? "Xem khoản hoàn" : null,
            customer || panel.Area == "Admin" ? "#booking-refunds" : null);
        if (payment.HasOnlineSettlementHold)
            return new(steps, pendingOnline is not null ? "Đang chờ xác nhận thanh toán." :
                "Đang cập nhật thanh toán. Vui lòng không thanh toán lại.",
                panel.Area == "Admin" ? "Xem giao dịch trực tuyến" : "Xem lịch sử",
                panel.Area == "Admin" ? "/Admin/OnlinePayments" : "#booking-payment-history");
        if (balance.Pending > 0)
            return panel.Area == "Admin"
                ? new(steps, "Đối chiếu số tiền và mã ngân hàng của khoản đang chờ.", "Mở đối soát", "/Admin/Payments")
                : new(steps, "Khoản đã khai báo đang chờ MyPet xác nhận.", "Xem lịch sử", "#booking-payment-history");
        if (pendingOnline is not null)
            return new(steps, "MyPet đang chờ kết quả thanh toán. Bạn có thể kiểm tra trạng thái ngay trong đơn.",
                "Xem giao dịch", "#" + OnlinePaymentDisplay.Anchor(pendingOnline.Payment.Id));
        if (!depositDone)
            return new(steps, customer ? "Hoàn tất tiền cọc trước khi đưa bé đến." : "Đối chiếu đủ cọc trước khi tiếp nhận bé.");
        if (handedOver && settlementDone)
            return new(steps, "Đơn đã quyết toán và hoàn tất bàn giao.", "Xem lịch sử", "#booking-payment-history");
        if (!settling)
            return new(steps, customer ? "Chuẩn bị đưa bé đến theo lịch đã xác nhận." : "Tiếp tục đối chiếu hồ sơ khi nhận bé.");
        if (openCharges)
            return new(steps, customer ? "MyPet đang cập nhật dịch vụ hoặc phụ thu thực tế." :
                "Chốt dịch vụ và đối chiếu giờ thực tế trước khi quyết toán.", "Xem dịch vụ và điều phối", "#booking-actions");
        if (!settlementDone)
            return new(steps, customer ? "Thanh toán số tiền còn lại để hoàn tất quyết toán." : "Đối chiếu khoản còn phải thu trước khi bàn giao.");
        return new(steps, customer ? "Chi phí đã chốt. MyPet sẽ xác nhận khi bàn giao bé." : "Kiểm tra người nhận và hoàn tất biên bản trả từng bé.");
    }

    private static PaymentJourney ClosedBooking(BookingPaymentsPanel panel)
    {
        var payment = panel.Payment;
        var balance = panel.Balance;
        var label = BookingDisplay.Status(payment.BookingStatus!);
        var closed = new PaymentJourneyStep(label, Closed,
            payment.CancelledAtUtc is { } at ? PaymentDisplay.Time(at) : "Quy trình lưu trú đã đóng");
        if (balance.Received == 0 && balance.Pending == 0)
            return new([closed], "Đơn chưa ghi nhận khoản thu.");
        if (balance.Pending > 0)
            return new([closed, new("Đối chiếu giao dịch", Current, $"Chờ đối soát {BookingDisplay.Money(balance.Pending)}")],
                "MyPet cần đối chiếu khoản đã khai báo.", "Xem lịch sử", "#booking-payment-history");
        var refunded = balance.Refunded > 0 && balance.NetReceived == 0;
        var refund = refunded ? new PaymentJourneyStep("Hoàn tiền", Done, $"Đã thực chi {BookingDisplay.Money(balance.Refunded)}")
            : new PaymentJourneyStep("Đối chiếu khoản hoàn", Current, payment.IsRefundInProgress ? "Hồ sơ đang xử lý"
            : $"Còn thực nhận {BookingDisplay.Money(balance.NetReceived)}");
        return new([closed, refund], refunded ? "Mở hồ sơ hoàn để xem giao dịch đã ghi nhận." : "Theo dõi kết quả xử lý số tiền đã thu.",
            "Xem khoản hoàn", "#booking-refunds");
    }
}
