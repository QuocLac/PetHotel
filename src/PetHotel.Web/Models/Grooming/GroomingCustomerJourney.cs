using PetHotel.Infrastructure.Domain;

namespace PetHotel.Web.Models.Grooming;

public sealed record GroomingCustomerJourney(int? Step, string Title, string Message)
{
    public static GroomingCustomerJourney From(GroomingAppointment item, decimal? outstanding = null, bool pendingPayment = false)
    {
        var linked = item.BookingAddonItemId is not null;
        return item.Status switch
        {
            GroomingStatus.Pending => new(0, "Đã gửi yêu cầu", "MyPet sẽ kiểm tra giờ hẹn và xác nhận. Bạn chưa cần đưa bé đến hoặc thanh toán."),
            GroomingStatus.Confirmed => new(1, "Lịch hẹn đã được xác nhận", linked ? "MyPet sẽ chăm sóc bé trong kỳ lưu trú theo giờ đã xác nhận." : "Đưa bé đến MyPet theo giờ đã xác nhận. Hãy báo trước nếu sức khỏe của bé có thay đổi."),
            GroomingStatus.CheckedIn => new(2, "MyPet đã tiếp nhận bé", "Nhân viên sẽ kiểm tra tình trạng của bé trước khi bắt đầu chăm sóc."),
            GroomingStatus.InProgress => new(2, "Bé đang được chăm sóc", "Bạn có thể theo dõi cập nhật và phản hồi các đề xuất dịch vụ tại đây."),
            GroomingStatus.ReadyForPickup => new(3, "Đã hoàn thành chăm sóc", linked
                ? "Chi phí Spa nằm trong kỳ lưu trú. Bạn đón bé theo lịch lưu trú đã xác nhận."
                : outstanding == 0
                    ? "Bé đã sẵn sàng để đón. Bạn có thể xem lại chi phí và giao dịch trong lịch hẹn."
                    : pendingPayment
                        ? "Bé đã sẵn sàng để đón. MyPet đang xác nhận khoản thanh toán của bạn."
                        : "Bé đã sẵn sàng để đón. Xem khoản còn phải trả và phương thức thanh toán bên dưới."),
            GroomingStatus.Completed => new(4, "Đã bàn giao bé", "Bạn có thể xem lại dịch vụ, hình ảnh và lịch sử của bé."),
            GroomingStatus.Interrupted => new(null, item.HandedOverAtUtc is not null ? "Đã bàn giao sau khi dừng chăm sóc" : "Buổi chăm sóc đã dừng", item.HandedOverAtUtc is not null ? "Xem kết quả dịch vụ và chi phí đã ghi nhận." : "MyPet sẽ trao đổi với bạn về tình trạng của bé và bước tiếp theo. Xem tiến trình để biết cập nhật."),
            GroomingStatus.Cancelled => new(null, "Lịch đã hủy", "Bạn có thể đặt lịch mới khi cần chăm sóc bé."),
            GroomingStatus.Rejected => new(null, "Lịch chưa được MyPet chấp nhận", "Xem cập nhật bên dưới hoặc chọn một giờ hẹn khác."),
            GroomingStatus.NoShow => new(null, "Đã qua giờ hẹn", "Bạn có thể đặt một lịch mới phù hợp hơn."),
            _ => new(null, "Đang cập nhật lịch hẹn", "Xem tiến trình chăm sóc để biết thêm thông tin.")
        };
    }
}
