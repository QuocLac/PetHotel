using System.Security.Claims;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Navigation;

public sealed record WorkspaceLink(string Label, string Href, string Icon, string Description,
    bool Exact = false, IReadOnlyList<string>? AlsoActive = null);
public sealed record WorkspaceSection(string Key, string Label, string Icon, IReadOnlyList<WorkspaceLink> Links);

public static class WorkspaceNavigation
{
    public static string Role(ClaimsPrincipal user)
    {
        var roles = user.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray();
        return roles.Length == 1 && roles[0] is "ADMIN" or "STAFF" or "CUSTOMER" ? roles[0] : "";
    }

    public static string Label(string role) => role switch
    {
        "ADMIN" => "Quản trị",
        "STAFF" => "Nhân viên",
        "PUBLIC" => "Khám phá",
        _ => "Khách hàng"
    };

    public static IReadOnlyList<WorkspaceLink> Links(string role) =>
        Sections(role).SelectMany(section => section.Links).ToArray();

    public static IReadOnlyList<WorkspaceSection> Sections(string role) => role switch
    {
        "CUSTOMER" =>
        [
            Overview("Customer", "Xem các bé và những việc cần lưu ý."),
            new("stay", "Gửi bé lưu trú", "home",
            [
                new("Tìm phòng & đặt lịch", "/Stay/Search", "home", "Tìm phòng phù hợp theo ngày và gửi yêu cầu đặt chỗ.",
                    AlsoActive: ["/Rooms", "/Customer/Bookings/New", "/Customer/Bookings/Quote", "/Customer/Bookings/Edit"]),
                new("Đơn lưu trú của tôi", "/Customer/Bookings", "history", "Theo dõi bé, xem và thanh toán chi phí, yêu cầu đổi hoặc hủy lịch."),
                new("Ưu đãi của tôi", "/Customer/Offers", "grid", "Khám phá ưu đãi công khai và theo dõi các lượt đã giữ hoặc đã sử dụng.")
            ]),
            new("grooming", "Spa & chăm sóc lông", "paw",
            [
                new("Đặt lịch Spa", "/Customer/Grooming/New", "paw", "Xem báo giá và chọn giờ chăm sóc.", Exact: true, AlsoActive: ["/Customer/Grooming/Quote"]),
                new("Lịch Spa của tôi", "/Customer/Grooming", "history", "Theo dõi lịch hẹn, ảnh, dịch vụ và thanh toán.")
            ]),
            new("pets", "Thú cưng", "paw",
            [
                new("Thú cưng của tôi", "/Customer/Pets", "paw", "Xem, thêm hoặc cập nhật hồ sơ và nhật ký của từng bé."),
                new("Người liên hệ", "/Customer/Contacts", "phone", "Quản lý người liên hệ và số điện thoại khi cần.")
            ]),
            Connection("Customer", "Gửi lời nhắn và theo dõi phản hồi của MyPet."),
            new("hotel", "Thông tin MyPet", "info",
            [
                new("Dịch vụ & chính sách", "/About", "info", "Xem dịch vụ chăm sóc và điều kiện lưu trú.",
                    AlsoActive: ["/Policies"]),
                new("Bảng giá lưu trú", "/Pricing", "grid", "Xem giá tham khảo và các khoản phụ thu."),
                new("Liên hệ & chỉ đường", "/Contact", "phone", "Xem địa chỉ và cách liên lạc với MyPet."),
                new("Trợ lý MyPet", "/Assistant", "info", "Hỏi về dịch vụ, giá công bố và cách đặt lịch.")
            ])
        ],
        "STAFF" =>
        [
            Overview("Staff", "Xem tình hình ca làm và công việc được giao."),
            new("work", "Công việc trong ngày", "history",
            [
                new("Việc cần xử lý", "/Staff/Work", "check", "Lọc ca sắp nhận, sắp trả, thiếu nhật ký hoặc có sự cố."),
                new("Ca lưu trú được giao", "/Staff/Bookings", "home", "Tiếp nhận, chăm sóc, quyết toán và bàn giao trong từng ca."),
                new("Lịch Spa được giao", "/Staff/Grooming", "paw", "Xem lịch cá nhân, nhận bé và ghi kết quả Grooming."),
                new("Hồ sơ thú cưng được giao", "/Staff/Pets/Assigned", "paw", "Tra cứu thông tin của từng bé và người liên hệ.",
                    AlsoActive: ["/Staff/Pets"])
            ]),
            new("hotel", "Vận hành phòng", "home",
            [
                new("Phòng & khu vực", "/Staff/Rooms", "home", "Kiểm tra trạng thái phòng và lịch bảo trì.")
            ]),
            Connection("Staff", "Xử lý những yêu cầu được phân công.")
        ],
        "ADMIN" =>
        [
            Overview("Admin", "Xem tình hình đặt chỗ và vận hành khách sạn."),
            new("stay", "Đặt chỗ & lưu trú", "history",
            [
                new("Điều phối lưu trú", "/Admin/Bookings", "history", "Duyệt đơn, xếp phòng, phân công và xem chi phí hoặc phiếu hoàn theo đơn."),
                new("Yêu cầu thay đổi đặt chỗ", "/Admin/BookingChanges", "check", "Duyệt yêu cầu đổi lịch, hủy hoặc bổ sung dịch vụ."),
                new("Xem chỗ trống", "/Stay/Search", "search", "Kiểm tra phòng còn trống theo ngày và nhu cầu của bé.")
            ]),
            new("grooming", "Điều phối Spa", "paw",
            [
                new("Lịch hẹn & phân công", "/Admin/Grooming", "history", "Duyệt yêu cầu, xếp lịch Spa riêng hoặc trong kỳ lưu trú."),
                new("Danh mục & ca làm", "/Admin/Grooming/Settings", "grid", "Thiết lập gói, giá, năng lực groomer và ca làm.", Exact: true)
            ]),
            new("care", "Chăm sóc", "paw",
            [
                new("Ưu tiên chăm sóc lưu trú", "/Admin/Work", "check", "Ưu tiên sự cố và kiểm tra các ca sắp nhận hoặc trả."),
                new("Hồ sơ thú cưng", "/Admin/Pets", "paw", "Tra cứu hồ sơ và hỗ trợ chủ nuôi.")
            ]),
            new("business", "Quản trị kinh doanh", "grid",
            [
                new("Sổ chi phí", "/Admin/OperatingCosts", "history", "Theo dõi chi phí phát sinh, chi trả và chốt tháng."),
                new("Kết quả kinh doanh", "/Admin/OperatingResults", "activity", "Đối chiếu doanh thu, chi phí và lợi nhuận.")
            ]),
            new("finance", "Thanh toán & hoàn tiền", "check",
            [
                new("Quản lý thanh toán", "/Admin/Finance", "shield", "Tra cứu khoản thu, hoàn tiền và các giao dịch cần đối soát của lưu trú và Spa.",
                    AlsoActive: ["/Admin/OnlinePayments", "/Admin/Payments", "/Admin/Grooming/Transfers"])
            ]),
            new("hotel", "Phòng & bảng giá", "home",
            [
                new("Tổng quan phòng", "/Admin/Inventory", "home", "Xem tình hình phòng và việc cần xử lý.", Exact: true),
                new("Loại phòng", "/Admin/Inventory/Types", "grid", "Quản lý thông tin, ảnh, tiện nghi và công bố.",
                    AlsoActive: ["/Admin/Inventory/Amenities", "/Rooms"]),
                new("Phòng & bảo trì", "/Admin/Inventory/Rooms", "home", "Quản lý phòng vật lý và lịch bảo trì.",
                    AlsoActive: ["/Admin/Inventory/Maintenance"]),
                new("Giá & phụ thu", "/Admin/Pricing", "check", "Điều chỉnh giá theo loại phòng và lịch phụ thu.",
                    AlsoActive: ["/Pricing"]),
                new("Biểu giá và chương trình", "/Admin/BusinessPricing", "grid", "Lên lịch biểu giá và chương trình điều chỉnh.", Exact: true),
                new("Voucher & ưu đãi", "/Admin/BusinessPricing/Promotions", "check", "Công bố mã ưu đãi và thiết lập tự động áp dụng.")
            ]),
            Connection("Admin", "Tiếp nhận và điều phối yêu cầu hỗ trợ."),
            new("people", "Quản trị", "users",
            [
                new("Tài khoản & nhân sự", "/Admin/Users", "users", "Quản lý tài khoản và cấp tài khoản cho nhân viên."),
                new("Nhật ký hoạt động", "/Admin/AuditLogs", "history", "Đối chiếu thay đổi đã ghi nhận.")
            ])
        ],
        _ => []
    };

    public static IEnumerable<ModuleDestination> SearchDestinations(string role)
    {
        var catalog = PlannedModuleCatalog.LiveDestinations(role)
            .ToDictionary(group => group.Key, PlannedModuleCatalog.DisplayDestination, StringComparer.OrdinalIgnoreCase);
        foreach (var section in Sections(role))
        {
            foreach (var link in section.Links)
            {
                catalog.Remove(link.Href, out var destination);
                yield return new ModuleDestination(destination?.FeatureId ?? "", link.Label, link.Description, section.Label, link.Icon, link.Href, true)
                {
                    SearchAliases = destination?.SearchText
                };
            }
        }
        foreach (var destination in catalog.Values)
            yield return destination;
    }

    public static bool Active(WorkspaceLink link, string path)
    {
        bool At(string route) => path.Equals(route, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(route + "/", StringComparison.OrdinalIgnoreCase);
        if (link.Href == "/Customer/Bookings" &&
            (At("/Customer/Bookings/New") || At("/Customer/Bookings/Quote") || At("/Customer/Bookings/Edit"))) return false;
        if (link.Href == "/Customer/Grooming" &&
            (At("/Customer/Grooming/New") || At("/Customer/Grooming/Quote"))) return false;
        if (link.Href == "/Admin/Grooming" &&
            (At("/Admin/Grooming/Settings") || At("/Admin/Grooming/Transfers"))) return false;
        return link.AlsoActive?.Any(At) == true ||
            (link.Exact ? path.Equals(link.Href, StringComparison.OrdinalIgnoreCase) : At(link.Href));
    }

    private static WorkspaceSection Overview(string area, string description) =>
        new("overview", "Tổng quan", "grid", area == "Admin"
            ? [new("Tổng quan", "/Home/Admin", "grid", description),
               new("Báo cáo chi tiết", "/Admin/Analytics", "grid", "Phân tích tài chính, công suất và chất lượng dịch vụ.")]
            : [new("Tổng quan", $"/Home/{area}", "grid", description)]);

    private static WorkspaceSection Connection(string area, string supportDescription) =>
        new("connection", "Thông báo & hỗ trợ", "phone",
        [
            new("Thông báo", $"/{area}/Notifications", "info", "Xem cập nhật và những việc cần chú ý."),
            new("Yêu cầu hỗ trợ", $"/{area}/Support", "phone", supportDescription),
            new(area == "Customer" ? "Đánh giá của tôi" : "Đánh giá khách hàng", $"/{area}/Reviews", "check", "Đánh giá xác thực, phản hồi và quản lý trải nghiệm khách hàng.")
        ]);

    public static WorkspaceActor Actor(ClaimsPrincipal user, string correlation) =>
        new(Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty,
            user.FindFirstValue(SessionSecurity.Stamp) ?? "", Role(user), correlation);
}
