using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Support;

public static partial class SupportRules
{
    public const string ReservedTopic = "MYPET_BOOKING_OPERATIONS";
    public static readonly IReadOnlyDictionary<string, string> ReassignReasons = new Dictionary<string, string>
    {
        ["SUPPORT_SHIFT_CHANGED"] = "Nhân viên chuyển ca",
        ["SUPPORT_LOAD_BALANCED"] = "Cân đối công việc hỗ trợ",
        ["SUPPORT_SPECIALIST_NEEDED"] = "Phân công nhân viên phù hợp hơn"
    };
    public static readonly IReadOnlyDictionary<string, string> CloseReasons = new Dictionary<string, string>
    {
        ["SUPPORT_DUPLICATE_CONFIRMED"] = "Yêu cầu trùng đã được đối chiếu",
        ["SUPPORT_CUSTOMER_WITHDREW"] = "Khách xác nhận không cần hỗ trợ",
        ["SUPPORT_OUTSIDE_SCOPE"] = "Ngoài phạm vi hỗ trợ của khách sạn",
        ["SUPPORT_FOLLOWUP_COMPLETED"] = "Đã hoàn tất đối soát kết quả xử lý"
    };
    public static bool Reserved(string? code, string? topic) => code?.StartsWith("BKO-", StringComparison.OrdinalIgnoreCase) == true
        || topic?.StartsWith(ReservedTopic, StringComparison.OrdinalIgnoreCase) == true;
    public static bool IsG02(SupportRequest row) => Ticket().IsMatch(row.TicketCode) && (row.SourceContext == "CONTACT_PAGE" || row.SourceContext == "CHATBOT_ESCALATION" && row.PreferredChannel == "LIVE_CHAT" && row.CustomerId != null)
        && row.RelatedBookingId is null && !Reserved(row.TicketCode, row.TopicSummary);
    public static bool Open(string status) => status is "OPEN" or "IN_PROGRESS";
    public static string Label(string status) => status switch
    { "OPEN" => "Đã tiếp nhận", "IN_PROGRESS" => "Đang xử lý", "RESOLVED" => "Đã xử lý", "CLOSED" => "Đã đóng", _ => "Chưa xác định" };
    public static string Channel(string channel) => channel switch { "PHONE_CALL" => "Điện thoại", "EMAIL" => "Email", "ZALO" => "Zalo", "LIVE_CHAT" => "Chat MyPet", _ => "Liên hệ" };
    public static string ActionCode(string action) => action switch
    { "CREATE" or "CREATE_CHAT" => "SUPPORT_CREATED", "ASSIGN" or "REASSIGN" => "SUPPORT_ASSIGNED", "START" => "SUPPORT_STARTED", "RESOLVE" => "SUPPORT_RESOLVED", "CLOSE" => "SUPPORT_CLOSED", "CANCEL" => "SUPPORT_CANCELLED", _ => "" };
    public static string NewCode()
    {
        const string alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        return "HLP-" + string.Concat(Enumerable.Range(0, 12).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]));
    }
    public static string Clean(string? value, bool lines = false)
    {
        try
        {
            var text = (value ?? "").Trim().Replace("\r\n", "\n").Normalize(NormalizationForm.FormC);
            return text.Any(c => char.IsControl(c) && !(lines && c is '\n' or '\t')) ? "" : text;
        }
        catch (ArgumentException) { return ""; }
    }
    public static SupportSubmission Normalize(SupportSubmission x) => x with
    {
        ContactName = Clean(x.ContactName), ContactPhone = string.Concat(Clean(x.ContactPhone).Where(c => !char.IsWhiteSpace(c))),
        ContactEmail = x.PreferredChannel == "EMAIL" ? Clean(x.ContactEmail) : null,
        TopicSummary = Clean(x.TopicSummary, true), PreferredChannel = Clean(x.PreferredChannel)
    };
    public static Dictionary<string, string> Validate(SupportSubmission x, IReadOnlyList<string> channels)
    {
        var errors = new Dictionary<string, string>();
        if (x.ContactName is not { Length: > 0 and <= 150 }) errors["ContactName"] = "Nhập tên liên hệ, tối đa 150 ký tự.";
        if (x.ContactPhone is null || !Phone().IsMatch(x.ContactPhone)) errors["ContactPhone"] = "Nhập số điện thoại gồm 8–15 chữ số, có thể bắt đầu bằng +.";
        if (x.TopicSummary is not { Length: > 0 and <= 500 }) errors["TopicSummary"] = "Cho MyPet biết bạn cần hỗ trợ điều gì, tối đa 500 ký tự.";
        if (x.PreferredChannel is null || !channels.Contains(x.PreferredChannel, StringComparer.Ordinal)) errors["PreferredChannel"] = "Chọn kênh liên hệ đang được hỗ trợ.";
        if (x.PreferredChannel == "EMAIL" && (x.ContactEmail is not { Length: > 0 and <= 254 } || !new EmailAddressAttribute().IsValid(x.ContactEmail)
            || x.ContactEmail.Any(char.IsWhiteSpace))) errors["ContactEmail"] = "Nhập địa chỉ email để MyPet liên hệ.";
        if (!x.PurposeAcknowledged) errors["PurposeAcknowledged"] = "Bạn cần đồng ý để MyPet sử dụng thông tin cho yêu cầu này.";
        return errors;
    }
    public static bool ValidFilter(SupportFilter f) => f.Page is >= 1 and <= 1000 && f.Size is 20 or 50
        && (string.IsNullOrEmpty(f.Status) || f.Status is "OPEN" or "IN_PROGRESS" or "RESOLVED" or "CLOSED")
        && (string.IsNullOrEmpty(f.Code) || f.Code.Length <= 32 && f.Code.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));
    public static int Transition(string role, string status, string action, bool assigned)
    {
        if (role is not ("CUSTOMER" or "STAFF" or "ADMIN")) return 403;
        if (role == "CUSTOMER" && action != "CANCEL" || role == "STAFF" && action is not ("START" or "RESOLVE")
            || role == "ADMIN" && action is not ("ASSIGN" or "REASSIGN" or "CLOSE")) return 403;
        if (status == "CLOSED" || status == "RESOLVED" && action != "CLOSE") return 409;
        return action switch
        {
            "ASSIGN" => status == "OPEN" && !assigned ? 200 : 422,
            "REASSIGN" => Open(status) && assigned ? 200 : 422,
            "START" => status == "OPEN" && assigned ? 200 : 422,
            "RESOLVE" => status == "IN_PROGRESS" && assigned ? 200 : 422,
            "CANCEL" => Open(status) ? 200 : 422,
            "CLOSE" => status is "OPEN" or "IN_PROGRESS" or "RESOLVED" ? 200 : 422,
            _ => 400
        };
    }
    [GeneratedRegex("^HLP-[0123456789ABCDEFGHJKMNPQRSTVWXYZ]{12}\\z", RegexOptions.CultureInvariant)] private static partial Regex Ticket();
    [GeneratedRegex("^\\+?[0-9]{8,15}\\z", RegexOptions.CultureInvariant)] private static partial Regex Phone();
}
