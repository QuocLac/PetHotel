using System.Globalization;
using System.Text;

namespace PetHotel.Infrastructure.Application.Assistant;

// The model recommends a route; only this policy can authorize a handoff UI.
public sealed record AssistantEscalation(string Category, string Priority, string Reply)
{
    public static AssistantEscalation? Required(AssistantRequest request)
    {
        var normalized = string.Concat(request.Question.ToLowerInvariant().Replace('đ', 'd')
            .Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
            .Select(c => char.IsLetterOrDigit(c) ? c : ' '));
        var words = " " + string.Join(' ', normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
        bool Has(params string[] terms) => terms.Any(t => words.Contains($" {t} ", StringComparison.Ordinal));
        var pet = Has("be", "cho", "meo", "thu cung");
        if (pet && new[] { "kho tho", "bat tinh", "co giat", "chay mau nhieu", "non lien tuc" }
            .Any(symptom => Has(symptom) && !Has("khong " + symptom, "khong bi " + symptom)))
            return For("PET_HEALTH") with { Priority = "URGENT" };
        if (Has("bi tru tien", "da tru tien", "bi tru hai lan", "tru tien hai lan") &&
            Has("chua", "khong", "hai lan", "2 lan", "loi", "van bao"))
            return For("PAYMENT");
        if (Has("da thanh toan", "thanh toan roi", "da chuyen khoan") &&
            Has("chua cap nhat", "chua thanh toan", "chua nhan", "khong cap nhat", "van bao", "khong thay"))
            return For("PAYMENT");
        if (!Has("khong muon hoan tien", "khong yeu cau hoan tien", "khong muon khieu nai") &&
            Has("muon hoan tien", "yeu cau hoan tien", "doi lai tien", "khieu nai", "phan anh dich vu"))
            return For(Has("hoan tien", "doi lai tien") ? "PAYMENT" : "COMPLAINT");
        if (Has("hoi mai", "hoi nay gio", "hoi nhieu lan", "noi mai") &&
            Has("khong giai quyet", "chua giai quyet", "khong hieu", "khong giup"))
            return For("COMPLAINT");
        if (pet && Has("bi thuong", "bi can", "bi mat") &&
            Has("dang gui", "dang luu tru", "tai mypet", "o khach san", "nhan vien bao"))
            return For("PET_HEALTH") with { Priority = "URGENT" };
        return request.Topic == AssistantTopic.HumanSupport ? For("GENERAL") : null;
    }

    public static AssistantEscalation? FromModel(GeneratedAssistantReply reply, AssistantRequest? request = null)
    {
        if (reply.Action != "HANDOFF") return null;
        if (request is not null)
        {
            var question = request.Question.ToLowerInvariant();
            if (new[] { "không muốn gặp nhân viên", "không cần gặp nhân viên", "không muốn nói chuyện với nhân viên",
                "khong muon gap nhan vien", "khong can gap nhan vien", "khong muon noi chuyen voi nhan vien" }
                .Any(term => question.Contains(term, StringComparison.Ordinal))) return null;
        }
        return For(reply.Category);
    }

    public static AssistantEscalation? For(string? category) => category switch
    {
        "PAYMENT" => new("PAYMENT", "HIGH", "Vấn đề này cần nhân viên kiểm tra giao dịch thực tế. Nếu tài khoản đã bị trừ tiền, bạn đừng thanh toán lại trước khi được xác minh. Mây sẽ giúp bạn kết nối hỗ trợ."),
        "PET_HEALTH" => new("PET_HEALTH", "HIGH", "Tình trạng sức khỏe của bé cần được người có chuyên môn kiểm tra. Nếu có dấu hiệu nghiêm trọng, hãy liên hệ ngay nhân viên đang chăm sóc hoặc cơ sở thú y, đừng chờ chat. Mây sẽ mở hỗ trợ MyPet để bạn liên hệ."),
        "COMPLAINT" => new("COMPLAINT", "HIGH", "Mây rất tiếc vì bạn chưa được hỗ trợ như mong muốn. Mây sẽ giúp bạn kết nối với nhân viên để xử lý vấn đề cụ thể."),
        "BOOKING" => new("BOOKING", "NORMAL", "Yêu cầu này cần nhân viên xác nhận trên lịch hoặc đơn thực tế. Mây sẽ giúp bạn kết nối hỗ trợ."),
        "SPECIAL_CARE" => new("SPECIAL_CARE", "NORMAL", "Mây sẽ giúp bạn kết nối với nhân viên để xác nhận yêu cầu chăm sóc riêng của bé."),
        "ACCOUNT" => new("ACCOUNT", "NORMAL", "Vấn đề tài khoản này cần nhân viên hỗ trợ xác minh. Bạn không cần gửi mật khẩu hoặc mã xác thực."),
        "GENERAL" => new("GENERAL", "NORMAL", "Mây sẽ giúp bạn kết nối với nhân viên ngay trong cuộc trò chuyện này. Nhân viên sẽ phản hồi sau khi tiếp nhận."),
        _ => null
    };
}
