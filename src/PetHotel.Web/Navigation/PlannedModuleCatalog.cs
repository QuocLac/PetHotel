using System.Globalization;
using System.Text;

namespace PetHotel.Web.Navigation;

/// <summary>A navigation destination, not an authorization grant or a completion claim.</summary>
public sealed record ModuleDestination(string FeatureId, string Title, string Description, string Group,
    string Icon, string Href, bool Available)
{
    public string? OriginalTitle { get; init; }
    public string? SearchAliases { get; init; }
    public string SearchText => $"{Title} {OriginalTitle} {Description} {Group} {FeatureId} {SearchAliases}";
}

public static class PlannedModuleCatalog
{
    public const string PlanSourceSha = "eb39a03b3ca54fd5db14fba6a51f7aed62ad873e";
    private sealed record Definition(string Id, string Title, string Description, string Group, string Icon, string[] Roles);

    // Feature IDs and boundaries come from the 38-feature roadmap. Future role
    // framing only organizes these read-only previews; signed module RBAC still
    // gates any future data access or operation.
    private static readonly Definition[] Definitions =
    [
        new("OPS-01", "Nền tảng khách sạn", "Nền tảng đã được thiết lập; khung theo dõi vận hành trên giao diện được chuẩn bị cho giai đoạn sau.", "Vận hành", "shield", ["ADMIN"]),
        new("AUTH-01", "Tài khoản của tôi", "Hồ sơ cá nhân, ảnh đại diện và thông tin tài khoản.", "Cá nhân", "user", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("ADM-01", "Tài khoản & nhân sự", "Quản lý đội ngũ, vai trò và nhật ký thay đổi được phép.", "Quản trị", "users", ["ADMIN"]),
        new("PET-01", "Hồ sơ thú cưng", "Thông tin của từng bé và người liên hệ khi cần.", "Thú cưng", "paw", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("PET-02", "Sức khỏe & thói quen", "Vaccine, sức khỏe, chế độ ăn và thuốc theo chỉ định.", "Thú cưng", "heart", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("UX-02", "Quyền riêng tư", "Chính sách dữ liệu cá nhân và lựa chọn nhận thông tin.", "Cá nhân", "shield", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("INV-01", "Phòng & vệ sinh", "Phòng vật lý, loại phòng và công việc bảo trì, vệ sinh.", "Khách sạn", "home", ["STAFF", "ADMIN"]),
        new("PUB-02", "Không gian lưu trú", "Khám phá loại phòng, tiện nghi và đối tượng phù hợp.", "Khách sạn", "home", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("PUB-01", "Dịch vụ & chính sách", "Thông tin dịch vụ, giờ đón trả và chính sách của khách sạn.", "Khách sạn", "info", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("PUB-03", "Bảng giá lưu trú", "Giá theo cân nặng, ngày lưu trú và các khoản phụ thu.", "Khách sạn", "grid", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("PUB-04", "Đường đến MyPet", "Địa chỉ, hướng dẫn di chuyển và các kênh liên hệ.", "Khách sạn", "phone", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("INV-02", "Tìm chỗ cho bé", "Kiểm tra chỗ phù hợp theo ngày, loài và cân nặng.", "Kỳ lưu trú", "home", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("SEARCH-01", "Khám phá phòng phù hợp", "Lọc phòng theo nhu cầu và so sánh những lựa chọn hợp lệ.", "Kỳ lưu trú", "search", ["CUSTOMER", "ADMIN"]),
        new("BOOK-01", "Đặt kỳ lưu trú", "Chuẩn bị yêu cầu lưu trú cho một hoặc nhiều bé.", "Kỳ lưu trú", "history", ["CUSTOMER", "ADMIN"]),
        new("BOOK-02", "Điều phối đặt phòng", "Xét duyệt yêu cầu và phân chỗ theo sức chứa thực tế.", "Kỳ lưu trú", "grid", ["STAFF", "ADMIN"]),
        new("BOOK-03", "Lịch sử lưu trú", "Theo dõi trạng thái đặt phòng và chi tiết chi phí của kỳ lưu trú.", "Kỳ lưu trú", "history", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("BOOK-04", "Thay đổi lịch lưu trú", "Yêu cầu đổi, hủy lịch và chính sách hoàn cọc liên quan.", "Kỳ lưu trú", "history", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("BOOK-05", "Dịch vụ thêm cho bé", "Chọn dịch vụ tắm, làm đẹp hoặc bữa ăn thêm trong kỳ lưu trú.", "Kỳ lưu trú", "heart", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("BOOK-06", "Lịch đưa đón", "Giờ giao, đón bé, ghi chú và phụ thu theo chính sách.", "Kỳ lưu trú", "history", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("CARE-01", "Đón bé vào khách sạn", "Xác minh sức khỏe, vaccine và vật dụng khi nhận bé.", "Chăm sóc", "check", ["STAFF", "ADMIN"]),
        new("CARE-02", "Nhật ký chăm sóc", "Theo dõi bữa ăn, vận động, vệ sinh và thuốc theo chỉ định.", "Chăm sóc", "heart", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("CARE-04", "Sự cố sức khỏe", "Ghi nhận, liên lạc và theo dõi cách xử lý sự cố của bé.", "Chăm sóc", "shield", ["STAFF", "ADMIN"]),
        new("CARE-05", "Đón bé về nhà", "Hoàn tất bàn giao, phụ thu và quyết toán kỳ lưu trú.", "Chăm sóc", "home", ["STAFF", "ADMIN"]),
        new("SEARCH-02", "Tra cứu công việc", "Tìm và ưu tiên những hồ sơ trong phạm vi công việc được giao.", "Chăm sóc", "search", ["STAFF", "ADMIN"]),
        new("PET-03", "Ảnh & giấy tờ của bé", "Ảnh thú cưng và chứng từ tiêm phòng trong khu vực được bảo vệ.", "Thú cưng", "image", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("CARE-03", "Khoảnh khắc của bé", "Ảnh được chia sẻ trong kỳ lưu trú cho chủ nuôi.", "Chăm sóc", "image", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("NOTI-02", "Thông báo", "Cập nhật đặt phòng, chăm sóc và những việc cần chú ý.", "Kết nối", "info", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("NOTI-01", "Thông tin qua email", "Xác nhận, thay đổi và nhắc lịch theo lựa chọn nhận tin.", "Kết nối", "info", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("AUTH-02", "Đăng nhập Google", "Lối đăng nhập Google dành cho tài khoản khách hàng theo chính sách.", "Cá nhân", "user", ["CUSTOMER", "ADMIN"]),
        new("NOTI-03", "Hỗ trợ từ MyPet", "Kết nối nhân viên qua yêu cầu hỗ trợ, điện thoại hoặc Zalo.", "Kết nối", "phone", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("CHAT-01", "Hỏi MyPet", "Tra cứu câu hỏi thường gặp từ chính sách đã được duyệt.", "Kết nối", "info", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("PAY-01", "Thanh toán lưu trú", "Theo dõi tiền cọc, khoản đã thu và số dư của booking.", "Thanh toán", "check", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("PAY-02", "Thanh toán trực tuyến", "Kết nối cổng thanh toán khi môi trường và tài khoản hợp lệ.", "Thanh toán", "shield", ["CUSTOMER", "ADMIN"]),
        new("PAY-03", "Đối soát & hoàn tiền", "Xác minh thanh toán, hoàn tiền và đối soát được kiểm soát.", "Thanh toán", "history", ["ADMIN"]),
        new("PROMO-01", "Ưu đãi lưu trú", "Mã ưu đãi và chính sách giá cho kỳ nghỉ của bé.", "Khách sạn", "heart", ["CUSTOMER", "ADMIN"]),
        new("REV-01", "Chia sẻ sau kỳ nghỉ", "Đánh giá sau lưu trú và quy trình kiểm duyệt phản hồi.", "Kết nối", "heart", ["CUSTOMER", "STAFF", "ADMIN"]),
        new("ADM-02", "Hiệu quả khách sạn", "Tổng quan đặt phòng, công suất, tiền đã thu và còn phải thu.", "Quản trị", "grid", ["ADMIN"]),
        new("UX-01", "Trải nghiệm dễ tiếp cận", "Mẫu giao diện thống nhất trên điện thoại, bàn phím và các trạng thái dữ liệu.", "Vận hành", "grid", ["ADMIN"])
    ];

    public static IReadOnlyList<string> FeatureIds => Definitions.Select(d => d.Id).ToArray();

    // The public explorer is deliberately separate from role workspaces. It
    // exposes only public entry points and the four published-site previews.
    public static IReadOnlyList<ModuleDestination> PublicDestinations =>
    [
        new("", "Chào MyPet", "Khám phá một nơi nghỉ ngơi và chăm sóc dành cho bạn nhỏ của bạn.", "Khám phá", "home", "/", true),
        new("AUTH-01", "Đăng nhập", "Trở lại không gian riêng của bạn và các bé.", "Tài khoản", "user", "/Account/Login", true),
        new("AUTH-01", "Tạo tài khoản", "Bắt đầu lưu hồ sơ và chuẩn bị những điều cần thiết cho bé.", "Tài khoản", "plus", "/Account/Register", true),
        new ModuleDestination("PUB-02", "Đặt kỳ lưu trú", "Xem ảnh các loại phòng và kiểm tra chỗ trống theo ngày.", "Khám phá", "home", "/Stay/Search", true)
        { SearchAliases = "Không gian lưu trú, tìm phòng, đặt phòng, gửi bé" },
        new("", "Spa & Grooming", "Tắm, cắt tỉa và chăm sóc lông. Đặt riêng hoặc kết hợp kỳ lưu trú.", "Dịch vụ", "paw", "/Grooming", true),
        ..Definitions.Where(d => d.Id is "PUB-01" or "PUB-03" or "PUB-04")
            .Select(d => new ModuleDestination(d.Id, d.Title, d.Description, d.Group, d.Icon,
                d.Id switch { "PUB-02" => "/Rooms", "PUB-03" => "/Pricing", "PUB-01" => "/About", "PUB-04" => "/Contact", _ => "/Explore/Modules/"+d.Id }, true))
    ];

    public static IReadOnlyList<ModuleDestination> ForRole(string role)
    {
        if (role is not ("CUSTOMER" or "STAFF" or "ADMIN")) return [];
        return Definitions.Where(d => d.Roles.Contains(role)).Select(d =>
        {
            var live = LiveRoute(d.Id, role);
            var title=role=="STAFF"&&d.Id=="BOOK-02"?"Ca lưu trú được giao":role=="ADMIN"?d.Id switch{"INV-01"=>"Tổng quan phòng","PUB-02"=>"Loại phòng","PUB-03"=>"Giá & phụ thu","BOOK-01"=>"Xem chỗ trống",_=>d.Title}:d.Title;
            if (d.Id == "PAY-01" && role == "ADMIN") title = "Chuyển khoản lưu trú";
            return new ModuleDestination(d.Id, title, d.Description, d.Group, d.Icon,
                live ?? "/Workspace/Modules/" + d.Id, live is not null)
            {
                OriginalTitle = title == d.Title ? null : d.Title
            };
        }).ToArray();
    }

    public static IEnumerable<IGrouping<string, ModuleDestination>> LiveDestinations(string role) =>
        ForRole(role).Where(item => item.Available)
            .GroupBy(item => item.Href, StringComparer.OrdinalIgnoreCase);

    public static ModuleDestination DisplayDestination(IGrouping<string, ModuleDestination> destinations)
    {
        var primary = destinations.OrderByDescending(item => item.FeatureId is "BOOK-01" or "BOOK-02").First();
        return primary with
        {
            SearchAliases = string.Join(" ", destinations.Where(item => item != primary).Select(item => item.SearchText))
        };
    }

    public static string Fold(string value)
    {
        var text = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                text.Append(c is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(c));
        return text.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string? LiveRoute(string id, string role) => id switch
    {
        "PUB-01" => "/About",
        "INV-02" => "/Stay/Search",
        "SEARCH-01" => "/Stay/Search",
        "BOOK-01" when role == "CUSTOMER" => "/Stay/Search",
        "BOOK-01" when role == "ADMIN" => "/Stay/Search",
        "BOOK-02" when role == "ADMIN" => "/Admin/Bookings",
        "BOOK-02" when role == "STAFF" => "/Staff/Bookings",
        "BOOK-03" when role == "CUSTOMER" => "/Customer/Bookings",
        "BOOK-03" when role == "STAFF" => "/Staff/Bookings",
        "BOOK-03" when role == "ADMIN" => "/Admin/Bookings",
        "BOOK-04" when role == "ADMIN" => "/Admin/BookingChanges",
        "BOOK-04" or "BOOK-05" or "BOOK-06" when role == "CUSTOMER" => "/Customer/Bookings",
        "BOOK-05" or "BOOK-06" when role == "ADMIN" => "/Admin/Bookings",
        "BOOK-05" or "BOOK-06" or "CARE-05" when role == "STAFF" => "/Staff/Bookings",
        "CARE-02" or "CARE-03" when role == "CUSTOMER" => "/Customer/Bookings",
        "CARE-02" or "CARE-03" when role == "STAFF" => "/Staff/Bookings",
        "CARE-02" or "CARE-03" when role == "ADMIN" => "/Admin/Bookings",
        "CARE-04" when role == "STAFF" => "/Staff/Work?filter=incident",
        "CARE-04" when role == "ADMIN" => "/Admin/Work?filter=incident",
        "SEARCH-02" when role == "STAFF" => "/Staff/Work",
        "SEARCH-02" when role == "ADMIN" => "/Admin/Work",
        "NOTI-02" when role == "CUSTOMER" => "/Customer/Notifications",
        "NOTI-02" when role == "STAFF" => "/Staff/Notifications",
        "NOTI-02" when role == "ADMIN" => "/Admin/Notifications",
        "PAY-01" or "PAY-02" or "PAY-03" when role == "ADMIN" => "/Admin/Finance",
        "PAY-01" when role == "STAFF" => "/Staff/Bookings",
        "PAY-01" when role == "CUSTOMER" => "/Customer/Bookings",
        "PUB-04" => "/Contact",
        "NOTI-03" when role=="ADMIN" => "/Admin/Support",
        "NOTI-03" when role=="STAFF" => "/Staff/Support",
        "NOTI-03" when role=="CUSTOMER" => "/Customer/Support",
        "INV-01" when role=="ADMIN" => "/Admin/Inventory",
        "INV-01" when role=="STAFF" => "/Staff/Rooms",
        "PUB-02" when role=="ADMIN" => "/Admin/Inventory/Types",
        "PUB-02" when role=="CUSTOMER" => "/Stay/Search",
        "PUB-02" => "/Rooms",
        "PUB-03" when role=="ADMIN" => "/Admin/Pricing",
        "PUB-03" => "/Pricing",
        "AUTH-01" => "/Account/Profile",
        "ADM-01" when role == "ADMIN" => "/Admin/Users",
        "PET-02" or "PET-03" when role == "CUSTOMER" => "/Customer/Pets",
        "PET-02" or "PET-03" or "CARE-01" when role == "STAFF" => "/Staff/Bookings",
        "PET-02" or "PET-03" or "CARE-01" when role == "ADMIN" => "/Admin/Bookings",
        "PET-01" when role == "ADMIN" => "/Admin/Pets",
        "PET-01" when role == "STAFF" => "/Staff/Pets/Assigned",
        "PET-01" => "/Customer/Pets",
        _ => null
    };
}
