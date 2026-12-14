namespace PetHotel.Web.Models.Pets;

public static class StayCareDisplay
{
    public static string Care(string? value) => value switch
    {
        "FEEDING" => "Cho ăn", "WATER" => "Uống nước", "EXERCISE_PLAY" => "Vận động",
        "HYGIENE_GROOMING" => "Vệ sinh", "GENERAL_OBSERVATION" => "Quan sát hành vi", "MEDICATION" => "Thực hiện thuốc",
        _ => "Cập nhật chăm sóc"
    };

    public static string Mood(string value) => value switch
    {
        "NORMAL" => "Bình thường", "REDUCED" => "Giảm", "REFUSED" => "Từ chối",
        "ENERGETIC" => "Năng động", "ANXIOUS" => "Lo lắng", _ => "Đã quan sát"
    };

    public static string Severity(string value) => value switch
    {
        "LOW" => "Nhẹ", "MODERATE" => "Theo dõi", "URGENT" => "Nghiêm trọng", "CRITICAL_EMERGENCY" => "Khẩn cấp",
        _ => "Cần xem xét"
    };

    public static string Incident(string value) => value switch
    {
        "OPEN" => "Mới ghi nhận", "CONTACTING_OWNER" => "Đang liên hệ", "IN_TREATMENT" => "Đang xử lý",
        "RESOLVED" => "Đã giải quyết", "CLOSED" => "Đã đóng", _ => "Đang cập nhật"
    };

    public static string Action(string value) => value switch
    {
        "CALL_OWNER" => "Gọi chủ nuôi", "CALL_EMERGENCY_CONTACT" => "Gọi liên hệ khẩn cấp", "FIRST_AID" => "Ghi biện pháp ban đầu",
        "VET_TRANSFER" => "Ghi nhận chuyển cơ sở thú y", "RESOLVE" => "Đánh dấu đã giải quyết",
        "SEND_ALERT" => "Đã gửi cảnh báo", _ => "Ghi diễn biến"
    };

    public static string Outcome(string value) => value switch
    {
        "REACHED_CONFIRMED" => "Đã liên hệ", "NO_ANSWER" => "Không bắt máy", "LEFT_MESSAGE" => "Đã để lại lời nhắn",
        _ => "Đã ghi nhận"
    };
}
