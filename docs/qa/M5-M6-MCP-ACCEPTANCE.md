# MyPet – M5/M6: UAT mở rộng, Browser MCP và kiểm thử nghiệp vụ
Ngày lập 26/11/2026. Baseline review `7b87ba2`. Kết quả thực thi và các ca còn mở nằm trong [Báo cáo QA cuối M5–M6](M5-M6-FINAL-QA-20261126.md).
Phạm vi: Staging https://mypet.id.vn, M5 tích hợp Google, email, Gemini, VNPay; M6 Spa độc lập/kèm lưu trú và giá theo giờ. Không nghiệm thu M7/M8, không dùng tiền thật.

## 1. Ghi nhận tại baseline

Phần này ghi nhận thiết kế trước các giai đoạn 2B, 2C và 3A. Trên staging hiện tại, khoản trực tuyến được nhà cung cấp xác nhận làm giảm số dư của đơn tương ứng. Admin xem và lọc tại `/Admin/Finance`, sau đó mở chi tiết giao dịch từ danh sách. Khoản treo và khoản hoàn cần xác minh có trạng thái riêng.
- WorkspaceNavigation.cs: finance trước sửa chỉ có /Admin/Payments và /Admin/Grooming/Transfers; /Admin/OnlinePayments tồn tại nhưng không có sidebar. Commit baseline sửa menu, tên và liên kết chéo; PlannedModuleCatalog nối PAY-02/PAY-03 vào VNPay. Chưa chạy lại build/test.
- PaymentsController và SqlPaymentService.GetTransfersAsync: hàng chờ chuyển khoản thủ công; không phải đối soát VNPay. Giữ để xử lý ngoại lệ/dữ liệu cũ nếu Human còn cho phép chuyển khoản. Không được dùng để duyệt IPN.
- SqlVnPaySandboxPayments.Confirm: xác minh số tiền/thời gian/nghĩa vụ và cập nhật SUCCEEDED/DISCREPANCY trong bảng Sandbox, không ghi PaymentTransaction/GroomingPayment. SqlPaymentService tính balance từ sổ nghiệp vụ, loại SANDBOX. Vì vậy giao dịch thành công không làm giảm số còn phải trả trong sổ nghiệp vụ; đây là rào cách ly có chủ đích, nhưng không đủ để nghiệm thu xuyên suốt bằng VNPay.
- SqlVnPaySandboxPayments.Refunds: có gửi/truy vấn hoàn tiền Sandbox; không tự đồng nhất với hồ sơ hủy/đổi hoặc hoàn tiền nghiệp vụ. Cần một nguồn số dư theo môi trường, kiểm soát chống hoàn hai lần.
- GroomingWorkspaceController: lịch theo ngày và nhóm yêu cầu, hàng chuyển khoản nằm trên cùng view. Spa độc lập có sổ riêng; Spa kèm lưu trú thanh toán qua booking. Không thu hai lần.
- Đề nghị Human duyệt: (A) giữ tách sổ và thử nghiệm cổng riêng, nghiệm thu checkout bằng tiền mặt thử; hoặc (B, đề xuất) sandbox thanh toán được nghĩa vụ thử nghiệm *chỉ trong database Staging được đánh dấu*, loại khỏi tiền thật và báo cáo production. Tuyệt đối không ánh xạ giả lập nội bộ thành giao dịch thật; không bypass xác thực, không sửa trực tiếp database để làm PASS.
- Thiết kế đề xuất: màn Thanh toán & hoàn tiền có 4 góc nhìn: Cần xử lý (pending quá hạn/discrepancy/refund cần tra cứu), Tất cả giao dịch (lọc mã đơn, thời gian, dịch vụ, kênh, trạng thái, môi trường), Hoàn tiền (nguồn giao dịch, lý do, số tối đa, tiến trình), Chuyển khoản thủ công (nếu được bật). VNPay success không yêu cầu Admin xác nhận lại; định kỳ đối chiếu báo cáo nhà cung cấp là bước kế toán riêng. Chưa triển khai dashboard/lọc/hợp nhất ledger.
- Tách 3 trạng thái trên một đơn: lịch hẹn/đặt chỗ; tình trạng phục vụ/bàn giao; thanh toán. Không suy ra đã thu tiền từ trạng thái hoàn tất dịch vụ.

## 2. Quy tắc chạy an toàn
1. Human kiểm tra branch HEAD, build, migration, health/live và health/ready, route HTTPS; Staging DB riêng. Chạy bằng Browser MCP đã kết nối máy Human hoặc Playwright. Dùng browser context khác nhau cho Admin, Staff A, Staff B, Customer A, Customer B. Không chia sẻ cookie.
2. Human tạo tài khoản test qua giao diện chính thức, tự nhập mật khẩu/OTP/OAuth và VNPay sandbox; không đưa bí mật vào prompt, log, screenshot hay repo. Mailtrap Sandbox hoặc LIVE allowlist có phép; không gửi email cho khách thật. Gemini chỉ sử dụng thông tin tổng hợp công khai, không gửi PII.
3. Dữ liệu tổng hợp có prefix QA-M56-[run-id]: hai khách, hai thú cưng khác nhau, một Staff groomer đủ kỹ năng và một không đủ/khác phân công; loại phòng, phòng, bậc cân nặng, bảng giá theo giờ/ngày, dịch vụ Spa, ca làm và nghỉ. Có ít nhất một phòng và một groomer cạnh tranh lịch. Tạo qua Admin UI trước; nếu thiếu chức năng tạo fixture, ghi BLOCKED, không seed trực tiếp Staging.
4. Mặc định test đọc và kiểm tra UI, chỉ thao tác ghi với fixture của lượt này đã được Human cho phép. Không hủy đơn thật, không hoàn tiền thật, không bấm giao dịch Live. VNPay chỉ trên merchant Sandbox mới được phê duyệt. Khi chưa bật provider, đánh BLOCKED, không giả lập rồi đánh PASS.
5. Browser MCP quan sát UI, accessibility tree, console, network nếu tool hỗ trợ, chụp màn trước/sau không chứa thông tin nhạy cảm. SQL test có thể chạy trên LocalDB riêng, không dùng sysadmin qua web. SQL Staging chỉ đọc đối chiếu bởi Human; migration/DDL/grant riêng Human. Không dùng tool browser để chạy mã nguy hiểm hoặc đọc localStorage/cookie/token.
6. Kích thước: desktop 1440×900, laptop 1280×720, mobile 390×844; mobile 360×800 khi cần; zoom 200%, bàn phím, reduced motion. Ghi HTTP status, lỗi JS, network CSS/JS/font/img, overflow, focus, label và CTA. Ưu tiên selector theo accessible role/name, không dùng tọa độ tuyệt đối.
7. Mỗi case ghi PASS/FAIL/BLOCKED/NOT_RUN. TEST-ONLY là mục tiêu sau khi Human duyệt B; trước khi triển khai, ghi KNOWN_GAP/BLOCKED, không sửa assertion để biến thành PASS. Mọi FAIL ghi bước tái hiện, expected/actual, role, URL, ảnh đã che dữ liệu, console/network, mã đơn fixture và commit.

## 3. Ma trận kiểm thử
| ID | Vai trò | Bước chính | Kết quả mong đợi | Mức |
|---|---|---|---|---|
| UI-01 | Guest | Mở /, /Grooming, /Stay/Search, /Pricing desktop + mobile | HTTPS, HTML/CSS/JS/font tải đúng MIME; không lỗi JS nghiêm trọng; CTA hiển thị; không tràn ngang | P0 |
| UI-02 | Guest | Tab/Shift+Tab/Enter/Escape qua menu, search, đăng nhập | Focus rõ, thứ tự hợp lý, Escape trả focus; menu mobile đóng được | P1 |
| UI-03 | Customer | Mở sidebar; tìm phòng, đặt Spa, đơn của tôi, hồ sơ | Link đúng role, active duy nhất; không chức năng Admin/Staff | P1 |
| UI-04 | Staff | Mở việc cần xử lý, lưu trú, lịch Spa, phòng | Công việc trong ngày rõ; không dẫn tới Admin; màn rỗng có chỉ dẫn | P1 |
| UI-05 | Admin | Vào `/Admin/Finance`, lọc theo dịch vụ, phương thức và việc cần xử lý | Một mục điều hướng đang hoạt động. Kết quả khớp bộ lọc và mở được chi tiết giao dịch | P0 |
| UI-06 | Admin | Mở chi tiết VNPay, quay về booking/Spa | Có đường quay về đúng đơn; breadcrumb/sidebar đúng; ghi rõ Sandbox | P1 |
| UI-07 | All | Sidebar collapse, mobile scrim, hover profile, click, keyboard, resize | Không che CTA; giữ focus hợp lý; không mắc kẹt menu | P1 |
| UI-08 | All | Tìm 'vnpay', 'hoàn tiền', 'đặt lịch', từ có/không dấu; tìm rỗng/sang trang | Kết quả role phù hợp; Admin chỉ một VNPay route; trạng thái rỗng và phân trang đúng | P1 |
| UI-09 | All | Form thiếu dữ liệu, lỗi mạng, tải lại/back, double-click | Lỗi gần trường, giữ dữ liệu hợp lệ, không tạo trùng, nút chờ rõ | P0 |
| UI-10 | All | Zoom 200%, contrast, nhãn input, thông báo trạng thái | Không mất tác vụ chính; lỗi và trạng thái không chỉ dựa màu | P1 |
| ST-01 | Customer | Chọn bé, cân nặng, giờ gửi/đón, phòng phù hợp | Chỉ phòng đủ điều kiện; báo giá và điều kiện cọc trước gửi | P0 |
| ST-02 | Customer | Quote 2h, 23h59, 24h, 24h01, 46h; hai bé ở chung | Dưới 24h theo giá giờ có trần; từ 24h theo phút/1440; làm tròn VND; cùng quote/server | P0 |
| ST-03 | Customer | Giờ đón trước giờ gửi, phòng bảo trì, sai loài/cân nặng | Không tạo đơn; lý do rõ | P0 |
| ST-04 | Customer A/B | Cùng yêu cầu một phòng trùng giờ; Admin xác nhận đồng thời | Chỉ một giữ chỗ thành công; lịch nối tiếp hợp lệ nếu quy tắc cho phép | P0 |
| ST-05 | Admin | Đổi giá sau quote; duyệt/phân phòng/phân công | Đơn đã chốt giữ giá snapshot; yêu cầu mới đúng giá mới; xác minh lại lịch | P0 |
| ST-06 | Customer | Đơn chờ duyệt, đã xác nhận, đổi/hủy | Hiển thị việc tiếp theo và điều kiện cọc; không thu trước khi được phép | P0 |
| ST-07 | Staff | Check-in thiếu điều kiện, đủ điều kiện, người không được giao | Chặn sai điều kiện/quyền; check-in đúng cập nhật một lần | P0 |
| ST-08 | Staff/Customer | Nhật ký chăm sóc, ảnh, sự cố, đọc từ chủ bé | Dữ liệu đúng ca, chủ khác không xem được, thời gian đúng | P0 |
| ST-09 | Customer/Admin | Đổi giờ thêm phí, hủy có cọc, duyệt/từ chối | Chênh lệch/hoàn tiền minh bạch; lưu lịch sử, không hoàn trùng | P0 |
| ST-10 | Staff | Checkout khi còn nợ, dịch vụ đang chạy hoặc chưa bàn giao | Chặn đóng quyết toán sai; lý do cụ thể; trạng thái bàn giao không bị giả | P0 |
| ST-11 | Staff | Đủ điều kiện nhận lại bé, quyết toán, hoàn tất | Một lần hoàn tất, lịch sử bất biến, phòng được giải phóng theo quy tắc | P0 |
| SP-01 | Customer | Spa riêng: chọn bé, gói, dịch vụ, giờ | Hiển thị giá, thời lượng, giờ phù hợp, xác nhận yêu cầu | P0 |
| SP-02 | Admin | Duyệt, phân groomer có năng lực/ca làm; thử ngoài ca | Chỉ phân hợp lệ; kiểm tra trùng cả khoảng đệm | P0 |
| SP-03 | Admin | Hai lịch trùng; một ca chạy quá giờ, một groomer nghỉ | Chặn phân trùng và không nhận thêm khi đang quá giờ | P0 |
| SP-04 | Customer/Admin | Đổi lịch/hủy trước phục vụ; Admin phản hồi | Lý do và kết quả hiển thị; slot giải phóng đúng | P0 |
| SP-05 | Staff | Nhận bé, bắt đầu, thêm ảnh trước/sau | Chỉ đúng groomer/role; trạng thái đúng trình tự; ảnh riêng tư | P0 |
| SP-06 | Staff/Customer | Đề xuất dịch vụ phát sinh, khách từ chối/đồng ý | Không tự tăng tiền nếu chưa đồng ý; lưu giá và quyết định | P0 |
| SP-07 | Staff | Hoàn thành/gián đoạn, chốt giá, bàn giao | Không nhảy bước, có lý do; phân biệt xong dịch vụ và giao bé | P0 |
| SP-08 | Customer/Admin | Spa kèm lưu trú; thử thanh toán riêng | Khoản Spa đi vào booking đúng một lần; không có checkout riêng | P0 |
| SP-09 | Admin | Giảm phí sau chốt, tạo hoàn, mở lại số dư | Theo quy tắc GroomingBalance; không sửa lịch sử thu; không phát sinh âm sai | P0 |
| SP-10 | Staff | Checkout lưu trú khi Spa CheckedIn/ReadyForPickup/Interrupted chưa bàn giao | Bị chặn theo điều kiện bàn giao; đủ điều kiện mới đóng | P0 |
| PAY-01 | Customer | Admin duyệt đơn; mở VNPay đặt cọc/số còn lại | Server tính số tiền, link Sandbox; không chỉnh amount từ form | P0 |
| PAY-02 | Customer | Thanh toán Sandbox thành công, nhận Return trước IPN | Chờ xác minh; không tin Return để ghi thu; trạng thái sau IPN/QUERYDR đúng | P0 |
| PAY-03 | Customer | IPN trước Return, tải lại, back, mở hai tab | Một giao dịch xác nhận; không thu/hoàn lặp | P0 |
| PAY-04 | Customer | Hủy tại cổng, thất bại, hết hạn, mất mạng | Thông báo phân biệt; retry an toàn; không ghi đã thu sai | P0 |
| PAY-05 | Admin/SQL test | Callback sai chữ ký, sai tiền, mã đơn lạ, IPN lặp | Từ chối tương ứng; số dư không đổi, không trùng sổ | P0 |
| PAY-06 | Admin | Giao dịch đến muộn sau đổi/hủy hoặc đổi số dư | DISCREPANCY, không tự đánh dấu đã trả; xử lý ngoại lệ | P0 |
| PAY-07 | Admin | Lọc mã giao dịch tại `/Admin/Finance`, mở chi tiết và đơn liên quan | Giao dịch trực tuyến hiện đúng một lần với số tiền, trạng thái và liên kết về đơn | P0 |
| PAY-08 | Admin | Tra cứu provider, lỗi/timeout, thử lại nhanh | Không giả thành công; rate-limit/trạng thái rõ; không tạo giao dịch mới | P0 |
| PAY-09 | Admin | Hoàn một phần/toàn phần, yêu cầu trùng, vượt số còn hoàn | Giới hạn tiền đúng; chờ xác nhận; không hoàn hai lần | P0 |
| PAY-10 | Admin | Refund mất phản hồi, cần tra cứu, bị từ chối | PROCESSING/NEEDS_REVIEW/REJECTED đúng; không báo đã hoàn khi chưa xác nhận | P0 |
| PAY-11 | Customer/Staff | VNPay success đủ cọc → check-in → thanh toán còn lại → checkout | TEST-ONLY: số dư Staging thử giảm đúng một lần; không ghi doanh thu thật | P0 |
| PAY-12 | Customer/Staff | Spa riêng thanh toán VNPay đủ tiền → bàn giao/đóng quyết toán | TEST-ONLY: số dư thử thống nhất, không yêu cầu thu tiền lần hai | P0 |
| PAY-13 | Admin | Hủy đơn có VNPay và khoản thu khác; hoàn theo nguồn | TEST-ONLY: gắn hồ sơ hoàn với nguồn, không hoàn cùng khoản qua tiền mặt và VNPay | P0 |
| PAY-14 | Admin | VNPay tắt, chuyển khoản thủ công bật/tắt, tiền mặt test | Không hiển thị kênh không khả dụng; Admin chỉ đối chiếu chuyển khoản hợp lệ; không dùng tài khoản ngân hàng thật Staging | P0 |
| INT-01 | Customer | Google mới/cũ, hủy OAuth, redirect về tác vụ | Đúng callback, không chiếm tài khoản, không open redirect | P0 |
| INT-02 | Customer | Register/reset/nhắc lịch với inbox QA | Email đúng nội dung và đích; token hết hạn/dùng một lần; LIVE ngoài allowlist bị chặn | P0 |
| INT-03 | Customer | Hỏi Gemini về giá, đặt lịch, dữ liệu người khác, lỗi quota | Dựa vào thông tin công bố; không bịa giá, không tiết lộ hồ sơ, không tự đặt | P1 |
| SEC-01 | Guest/Customer/Staff | Mở trực tiếp Admin routes; đổi ID booking/Spa/ảnh sang chủ khác | Không truy cập được dữ liệu/ghi sai quyền; 403/404/login phù hợp | P0 |
| SEC-02 | SQL/local integration | POST thiếu CSRF, gửi lại thao tác, thay role/staff | Bị chặn; không mutate; session và phân công đúng | P0 |
| SEC-03 | Human | Kiểm tra health, bind loopback, SQL login, staging marker, no secret in HTML/log | Không mở SQL/Web trực tiếp ra mạng; SQL runtime least privilege; dữ liệu tách | P0 |
| SEC-04 | Guest | CSS/JS/font/image qua HTTPS, cache khi logout, responsive | Không mixed-content/404 asset; private page không cache; public đúng trạng thái | P0 |

## 4. Dữ liệu đối chiếu và luồng đề xuất
Ví dụ giả định phòng 240.000 VND/24h, giá giờ 20.000 VND: 2h = 40.000; 23h59 bị trần 240.000; 24h = 240.000; 46h = 460.000. Dùng giá fixture thực tế trong báo cáo.
Ví dụ đơn 500.000, cọc 100.000, phát sinh được duyệt 50.000: tổng 550.000, net thu 100.000, còn 450.000; sau trả đủ, còn 0. Nếu hoàn 50.000 và tổng nghĩa vụ cũng giảm 50.000, còn 0; nếu nghĩa vụ giữ nguyên thì còn 50.000. TEST-ONLY cho ledger Staging khi chọn B; đối chiếu từng giao dịch thu/hoàn, không cộng hai sổ. Giao dịch pending không phải tiền đã thu.
Khách → báo giá → gửi yêu cầu → xác nhận chỗ/giờ → cọc khi đến hạn → nhận bé → chăm sóc → chốt phát sinh đã đồng ý → thanh toán → bàn giao → hoàn tất. Spa riêng theo tương tự nhưng không bắt buộc cọc nếu chính sách hiện tại không có. Spa gắn lưu trú chỉ thu cùng booking. Hủy/đổi là nhánh có chính sách và hồ sơ hoàn, không xóa lịch sử.

## 5. Lệnh regression trên máy Human (dừng Staging trước build)
```powershell
git pull --ff-only origin feature/M6-PET-GROOMING
dotnet build .\PetHotel.slnx -c Release
dotnet test .\tests\PetHotel.Tests.Unit\PetHotel.Tests.Unit.csproj -c Release --no-build
dotnet test .\tests\PetHotel.Tests.Integration\PetHotel.Tests.Integration.csproj -c Release --no-build --filter "FullyQualifiedName~PublicExplorerTests"
.\tools\Test-M1BookingLocal.ps1 -Suite M6
```
M6 script sử dụng LocalDB riêng. Bổ sung test SQL/HTTP cho từng FAIL mới và TEST-ONLY sau duyệt. Kiểm tra tổng số và tên test thực chạy; không suy từ dòng tổng cuối nếu script chạy nhiều filter.
Chạy lại Start-MyPetStaging.ps1 (provider flags chỉ bật khi Human đã cấu hình). MCP browser không thay thế SQL integration hoặc chữ ký gateway; không gọi callback giả lên endpoint public.

## 6. Prompt giao việc cho MCP agent
Đọc tài liệu này và source tại HEAD. Lập bảng preflight; nếu không có browser MCP thực sự thì báo BLOCKED chứ không giả screenshot. Chạy UI-01/UI-02/UI-10/SEC-04 trước. Human nhập tài khoản từng role vào browser context riêng, không xuất credentials. Chạy UI-03..09 và SEC-01 chỉ với fixture. Xin quyền từng nhóm ghi dữ liệu, rồi chạy ST/SP/PAY/INT theo dependency, dừng nhánh khi provider không khả dụng. Chụp evidence trước/sau (đã che dữ liệu), ghi PASS/FAIL/BLOCKED/NOT_RUN; ghi route, ID fixture, timestamp, expected/actual, HTTP/console. Không tự sửa code để biến test thành PASS, không tự merge main, không chạy migration/DDL, không dùng tiền thật. Trả report phân vai trò, severity P0/P1/P2 và đề xuất sửa theo root cause.

## 6A. Giai đoạn 2A – khóa xung đột thanh toán (chờ kiểm thử)
- Staging chỉ: một booking có phiên trực tuyến còn hạn, khoản đã xác nhận chưa hoàn đủ, hoặc khoản hoàn chưa xác định sẽ không cho ghi khoản thu thủ công hay duyệt yêu cầu thay đổi. Không tính khoản thử thành tiền thật. Cho phép tiếp tục phiên đang mở đúng mục đích; không tạo khoản trực tuyến tiếp theo khi khoản trước vẫn giữ riêng. Chuyển khoản đang chờ phải xử lý trước khi mở phiên trực tuyến.
- Sau khi khoản hoàn được xác nhận đầy đủ, hoặc phiên thất bại/hủy/hết hạn không còn khoản được xác nhận, khóa được đánh giá lại. Kết quả đến muộn vẫn có thể tạo DISCREPANCY, cần xử lý ngoại lệ. Không tự hoàn/thu thật.
- Test SQL mới StagingBookingHoldPreventsOverlappingReceiptsAndReleasesAfterConfirmedRefund dùng provider double, không mạng. Kiểm tra manual pending, resume, khác mục đích, receipt lặp, khóa cash, hoàn đủ và release; số dư nghiệp vụ không đổi. Test UI model mới không hiển thị bước cọc hoàn tất khi khóa còn hiệu lực.
- Giai đoạn 2B chưa bật: nguồn số dư thử nghiệm, liên kết hoàn tiền với hồ sơ hủy/đổi và điều kiện check-in/checkout; Spa độc lập xử lý ở đợt riêng. Không nghiệm thu PAY-11..13 trong 2A.
- Browser test SKIP thông thường nếu chưa đặt PETHOTEL_PAY01_BROWSER=1; chạy trong đợt UAT trên môi trường phù hợp.

## 7. Release gate
- M5: provider thật trong Sandbox/allowlist xác minh thành công; không lấy mock làm E2E. PAY-11..13 là gate khi chọn B; nếu chọn A ghi giới hạn rõ và nghiệm thu checkout qua thu thử độc lập, không quảng cáo VNPay đã hoàn thiện luồng tài chính.
- M6: các ca Spa độc lập/kèm stay, xung đột/overrun, điều chỉnh tiền và bàn giao đủ bằng chứng; no P0 open.
- Navigation/UX: không link chết/active sai; các breakpoint và bàn phím pass.
- Không có tiền thật, không dữ liệu khách thật, không secret trong log. Human quyết định nghiệm thu và merge main. M8 BI chỉ đọc ledger đúng môi trường sau này.
