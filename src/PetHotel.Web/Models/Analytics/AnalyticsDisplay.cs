using System.Globalization;
using PetHotel.Infrastructure.Application.Analytics;

namespace PetHotel.Web.Models.Analytics;

public static class AnalyticsDisplay
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static string Cash(decimal? amount) => amount.HasValue ? amount.Value.ToString("N0", Vietnamese) + " ₫" : "Chưa đủ dữ liệu";
    public static string Number(decimal? value) => value?.ToString("0.##", Vietnamese) ?? "—";
    public static string DateTimeLocal(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(AnalyticsPeriod.HotelOffset).ToString("HH:mm · dd/MM", Vietnamese);
    public static string Service(string key) => key switch { "stay" => "Lưu trú", "spa" => "Spa", _ => "Tất cả dịch vụ" };
    public static string Method(string key) => key switch
    {
        "CASH_AT_COUNTER" => "Tiền mặt",
        "MANUAL_BANK_TRANSFER" or "BANK_TRANSFER_VERIFIED" => "Chuyển khoản",
        "VNPAY" or "VNPAY_ONLINE" or "GATEWAY_ONLINE" => "Thanh toán trực tuyến",
        _ => "Phương thức khác"
    };

    public static string Status(string key) => key switch
    {
        "PENDING" or "Pending" => "Chờ xác nhận",
        "CONFIRMED" or "Confirmed" => "Đã xác nhận",
        "CHECKED_IN" or "CheckedIn" => "Đã đón bé",
        "CHECKED_OUT" or "Completed" => "Đã bàn giao",
        "CANCELLED" or "Cancelled" => "Đã hủy",
        "REJECTED" or "Rejected" => "Không tiếp nhận",
        "NO_SHOW" or "NoShow" => "Khách chưa đến",
        "InProgress" => "Đang chăm sóc",
        "ReadyForPickup" => "Chờ bàn giao",
        "Interrupted" => "Đã dừng chăm sóc",
        _ => "Trạng thái khác"
    };

    public static string CsvCell(string text)
    {
        var trimmed = text.TrimStart();
        var escaped = (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) ||
            (text.Length > 0 && "\t\r\n".Contains(text[0])) ? "'" + text : text;
        return "\"" + escaped.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}

public sealed class DashboardFilter
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? Days { get; set; }
    public string? Preset { get; set; }
    public string Service { get; set; } = "all";

    public bool TryPeriod(TimeProvider clock, out AnalyticsPeriod period)
    {
        period = null!;
        var today = AnalyticsPeriod.HotelDate(clock.GetUtcNow());
        if (Service is not ("all" or "stay" or "spa")) return false;
        if (From.HasValue || To.HasValue)
            return From.HasValue && To.HasValue && Days is null && Preset is null &&
                AnalyticsPeriod.TryCreate(From.Value, To.Value, today, out period);
        if (Preset is not null)
        {
            if (Days.HasValue) return false;
            var start = Preset switch
            {
                "day" => today,
                "week" => today.AddDays(-(((int)today.DayOfWeek + 6) % 7)),
                "month" => new DateOnly(today.Year, today.Month, 1),
                "quarter" => new DateOnly(today.Year, (today.Month - 1) / 3 * 3 + 1, 1),
                "year" => new DateOnly(today.Year, 1, 1),
                _ => DateOnly.MinValue
            };
            return AnalyticsPeriod.TryCreate(start, today, today, out period);
        }
        return (Days is null or 7 or 30 or 90 or 365) &&
            AnalyticsPeriod.TryCreate(today.AddDays(1 - (Days ?? 30)), today, today, out period);
    }
}
