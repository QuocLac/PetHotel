using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;

namespace PetHotel.Web.Models.Bookings;

public sealed record BookingChangeReview(StayChangePreview Preview, PaymentBalance Balance);
public sealed record BookingChangeQueue(StayChangeQueueRow[] Items, int Page, bool More);
public sealed record BookingActionPanel(StayChangePanel Stay, string Area);

public static class BookingChangeDisplay
{
    public static string Kind(string kind) => kind switch
    {
        "DATE_CHANGE" => "Đổi ngày lưu trú",
        "TIME_CHANGE" => "Đổi giờ nhận hoặc trả bé",
        "ADDON" => "Thêm dịch vụ",
        "CANCELLATION" => "Hủy đặt chỗ",
        _ => "Thay đổi đặt chỗ"
    };

    public static string Status(string status) => status switch
    {
        "PENDING" => "Chờ MyPet xem xét",
        "APPROVED" => "Đã chấp thuận",
        "REJECTED" => "Đã từ chối",
        "CANCELLED" => "Đã hủy",
        _ => "Đã cập nhật"
    };

    public static string Fulfillment(string status) => status switch
    {
        "SCHEDULED" => "Đã lên lịch",
        "IN_PROGRESS" => "Đang thực hiện",
        "COMPLETED" => "Đã thực hiện",
        "CANCELLED" => "Không thực hiện",
        _ => "Đang theo dõi"
    };

    public static string Refund(string status) => status switch
    {
        "PENDING_APPROVAL" => "Chờ duyệt hoàn",
        "APPROVED_PROCESSING" => "Đã duyệt, chờ xác nhận thực chi",
        "SUCCEEDED" => "Đã xác nhận thực chi",
        "REJECTED" => "Từ chối hoàn",
        "FAILED" => "Thực chi chưa thành công",
        _ => "Đang kiểm tra"
    };

    public static string Clock(TimeOnly? value) => value?.ToString("HH:mm") ?? "Chờ điều phối";
}
