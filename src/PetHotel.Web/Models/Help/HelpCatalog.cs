using System.Globalization;
using System.Text;
using PetHotel.Infrastructure.Application.PublicInformation;

namespace PetHotel.Web.Models.Help;

public sealed record HelpArticle(string Id, string Category, string Question, string Answer,
    string[] Steps, string Link, string LinkText);
public sealed record HelpScreen(string Query, IReadOnlyList<HelpArticle> Articles,
    IReadOnlyList<PublicPolicy> ApprovedFaq, bool FaqUnavailable);

/// <summary>Usage guidance only. Prices, eligibility, cancellation and payment
/// commitments remain in the approved policies and current checkout.</summary>
public static class HelpCatalog
{
    public static readonly IReadOnlyList<HelpArticle> Articles =
    [
        new("account", "Tài khoản & hồ sơ", "Tạo tài khoản và đăng nhập như thế nào?",
            "Bạn có thể quản lý lịch hẹn và hồ sơ thú cưng trong cùng một tài khoản MyPet.",
            ["Mở Đăng ký và nhập thông tin theo biểu mẫu.", "Kiểm tra email để xác thực tài khoản nếu được yêu cầu.", "Đăng nhập; nếu Google được cung cấp, bạn có thể chọn cách đăng nhập đó."],
            "/Account/Register", "Tạo tài khoản"),
        new("pets", "Tài khoản & hồ sơ", "Thêm nhiều thú cưng và cập nhật hồ sơ ở đâu?",
            "Mỗi thú cưng có hồ sơ riêng. Cập nhật thông tin giúp MyPet chuẩn bị việc chăm sóc phù hợp.",
            ["Đăng nhập và vào Thú cưng của tôi.", "Chọn Thêm thú cưng, nhập tên, loài, giới tính và cân nặng.", "Bổ sung người liên hệ, thông tin tiêm phòng, thói quen ăn uống và lưu ý chăm sóc trong hồ sơ của từng bé."],
            "/Customer/Pets", "Quản lý thú cưng"),
        new("stay", "Đặt dịch vụ", "Đặt phòng theo giờ hoặc qua đêm như thế nào?",
            "Chọn thời gian gửi và đón bé để xem phòng phù hợp và chi phí trước khi xác nhận.",
            ["Mở Đặt kỳ lưu trú, nhập thời gian gửi, thời gian đón và thông tin cân nặng theo hướng dẫn.", "Chọn loại phòng, thú cưng và dịch vụ bổ sung nếu có.", "Kiểm tra tổng chi phí, tiền cọc và điều kiện áp dụng trước khi gửi yêu cầu.", "Theo dõi xác nhận và hướng dẫn tiếp nhận trong chi tiết đơn. Gửi yêu cầu chưa phải xác nhận giữ chỗ."],
            "/Stay/Search", "Tìm phòng & đặt lịch"),
        new("spa", "Đặt dịch vụ", "Đặt lịch Spa & Grooming ở đâu?",
            "Xem các dịch vụ được công bố, chọn dịch vụ phù hợp và thời gian còn trống.",
            ["Xem danh mục Spa, chọn bé cần chăm sóc.", "Chọn dịch vụ và giờ hẹn theo các bước trên trang đặt lịch.", "Đọc báo giá, xác nhận yêu cầu và theo dõi trạng thái trong Lịch Spa của tôi."],
            "/Grooming", "Khám phá Spa"),
        new("prepare", "Chuẩn bị & chăm sóc", "Cần chuẩn bị gì trước khi đưa thú cưng đến?",
            "Chuẩn bị hồ sơ, giấy tờ tiêm phòng và thông tin chăm sóc để nhân viên kiểm tra điều kiện tiếp nhận.",
            ["Mở hồ sơ của bé, kiểm tra cân nặng và thông tin tiêm phòng.", "Ghi rõ chế độ ăn, dị ứng, thuốc đang sử dụng và lưu ý chăm sóc.", "Trao đổi trước với MyPet nếu bé có nhu cầu đặc biệt. Không gửi giấy tờ hoặc hồ sơ sức khỏe chi tiết qua form liên hệ."],
            "/Policies", "Xem điều kiện tiếp nhận"),
        new("sharing", "Chuẩn bị & chăm sóc", "Hai thú cưng của tôi có được ở chung phòng không?",
            "Việc ở chung cần được MyPet đánh giá dựa trên loài, khả năng hòa hợp, cân nặng và sức chứa phòng. Cùng chủ không tự động đủ điều kiện ở chung.",
            ["Cập nhật hồ sơ của cả hai bé.", "Kiểm tra điều kiện loại phòng và lựa chọn thú cưng trong luồng đặt lịch.", "Trao đổi với nhân viên nếu cần xác định phương án chăm sóc phù hợp."],
            "/Rooms", "Xem loại phòng"),
        new("care", "Chuẩn bị & chăm sóc", "Theo dõi thú cưng trong thời gian lưu trú thế nào?",
            "Bạn có thể theo dõi trạng thái dịch vụ và các cập nhật chăm sóc được phép chia sẻ.",
            ["Mở Không gian khách hàng để xem ca đang diễn ra.", "Chọn đơn lưu trú hoặc lịch Spa của bé để xem chi tiết.", "Mở nhật ký chăm sóc hoặc thông báo mới; nếu cần hỏi thêm, sử dụng hỗ trợ MyPet."],
            "/Home/Customer", "Không gian khách hàng"),
        new("payment", "Thanh toán & thay đổi lịch", "Thanh toán tiền cọc, chi phí còn lại và xem hóa đơn ở đâu?",
            "Kiểm tra số tiền và các phương thức hiện có trong chi tiết dịch vụ. Không thanh toán ngoài luồng đã được MyPet xác nhận.",
            ["Mở đơn lưu trú hoặc lịch Spa tương ứng.", "Kiểm tra khoản cần thanh toán và trạng thái giao dịch; chọn phương thức được cung cấp.", "Chờ xác nhận đối soát nếu cần. Nếu chưa rõ kết quả, kiểm tra trạng thái trước khi thanh toán lại.", "Xem hóa đơn hoặc chứng từ trong chi tiết dịch vụ khi đã được phát hành."],
            "/Customer/Bookings", "Quản lý đơn lưu trú"),
        new("change", "Thanh toán & thay đổi lịch", "Đổi lịch, hủy hoặc yêu cầu hoàn tiền như thế nào?",
            "Các thao tác khả dụng phụ thuộc vào trạng thái đơn và điều kiện đã áp dụng khi đặt.",
            ["Mở chi tiết đơn hoặc lịch Spa.", "Chọn thao tác đổi lịch hoặc hủy nếu được cung cấp; xem chi phí và điều kiện trước khi xác nhận.", "Theo dõi kết quả xử lý và khoản hoàn nếu phát sinh. Nếu không có nút phù hợp, liên hệ MyPet."],
            "/Customer/Bookings", "Xem đơn của tôi"),
        new("review", "Đánh giá & hỗ trợ", "Tôi có thể đánh giá dịch vụ khi nào?",
            "Sau khi dịch vụ hoàn thành và đáp ứng điều kiện đánh giá, bạn có thể chia sẻ trải nghiệm trong mục Đánh giá của tôi.",
            ["Mở Đánh giá của tôi hoặc thông báo mời đánh giá.", "Chọn dịch vụ đủ điều kiện, chấm sao và viết nhận xét; có thể đính kèm ảnh phù hợp.", "Kiểm tra nội dung trước khi gửi. Đánh giá hợp lệ được công khai theo cơ chế hậu kiểm; tránh đưa thông tin cá nhân vào nội dung."],
            "/Customer/Reviews", "Đánh giá của tôi"),
        new("support", "Đánh giá & hỗ trợ", "Làm sao để nói chuyện với nhân viên MyPet?",
            "Mây hỗ trợ giải đáp và chỉ đường. Khi cần trao đổi với nhân viên, bạn có thể chuyển sang hỗ trợ ngay trong khung Mây.",
            ["Mở Hỏi Mây và chọn Trò chuyện với nhân viên hoặc nhập yêu cầu gặp nhân viên.", "Đăng nhập để chọn hội thoại đang mở hoặc gửi yêu cầu mới. Bạn có thể gửi form liên hệ nếu chưa có tài khoản.", "Theo dõi phản hồi trong hội thoại. Chỉ chuyển nội dung hỏi đáp với Mây nếu bạn đồng ý."],
            "/Contact", "Liên hệ MyPet"),
        new("security", "Tài khoản & hồ sơ", "Quên mật khẩu hoặc muốn thay đổi thông tin tài khoản?",
            "Sử dụng chức năng khôi phục chính thức. MyPet không cần bạn gửi mật khẩu qua chat hay form hỗ trợ.",
            ["Chọn Quên mật khẩu và làm theo hướng dẫn qua email.", "Sau khi đăng nhập, mở Hồ sơ cá nhân để cập nhật thông tin được phép chỉnh sửa.", "Nếu không thể xác thực hoặc mất quyền truy cập email, liên hệ MyPet qua kênh hỗ trợ."],
            "/Account/ForgotPassword", "Khôi phục tài khoản")
    ];

    public static bool Matches(string query, params string[] fields)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var needle = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var haystack = Normalize(string.Join(" ", fields));
        return needle.All(token => haystack.Contains(token, StringComparison.Ordinal));
    }

    private static string Normalize(string value) => string.Concat(value.ToLowerInvariant().Replace('đ','d')
        .Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) is not UnicodeCategory.NonSpacingMark)
        .Select(c => char.IsLetterOrDigit(c) ? c : ' '));
}
