using System.Globalization;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Web.Models.Grooming;

public static class GroomingDisplay
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    public static string Money(decimal amount) => amount.ToString("N0", Vietnamese) + " ₫";
    public static string Date(DateTime utc) => GroomingRules.InVietnam(utc).ToString("HH:mm dd/MM/yyyy", Vietnamese);
    public static string Time(DateTime utc) => GroomingRules.InVietnam(utc).ToString("HH:mm", Vietnamese);
    public static string Input(DateTime utc) => GroomingRules.InVietnam(utc).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
    public static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string LocalInput(DateTime local) => local.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
    public static string Species(string species) => species == "CAT" ? "Mèo" : "Chó";
    public static string Coat(string coat) => coat == "LONG" ? "Lông dài" : "Lông ngắn";
    public static string Status(GroomingStatus status) => status switch
    {
        GroomingStatus.Pending => "Chờ xác nhận", GroomingStatus.Confirmed => "Đã xác nhận",
        GroomingStatus.CheckedIn => "Đã tiếp nhận", GroomingStatus.InProgress => "Đang chăm sóc",
        GroomingStatus.ReadyForPickup => "Sẵn sàng bàn giao", GroomingStatus.Completed => "Đã bàn giao",
        GroomingStatus.Cancelled => "Đã hủy", GroomingStatus.NoShow => "Không đến",
        GroomingStatus.Rejected => "Từ chối", GroomingStatus.Interrupted => "Đã dừng", _ => ""
    };
    public static string Line(GroomingLineStatus status) => status switch
    {
        GroomingLineStatus.Agreed => "Đã đồng ý", GroomingLineStatus.Completed => "Đã thực hiện",
        GroomingLineStatus.Omitted => "Không thực hiện", GroomingLineStatus.Proposed => "Chờ đồng ý",
        GroomingLineStatus.Declined => "Đã từ chối", _ => ""
    };
}
