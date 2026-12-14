namespace PetHotel.Web.Models.Bookings;

public static class CancellationReasons
{
    public static IReadOnlyDictionary<string, string> Choices { get; } = new Dictionary<string, string>
    {
        ["plans"] = "Kế hoạch của tôi đã thay đổi",
        ["health"] = "Bé cần nghỉ ngơi hoặc chăm sóc sức khỏe",
        ["incorrect"] = "Tôi đặt nhầm lịch hoặc dịch vụ",
        ["other"] = "Khác"
    };

    public static string? Resolve(string choice, string? detail) =>
        choice == "other" ? detail?.Trim() : Choices.GetValueOrDefault(choice);
}
