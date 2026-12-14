namespace PetHotel.Web.Models.Pets;

public static class PetCareLabels
{
    public static string MedicationRoute(string route) => route switch
    {
        "ORAL" => "Đường uống",
        "TOPICAL" => "Bôi ngoài da",
        "EYE_DROPS" => "Nhỏ mắt",
        "EAR_DROPS" => "Nhỏ tai",
        _ => "Cách khác"
    };

    public static string VaccineStatus(string status) => status switch
    {
        "VERIFIED" => "Đã đối chiếu",
        "REJECTED" => "Cần bổ sung",
        "EXPIRED" => "Hết hạn",
        _ => "Chờ đối chiếu"
    };

    public static string VaccineCheck(string status) => status switch
    {
        "READY" => "Đủ điều kiện",
        "NO_EXPIRY" => "Chưa rõ hạn",
        "EXPIRES_BEFORE_CHECKOUT" => "Hết hạn trước ngày trả",
        "UNVERIFIED" => "Cần đối chiếu",
        _ => "Chưa có hồ sơ"
    };
}
