using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Assistant;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Persistence.Grooming;

namespace PetHotel.Infrastructure.Persistence.Assistant;

public sealed class MyPetAssistant(IAssistantReplyGenerator generator, IPublicInformationReader information,
    SqlGroomingCatalog grooming, IPublicRoomCatalogReader rooms, ILogger<MyPetAssistant>? logger = null)
{
    private static readonly PublicAnswer Support = new("Hỗ trợ MyPet",
        "MyPet có thể kiểm tra lịch, điều kiện hoặc chi phí cụ thể khi bạn liên hệ trực tiếp.", "/Contact");
    private static readonly PublicAnswer OutsideScope = new("Xem dịch vụ MyPet",
        "Mây có thể tư vấn về khách sạn thú cưng, Spa, chi phí và cách dùng tài khoản MyPet. Bạn đang cần giúp việc gì?",
        "/About");
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly PublicAnswer Register = new("Tạo tài khoản MyPet",
        "Chọn Đăng ký, điền thông tin tài khoản rồi kiểm tra email để xác thực. Bạn cũng có thể chọn đăng ký với Google nếu nút đó xuất hiện.", "/Account/Register");
    private static readonly PublicAnswer PetProfile = new("Thêm hồ sơ thú cưng",
        "Sau khi đăng nhập, vào Thú cưng của tôi và chọn Thêm bé. Điền tên, loài và cân nặng của bé rồi lưu.", "/Customer/Pets/New");
    private static readonly PublicAnswer Stay = new("Đặt kỳ lưu trú",
        "Nhập ngày giờ gửi và đón bé cùng cân nặng, rồi chọn phòng. Xem lại chi phí và gửi yêu cầu để MyPet xác nhận.", "/Stay/Search");
    private static readonly PublicAnswer StayHours = new("Cách tính tiền lưu trú",
        "Dưới 24 giờ tính theo giá giờ, tối đa bằng một ngày. Từ 24 giờ, chia giá ngày cho 24 rồi tính theo thời lượng thực tế. Ví dụ ở 46 giờ với giá 200.000 đồng mỗi ngày thì tiền phòng là 383.333 đồng.", "/Stay/Search");
    private static readonly PublicAnswer Spa = new("Đặt lịch Spa",
        "Chọn bé và dịch vụ tắm, sấy hoặc cắt tỉa. Bạn sẽ xem báo giá và chọn giờ còn trống trước khi gửi yêu cầu.", "/Customer/Grooming/New");
    private static readonly PublicAnswer Introduction = new("Gặp Mây",
        "Mình là Mây, trợ lý tư vấn của MyPet. Mình có thể giúp bạn chọn dịch vụ cho bé, chuẩn bị trước khi đến, hoặc tìm đúng chỗ để quản lý lịch và thanh toán.", "");
    private static readonly PublicAnswer Advice = new("Chọn dịch vụ cho bé",
        "Nếu bạn cần gửi bé để MyPet trông và chăm sóc trong một khoảng thời gian, hãy chọn Lưu trú. Nếu bé chỉ cần tắm hoặc cắt tỉa, hãy đặt lịch Spa. Bạn cũng có thể xem dịch vụ thêm trong bước báo giá lưu trú.", "/About");
    private static readonly PublicAnswer StayWithSpa = new("Tìm phòng và xem Spa đi kèm",
        "Bạn có thể gửi bé trong ngày và chọn thêm dịch vụ tắm nếu có trong báo giá lưu trú. Hãy nhập giờ gửi và giờ đón bạn muốn để xem phòng phù hợp, rồi chọn dịch vụ cho bé khi xem chi phí. MyPet sẽ xác nhận lịch trước khi bạn đưa bé đến.", "/Stay/Search");
    private static readonly PublicAnswer Prepare = new("Chuẩn bị trước khi đưa bé đến",
        "Bạn nên cập nhật hồ sơ của bé và báo trước cho MyPet về dị ứng, khẩu phần hoặc nhu cầu chăm sóc riêng. Bạn có thể xem điều kiện tiếp nhận và giấy tờ áp dụng trong chính sách của MyPet.", "/Policies");
    private static readonly PublicAnswer StayBooking = new("Quản lý kỳ lưu trú",
        "Mở Kỳ lưu trú của tôi và chọn đơn của bé để xem trạng thái, gửi yêu cầu đổi lịch hoặc hủy nếu đơn còn cho phép. Chi phí và thanh toán nằm trong chi tiết đơn.", "/Customer/Bookings");
    private static readonly PublicAnswer SpaBooking = new("Quản lý lịch Spa",
        "Mở Lịch Spa của tôi và chọn lịch của bé. Trong chi tiết lịch, bạn sẽ thấy trạng thái và các thao tác đổi hoặc hủy hiện có.", "/Customer/Grooming");

    public Task<PublicAnswer[]> Ask(string text, CancellationToken ct, AssistantPage page = AssistantPage.General) =>
        Ask(new(text, page, AssistantScope.Classify(text, page), AssistantTopic.OutsideScope), ct);

    public async Task<PublicAnswer[]> Ask(AssistantRequest request, CancellationToken ct) =>
        (await AskDecision(request, ct)).Answers;

    public async Task<AssistantDecision> AskDecision(AssistantRequest request, CancellationToken ct)
    {
        if (AssistantEscalation.Required(request) is { } required)
            return Escalate(required);
        if (request.Topic == AssistantTopic.Greeting)
            return new([new("", "Chào bạn! Mây đây. Hôm nay mình giúp gì cho bạn và bé?", "")]);
        if (request.Topic == AssistantTopic.Thanks)
            return new([new("", "Có gì cần thêm, bạn cứ nhắn Mây nhé!", "")]);
        PublicAnswer[] answers;
        try
        {
            answers = await Sources(request, ct);
        }
        catch (Exception ex) when (ex is SqlException or IOException or TimeoutException)
        {
            answers = request.Topic switch
            {
                AssistantTopic.Spa or AssistantTopic.SpaPrice => [Spa],
                AssistantTopic.HotelPrice => [new("Bảng giá lưu trú", "Bạn có thể kiểm tra giá công bố theo loại phòng và lịch gửi bé.", "/Pricing")],
                AssistantTopic.Preparation => [Prepare],
                _ => [Support]
            };
        }
        var fallback = answers.Length == 0 ? new[] { Support } : answers;
        var knowledge = fallback.Where(answer => answer != OutsideScope)
            .Concat([Introduction, Advice, StayWithSpa, Prepare, Stay, StayHours, Spa, StayBooking, SpaBooking, Register,
                PetProfile, Support, Payment(request.Page), NextStep(request.Page)])
            .Distinct().ToArray();
        var generated = await generator.Generate(request, knowledge, ct);
        if (generated is { Source: >= -1 } && generated.Source < knowledge.Length)
        {
            logger?.LogInformation("MyPet assistant reply source: {Source}", "Gemini");
            if (AssistantEscalation.FromModel(generated, request) is { } escalation)
                return Escalate(escalation);
            var source = generated.Source >= 0 ? knowledge[generated.Source] : null;
            return new([new(source?.Title ?? "", generated.Text, source?.Link ?? "")]);
        }
        logger?.LogInformation("MyPet assistant reply source: {Source}", "MyPet guidance");
        return new(fallback.Take(2).ToArray());
    }

    private static AssistantDecision Escalate(AssistantEscalation escalation) =>
        new([new("Kết nối với nhân viên MyPet", escalation.Reply, "/Contact")], escalation);

    private async Task<PublicAnswer[]> Sources(AssistantRequest request, CancellationToken ct)
    {
        var (intent, page) = (request.Topic, request.Page);
        if (intent == AssistantTopic.OutsideScope) return [OutsideScope];
        if (intent == AssistantTopic.Introduction) return [Introduction];
        if (intent == AssistantTopic.ServiceAdvice) return [Advice];
        if (intent == AssistantTopic.StayWithSpa) return [StayWithSpa];
        if (intent == AssistantTopic.ManageBooking)
        {
            return request.Previous == AssistantTopic.Spa || page is AssistantPage.Spa or AssistantPage.SpaBooking or
                AssistantPage.SpaQuote or AssistantPage.SpaDetails ? [SpaBooking] : [StayBooking, SpaBooking];
        }
        if (intent == AssistantTopic.Contact)
        {
            var hotel = (await information.Read(ct)).Hotel;
            if (hotel is null) return [Support];
            var details = string.Join(" ", new[]
            {
                string.IsNullOrWhiteSpace(hotel.Address) ? null : $"Địa chỉ MyPet là {hotel.Address}.",
                string.IsNullOrWhiteSpace(hotel.Hours) ? null : $"Giờ mở cửa {hotel.Hours}.",
                hotel.Phone is null ? null : $"Hotline {hotel.Phone}."
            }.Where(line => line is not null));
            return details.Length > 0 ? [new("Địa chỉ và giờ mở cửa MyPet", details, "/Contact")] : [Support];
        }
        if (intent == AssistantTopic.NextStep) return [NextStep(page)];
        if (intent == AssistantTopic.Payment) return [Payment(page)];
        if (intent == AssistantTopic.Register) return [Register];
        if (intent == AssistantTopic.PetProfile) return [PetProfile];
        if (intent == AssistantTopic.HotelHours) return [StayHours];
        if (intent == AssistantTopic.GoogleSignIn)
            return [new("Đăng nhập với Google", "Chọn Đăng nhập với Google rồi chọn tài khoản trên trang Google. Nếu đây là lần đầu, hãy hoàn tất thông tin tài khoản khi quay về MyPet.", "/Account/Login")];
        if (intent == AssistantTopic.Password)
            return [new("Đặt lại mật khẩu", "Nhập email bạn dùng cho MyPet rồi kiểm tra hộp thư, kể cả thư rác, để mở liên kết đặt lại mật khẩu.", "/Account/ForgotPassword")];
        if (intent is AssistantTopic.Spa or AssistantTopic.SpaPrice)
        {
            var offers = (await grooming.PublicOffers(ct)).Take(6).Select(s =>
            {
                var prices = s.Rates.Select(r => r.Price).Order().ToArray();
                var price = prices.Length == 0 ? "" : $" Mức giá công bố từ {prices[0].ToString("N0", Vietnamese)} đ. " +
                    "Xem báo giá theo loài, cân nặng và loại lông khi đặt lịch.";
                return new PublicAnswer(s.Name, (s.Description ?? "Xem dịch vụ Spa đang cung cấp.") + price, "/Grooming");
            });
            return [..offers, Spa];
        }
        if (intent is AssistantTopic.Preparation or AssistantTopic.Policy)
        {
            var policies = (await information.Read(ct)).Policies
                .Where(p => p.ContentType is "FAQ" or "SERVICE_POLICY")
                .OrderByDescending(p => intent == AssistantTopic.Preparation &&
                    (p.Category is "HEALTH" or "LODGING" or "BOOKING" ||
                    p.Title.Contains("tiêm", StringComparison.OrdinalIgnoreCase)))
                .Take(8).Select(p => new PublicAnswer(p.Title, p.Body[..Math.Min(p.Body.Length, 750)], "/Policies")).ToArray();
            return intent == AssistantTopic.Preparation ? [Prepare, ..policies] : policies;
        }
        return intent == AssistantTopic.HotelPrice ? await HotelPublicPrices(ct) : [Stay];
    }

    private static PublicAnswer NextStep(AssistantPage page) => page switch
    {
        AssistantPage.StaySearch => new("Chọn phòng", "Nhập ngày giờ gửi và đón bé, rồi chọn Xem phòng trống để so sánh phòng và chi phí.", ""),
        AssistantPage.StayPets => new("Chọn bé đi lưu trú", "Chọn bé phù hợp với phòng rồi bấm Xem tổng tiền. Nếu thẻ của bé báo trùng lịch, bạn có thể mở kỳ lưu trú ngay trên thẻ hoặc đổi giờ gửi và đón. Nếu chưa có hồ sơ, chọn Thêm bé.", ""),
        AssistantPage.StayQuote => new("Kiểm tra trước khi gửi", "Xem ngày, dịch vụ, tổng phí và tiền cọc. Nếu đồng ý, gửi yêu cầu và theo dõi kết quả trong chi tiết kỳ lưu trú.", ""),
        AssistantPage.StayPending => new("Chờ MyPet xác nhận phòng", "MyPet đã nhận yêu cầu của bạn. Bạn có thể xem lại đơn tại đây và thanh toán cọc sau khi MyPet xác nhận phòng.", ""),
        AssistantPage.StayDetails => new("Theo dõi kỳ lưu trú", "Xem trạng thái ở đầu trang. Khi phòng được xác nhận, mục Chi phí và thanh toán cho biết khoản cọc hoặc số tiền còn phải trả.", ""),
        AssistantPage.Spa or AssistantPage.SpaBooking => new("Chọn dịch vụ cho bé", "Chọn bé, loại lông, dịch vụ và ngày. Bấm Xem báo giá và giờ trống để chọn giờ phù hợp.", ""),
        AssistantPage.SpaQuote => new("Chọn giờ và gửi yêu cầu", "Chọn một giờ còn trống, kiểm tra báo giá rồi gửi yêu cầu. MyPet sẽ xác nhận giờ trước khi bạn đưa bé đến.", ""),
        AssistantPage.SpaDetails => new("Theo dõi lịch Spa", "Xem giờ hẹn và trạng thái ở đầu trang. Khi đón bé, mở Chi phí và thanh toán để xem số tiền cuối cùng.", ""),
        AssistantPage.PetProfile => new("Lưu hồ sơ của bé", "Điền tên, loài và cân nặng của bé. Nếu bạn mở hồ sơ từ luồng đặt dịch vụ, chọn Lưu và tiếp tục đặt dịch vụ để quay lại.", ""),
        AssistantPage.Payment or AssistantPage.PaymentPending or AssistantPage.PaymentConfirmed or AssistantPage.PaymentRetry => Payment(page),
        AssistantPage.Account => new("Đăng nhập MyPet", "Dùng email và mật khẩu hoặc chọn Đăng nhập với Google khi nút này xuất hiện.", "/Account/Login"),
        _ => Advice
    };

    private static PublicAnswer Payment(AssistantPage page) => page switch
    {
        AssistantPage.StayQuote or AssistantPage.StaySearch or AssistantPage.StayPets or AssistantPage.StayPending => new("Khi nào cần đặt cọc?",
            "Bạn gửi yêu cầu đặt phòng trước. Khi MyPet xác nhận, chi tiết kỳ lưu trú hiển thị khoản cọc và cách thanh toán.", ""),
        AssistantPage.Spa or AssistantPage.SpaBooking or AssistantPage.SpaQuote => new("Khi nào thanh toán Spa?",
            "Bạn gửi yêu cầu đặt lịch trước và thanh toán khi đón bé. MyPet sẽ hiển thị chi phí cuối cùng trong chi tiết lịch hẹn.", ""),
        AssistantPage.SpaDetails => new("Thanh toán lịch Spa",
            "Mở Chi phí và thanh toán để xem số còn phải trả. Nếu lịch Spa thuộc một kỳ lưu trú, thanh toán khoản này cùng kỳ lưu trú của bé.", ""),
        AssistantPage.PaymentPending => new("Đang chờ xác nhận", "Nếu đã thanh toán, hãy chờ xác nhận hoặc kiểm tra trạng thái giao dịch. Không thanh toán thêm trong lúc chờ.", ""),
        AssistantPage.PaymentConfirmed => new("Thanh toán đã xác nhận", "Xem số tiền VNPay xác nhận và số còn phải trả trong mục Chi phí và thanh toán ngay trên đơn.", ""),
        AssistantPage.PaymentRetry => new("Thanh toán lại", "Quay về đơn, kiểm tra số tiền còn phải trả rồi chọn phương thức thanh toán. Nếu tài khoản đã bị trừ tiền, hãy liên hệ MyPet trước khi trả lại.", ""),
        _ => new("Thanh toán trên đơn", "Mở Chi phí và thanh toán để xem cách trả đang có và thời điểm đến hạn. Sau khi trả, xem số tiền và trạng thái ngay trên đơn. Nếu đang chờ xác nhận, hãy kiểm tra giao dịch trước khi trả lần nữa.", "")
    };

    private async Task<PublicAnswer[]> HotelPublicPrices(CancellationToken ct)
    {
        var catalog = await rooms.List(size: 4, ct: ct);
        var answers = new List<PublicAnswer>();
        foreach (var room in catalog.Items)
        {
            var detail = await rooms.ById(room.Id, ct: ct);
            if (detail?.Table is not { Count: > 0 } rates) continue;
            var minimum = rates.Min(rate => rate.Base);
            var date = detail.ReferenceDate.ToString("dd/MM/yyyy", Vietnamese);
            answers.Add(new(room.Name, $"Giá cơ bản công bố từ {minimum.ToString("N0", Vietnamese)} đ cho 24 giờ, tham khảo ngày {date}. " +
                "Mở bảng giá để xem mức theo cân nặng, ngày đến và các phụ thu áp dụng.", "/Pricing"));
        }
        if (answers.Count == 0)
            answers.Add(new("Bảng giá lưu trú", "Chưa đọc được mức giá công bố. Bạn có thể kiểm tra bảng giá theo ngày hoặc liên hệ MyPet.", "/Pricing"));
        return answers.ToArray();
    }
}
