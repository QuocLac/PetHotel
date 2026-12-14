# M7 mở lại · Bàn giao quản trị kinh doanh MyPet

## A. Kết quả

Admin có thể lên lịch biểu giá Spa và dịch vụ bổ sung, lập chương trình điều chỉnh giá, quản lý mã ưu đãi lưu trú, ghi chi phí và đối chiếu kết quả kinh doanh đến từng đơn. Đơn lưu trú mới lưu căn cứ giá ngay khi khách chấp thuận báo giá. Các đơn vị tiền sử dụng VND. Bộ số liệu kinh doanh lấy từ giao dịch thật đã được ghi nhận.

Staff có lịch ca Spa và hoạt động cá nhân bảy ngày. Customer có lịch đã xác nhận, lịch sử dịch vụ theo kỳ, ưu đãi được công bố phù hợp và đường dẫn đến hỗ trợ hiện có.

## B. Baseline và Git

| Mục | Kết quả tại thời điểm bàn giao |
| --- | --- |
| Nhánh làm việc | feature/M7-BUSINESS-REVENUE-INTELLIGENCE |
| SHA gốc | f910c22a0b298c939340e98347cc03bebb238209 |
| HEAD | f910c22a0b298c939340e98347cc03bebb238209 |
| Trạng thái | Source và tests trong working tree của nhánh M7. Phiên hiện tại chỉ đọc .git, vì vậy commit chờ PowerShell của Human. |
| Hai nhánh nghiệm thu | main và feature/M8-SYSTEM-COMPLETION vẫn trỏ theo baseline trước phiên này. |

## C. Chuỗi checkpoint

| Checkpoint | Kết quả và bằng chứng | Việc còn cần kiểm tra hoặc phát triển |
| --- | --- | --- |
| CP01 · Baseline | Xác minh Git, kiểm tra catalog, báo giá, lưu trú, Spa, thanh toán, sức chứa và ba vai trò. Dùng lại M7 analytics và các luồng M6.1. | Xác nhận dữ liệu cấu hình thực tế sau khi chạy trên database được phép. |
| CP02 · Phiên bản giá | Kế thừa phiên bản theo ngày của phòng và phụ thu. Thêm phiên bản hữu hạn cho Spa và dịch vụ bổ sung. Kiểm tra giao nhau khi công bố và lưu ID phiên bản lên các dòng đã chấp thuận. | Lịch sử công bố dùng mức giá cơ sở còn lưu. Kiểm tra SQL với mốc ngày, phòng ở ghép và mức Spa theo cân nặng. |
| CP03 · Chương trình giá | Bản nháp, xem trước, kiểm tra xung đột theo phạm vi, công bố và ngừng. Phạm vi dịch vụ, phòng, loài, cân nặng, ngày, giờ, số bé và thời lượng. Có phần trăm, số tiền và giá ấn định. LocalDB xác nhận chỉ một chương trình được công bố khi hai lượt có phạm vi xung đột chạy đồng thời. | Xem trước dùng đơn giá của các phiên bản phù hợp và giải thích khả năng kết hợp. |
| CP04 · Ưu đãi | Dùng lại luồng cấp và giải phóng lượt lưu trú. Thêm phòng, đối tượng, ngân sách, công bố cho khách và điều kiện kết hợp chương trình giá. | Mã ưu đãi chỉ dùng cho lưu trú. Spa và dịch vụ bổ sung dùng chương trình giá. |
| CP05 · Báo giá | Ghi đơn giá gốc, giá áp dụng và chương trình. Dòng phòng khi xác nhận chỉ thay thế dòng báo giá cũ. Đơn mới lấy khoản khách đã chấp thuận. Báo giá Spa theo ngày và khung giờ. LocalDB xác nhận giữ giá đã chấp thuận cho đơn theo giờ sau khi ngừng chương trình. | Xác minh luồng đổi lịch, thông báo giá thay đổi và thanh toán nối tiếp trên môi trường nghiệm thu. |
| CP06 · Chi phí | Sổ chi phí phát sinh, khoản đã trả, danh mục cố định, khoản định kỳ, điều chỉnh và chốt tháng. Khoản tiếp thị có thể gắn mã ưu đãi. Ca ghi nhận chi phí tháng một lần và đối chiếu sổ đã đạt trên LocalDB. | Danh mục dùng danh sách thống nhất, chưa có quản lý danh mục tùy chỉnh. |
| CP07 · Phân bổ | Phân bổ theo doanh thu, lượt dịch vụ, thời lượng hoặc phút công có căn cứ. Ghi căn cứ theo tháng đã chốt. Báo cáo lợi nhuận chờ dữ liệu đủ. | Đối chiếu phân bổ nhiều nhóm và chi phí tương ứng ở SQL thực tế. |
| CP08 · Biến động giá | Chuỗi đơn giá trước chương trình và giá thực hiện theo ngày. Biểu đồ thác nước phân rã thay đổi doanh thu theo số lượt và giá trị bình quân. Từ chương trình mở các giao dịch đã bàn giao. | Chưa có scatter giá và công suất hoặc ghép ngày tương đồng để đánh giá trước và sau một chương trình. |
| CP09 · Khách hàng và chất lượng | Khách lần đầu, khách quay lại, dùng cả hai nhóm, lượt bình quân và nhóm tháng sử dụng lần đầu trong phạm vi bộ lọc. Hiệu quả ưu đãi có ngân sách và chi tiếp thị đã ghi. Kế thừa điểm sao và hỗ trợ. | Chưa có ma trận giữ chân qua các tháng hoặc tỷ lệ chuyển đổi theo lượt tiếp cận. |
| CP10 · Sức chứa và nhân sự | Giờ phòng thực tế gộp theo phòng, loại trừ khoảng bảo trì. Công suất Spa theo ca đủ điều kiện, ngoại lệ, giờ xếp lịch và giờ phục vụ. Timeline theo ngày đối chiếu giờ phòng đã phân và thực dùng. Năng suất cá nhân bám người thực hiện. | Chi tiết lịch theo nhóm hiển thị 10 loại phòng có thời lượng sử dụng hoặc xếp lịch cao nhất. Khi dữ liệu ca và giờ thực không khớp, tỷ lệ công suất được ẩn. |
| CP11 · Admin | Tổng quan liên kết đến điều hành, sổ chi phí, giá và kết quả kinh doanh. Lọc ngày đến năm, so sánh kỳ liền trước hoặc cùng kỳ năm trước, CSV và truy xuất đến giao dịch. | Cảnh báo hoạt động dựa trên số liệu từ M7 cũ và báo cáo mới. Phân tích nguyên nhân trước và sau chương trình còn giới hạn như CP08. |
| CP12 · Staff | Ca Spa đã phân, lịch đến hạn, hỗ trợ được giao, việc chăm sóc và biểu đồ hoạt động cá nhân. | Nguồn ca có dữ liệu cho Spa. Hồ sơ lưu trú hiện hữu gắn người phụ trách và nhật ký thay cho bảng chấm công. |
| CP13 · Customer | Hiển thị lịch tới, lịch sử bàn giao, khoản đã trả, ưu đãi thực hưởng, mã phù hợp, đánh giá và hỗ trợ. | Việc gọi người dùng thích hợp theo hồ sơ và ca thay đổi cần retest với dữ liệu được phép. |
| CP14 · UI/UX | Kế thừa palette và bố cục vai trò. Thêm sidebar theo nghiệp vụ, nút chuyển cảnh có nền, focus rõ và bảng cho biểu đồ. | Đã kiểm tra 390, 768, 1280 và 1440 px. Cần kiểm tra phóng to văn bản và công nghệ hỗ trợ rộng hơn. |
| CP15 · Nội dung | Rà các chuỗi tiếng Việt hiển thị liên quan thử nghiệm và dữ liệu mẫu. Màn hình mới dùng thuật ngữ nghiệp vụ. | Kiểm duyệt trực quan ngoài các hành trình Chrome đã chạy còn mở, gồm nội dung được quản trị ở database. |
| CP16 · SQL và tài chính | Chuẩn bị hai migration, snapshot, SQL kiểm thử cạnh tranh, định kỳ và đối chiếu, cùng các bài Unit công thức. Suite M7 trên LocalDB đạt 19/19 sau khi sửa truy vấn ưu đãi và thao tác ngừng chương trình giá. | — |
| CP17 · Quyền và giao diện | Kiểm thử HTTP qua ba vai trò, biên Admin ghi audit, CSRF và trình duyệt qua Razor của ứng dụng với dữ liệu kiểm thử. | Chưa chạy E2E với SQL Server và các cổng tích hợp từ môi trường Human. |
| CP18 · Hồi quy và bàn giao | Chạy bộ Unit, HTTP, kiểm tra trình duyệt và sinh script migration. Đã đối chiếu kết quả 19/19 từ file TRX của lần chạy LocalDB trên máy Human. | Commit, triển khai và nghiệm thu trên môi trường đích thuộc Human. |

## D. Khảo sát và quyết định thiết kế

| Phân hệ | Quyết định có căn cứ |
| --- | --- |
| Biểu giá và báo giá | Có mức giá cơ sở, khoảng hiệu lực và chính sách áp dụng riêng. Giữ giá lưu trú theo ngày bé đến, gồm kỳ đi qua ranh giới phiên bản. Kiểm tra cả giá phòng, giá ở cùng và phụ thu trước khi công bố. [MoeGo Pricing Rules](https://www.moego.pet/help/en/articles/12577751-pricing-rules-overview) · [Gingr Price Verification](https://support.gingrapp.com/hc/en-us/articles/28332525779853-Price-Verification-Process) · [Oracle OPERA Rate Management](https://docs.oracle.com/en/industries/hospitality/integration-platform/msrig/c_rate_management.htm) |
| Chương trình và mã ưu đãi | Chương trình thay đổi đơn giá, rồi tính phụ thu theo luồng hiện tại. Mã ưu đãi lưu trú giảm trên tiền phòng sau điều chỉnh. Chỉ dùng một mã và đặt mức kết hợp rõ ràng. [MoeGo Peak Dates](https://help.moego.pet/en/articles/12577679-peak-dates-pricing) · [Gingr Promotions](https://support.gingrapp.com/hc/en-us/articles/28624709297549-Promotions-Coupons-Topic-Outline) |
| Chi phí | Mỗi khoản dùng chung có căn cứ riêng. Số tiền phân bổ được làm tròn ở một nhóm, nhóm còn lại nhận đúng phần dư. Khi thiếu dữ liệu, khoản chi nằm trong nhóm chưa phân bổ. [OpenStax Cost Drivers](https://openstax.org/books/principles-managerial-accounting/pages/6-2-describe-and-identify-cost-drivers) |
| Vận hành và khách quay lại | Phân biệt người được giao, người thực hiện và người bàn giao. Công suất tính theo thời lượng thực đo. Khách quay lại phải có lần bàn giao trước kỳ, theo đúng phạm vi dịch vụ đang xem. [MoeGo Insights](https://help.moego.pet/en/articles/14190547-moego-insights-overview) · [MoeGo Metrics](https://help.moego.pet/en/articles/14190564-understanding-metrics-in-moego-insights) |
| Giao diện | Sau khi cân nhắc một trang tổng hợp dài, dùng trang tổng quan ngắn kết hợp báo cáo chuyên sâu giữ bộ lọc. Staff ưu tiên công việc đến hạn. Customer ưu tiên lịch và hành động tiếp theo. Số liệu có bảng, ký hiệu nét và trạng thái focus. [Power BI Dashboard Design](https://learn.microsoft.com/en-us/power-bi/create-reports/service-dashboards-design-tips) · [W3C Focus Visible](https://www.w3.org/WAI/WCAG22/Understanding/focus-visible.html) · [W3C Complex Images](https://www.w3.org/WAI/tutorials/images/complex/) |
| Ghi đồng thời | Ghi thay đổi giá, chi phí và ưu đãi trong transaction với khóa nghiệp vụ hiện có. Sổ chi phí có khóa duy nhất cho khoản định kỳ trong tháng. [EF Core Transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions) |

## E. Database và kiến trúc

- AddM7BusinessManagement tạo BusinessPriceProgram, BusinessPriceTarget, CatalogRateRevision, OperatingCost, OperatingCostPayment, RecurringCostPlan và ClosedCostMonth. Migration thêm căn cứ đơn giá cho BookingChargeLine và GroomingLine. Dòng giá phòng theo giờ có chỉ mục duy nhất khi còn hiệu lực.
- AddM7BusinessReporting thêm cờ công bố ưu đãi cho khách, liên kết chi tiếp thị đến ưu đãi và căn cứ giờ công khi chốt tháng.
- Mức lịch sử và giao dịch đã ghi được giữ trong các dòng tài chính. Dữ liệu giao dịch có trước migration giữ nguyên, với trường căn cứ mới để trống. Giá trị đơn được truy xuất theo snapshot hoặc bảng kê hiện có.
- Áp dụng EF snapshot đúng thứ tự 20261127140000 rồi 20261127141000, sau AddM7RoomCapacityHistory. Công cụ EF sinh được script idempotent và xác nhận mô hình không có thay đổi chờ.
- Quyền Web trên Staging theo danh mục bảng và có quyền chuyển trạng thái chương trình giá. Sổ chi phí, khoản thanh toán chi phí, phiên bản giá, căn cứ kỳ chốt và phạm vi chương trình chỉ có quyền đọc/thêm. Chạy lại ACL chuẩn trên Staging sau migration.
- Phần nghiệp vụ tách hẳn tính giá, tính phân bổ, truy vấn đối soát và Razor. Tuyến Admin dùng role, CSRF và xác minh người dùng từ máy chủ. M7 giữ cấu hình thanh toán và tích hợp của môi trường.

## F. Đối soát tiền

| Hạng mục | Cách xác minh |
| --- | --- |
| Thay đổi đơn giá | Bài Unit chứng minh mức 200.000 ₫ qua +10% và −5.000 ₫ cho 215.000 ₫. Căn cứ lưu giá và chương trình theo đúng thứ tự. |
| Tiền khách chấp thuận | Tại gửi yêu cầu, máy chủ dựng lại báo giá. Nếu khác, khách xem báo giá mới. Khi duyệt đơn mới, giá đã chấp thuận được chuyển sang khoản xác nhận. |
| Doanh thu | Lưu trú theo thời điểm trả phòng. Spa độc lập theo thời điểm bàn giao. Spa đi kèm nằm trong đơn lưu trú. Giảm trừ Spa sau bàn giao ghi vào kỳ có điều chỉnh. |
| Dòng tiền | Tiền đã thu và hoàn theo giao dịch thành công, có xác nhận, phù hợp đối soát. Tiền đặt cọc nằm trong dòng tiền thu. Các giao dịch VNPay không phát sinh giá trị thật nằm ngoài sổ kinh doanh. |
| Phân bổ | 101 ₫ với trọng số 1:1 tạo 51 ₫ và 50 ₫. Bài Unit kiểm tra cả điều chỉnh −101 ₫. Nếu chưa có căn cứ, 101 ₫ xuất hiện trong chi phí chưa phân bổ. |
| Tổng và giao dịch | Doanh thu trên tổng hợp, sổ theo ngày và đơn nguồn dùng cùng truy vấn. CSV giữ nguyên kỳ và nhóm dịch vụ. Không chạy đối chiếu trên database Human trong phiên. |

## G. Danh mục thống kê

| Vai trò | Chỉ số hoặc biểu đồ | Nguồn và truy xuất |
| --- | --- | --- |
| Admin | Doanh thu gộp, giảm trừ, doanh thu thuần, tiền thực thu, hoàn tiền và số dư phải thu | Ngày trả phòng, ngày bàn giao, sổ thanh toán và điều chỉnh Spa. Sổ ngày và chi tiết đơn. |
| Admin | Doanh thu theo thời gian, chi phí ghi nhận, lợi nhuận, lãi đóng góp và biên lợi nhuận | Doanh thu trừ chi phí thuộc kỳ. Lãi đóng góp trừ chi phí biến đổi. Chi phí dùng chung lấy căn cứ chốt tháng. |
| Admin | Chênh lệch doanh thu do số lượt và giá trị bình quân | So sánh với kỳ tương ứng. Tác động số lượt cộng với tác động giá trị bình quân bằng thay đổi doanh thu. |
| Admin | Biến động giá, ưu đãi và khách quay lại | Phiên bản cơ sở, giá đã chấp thuận, dòng phí còn hiệu lực và ưu đãi đã sử dụng trên đơn hoàn tất. Có liên kết đến chính sách và đơn. |
| Admin | Công suất phòng, giờ Spa xếp lịch và thực hiện, nhu cầu theo ngày/giờ | Lịch sử phòng và bảo trì, ca Spa, khả năng nhận lịch, hợp nhất khoảng trùng và chỉ ghi giờ thực có căn cứ. |
| Admin | Phân bố sao, phản hồi và hỗ trợ | Đánh giá đủ điều kiện, mốc tiếp nhận/giải quyết và tin nhắn nguồn của M6.1. |
| Staff | Lịch đến hạn, ca Spa và hoạt động theo ngày | Phân công hiện tại cho ca/lịch. Nhật ký nội trú và lượt bàn giao theo người thao tác. |
| Customer | Lịch sắp tới, chi phí cá nhân, ưu đãi và lịch sử chăm sóc | Hồ sơ, đơn và giao dịch thuộc sở hữu của khách. Từ số liệu mở lịch, đơn, đánh giá hoặc hỗ trợ. |

## H. Bằng chứng giao diện

Chrome chạy Razor của ứng dụng với mô hình kiểm thử được nạp riêng, đủ Admin, Staff và Customer. Bản kiểm tra bật giảm chuyển động, kiểm tra vùng cuộn toàn trang, nút điều hướng, lỗi JavaScript, mở biểu mẫu bằng bàn phím và mở bảng số liệu của biểu đồ. Dữ liệu trong ảnh thuộc bộ kiểm thử UI. Ảnh và HTML nằm trong artifacts/m7-reopen-browser. Chưa có bằng chứng E2E từ Web đang kết nối SQL Server thật.

## I. Kết quả kiểm thử

| Bộ | Đạt | Lỗi | Bỏ qua hoặc chưa chạy |
| --- | ---: | ---: | --- |
| Unit | 459 | 0 | 0 |
| Integration bằng xUnit | 641 | 0 | 156. Phần lớn cần SQL cô lập, database Development được duyệt, quyền xác nhận bản sao hoặc trình duyệt theo cấu hình riêng. |
| Hồi quy trọng điểm trên bản bàn giao | 106 | 0 | 0. Tuyến HTTP, quyền theo vai trò, CSRF, Razor và phân trang. |
| Chrome | 28 lượt | 0 | 7 màn hình ở 4 kích thước. Fixture Razor tạo trang trong một ca riêng. |
| Kiểm tra dịch truy vấn | 20 câu lệnh | 0 | Dùng SQL Server provider với kết nối kiểm thử trong tiến trình. Đã kiểm tra truy vấn ưu đãi cho khách lần đầu và khách quay lại. |
| LocalDB trên máy Human trước bản sửa | 17 | 2 | 0. Báo cáo `artifacts/localdb-qa-results/PetHotelQa_84879027940e4d6aacd4b3a5f49d8871.trx`. |
| LocalDB trên máy Human sau bản sửa | 19 | 0 | 0. Báo cáo `artifacts/localdb-qa-results/PetHotelQa_9f171d8d498442398bccb050b86368ca.trx`. |
| Hồi quy Dashboard HTTP sau bản sửa SQL | 10 | 0 | Bốn bài SQL đã đạt trong lần chạy LocalDB. |
| Hồi quy ngừng chương trình giá trong tiến trình | 1 | 0 | Dùng mã nghiệp vụ thật với dữ liệu thay thế. Lập nháp, công bố từ phiên khác, ngừng và gửi lại lệnh ngừng đều cho kết quả mong đợi. |
| Migrations | 2 migration | 0 | Kiểm tra đồng bộ mô hình và sinh script idempotent. Human đã cập nhật Staging tới `20261127141000_AddM7BusinessReporting`. |

Trong phiên, VSTest chờ kết nối testhost rồi hết thời gian, nên sử dụng runner xUnit trong tiến trình để chạy Unit và Integration. Các bài cần SQL hoặc môi trường được phê duyệt giữ điều kiện bỏ qua sẵn của từng bài. Bài Chrome của M7 chạy riêng với tùy chọn fixture. Lỗi phân trang danh mục được sửa khi mục mới xuất hiện trên trang thứ ba. Kiểm thử WebSmoke dùng khóa tạm trong tiến trình để tránh phụ thuộc quyền lưu khóa ở hồ sơ Windows.

Truy vấn ưu đãi trên Dashboard khách hàng tính lượt dùng và ngân sách bằng các tổng hợp trong SQL. Mỗi giao dịch quản trị dọn trạng thái EF để lần ghi sau đọc đúng dữ liệu đã công bố từ phiên khác. Bài kiểm thử đặt theo giờ kiểm tra thêm việc gửi lại lệnh ngừng chương trình chỉ ghi một dòng nhật ký, đồng thời xác nhận giá đã chấp thuận được giữ khi xác nhận đơn.

Lần chạy lại suite M7 trên máy Human kết thúc lúc 17:31 ngày 27/11/2026 và mất khoảng 45 giây. Cả hai ca từng lỗi đều đạt. Ca Dashboard xác minh đối soát tài chính Customer và Admin. Ca chương trình giá xác minh công bố đồng thời, lượt ưu đãi cuối và giữ giá đơn đặt theo giờ. Tập lệnh báo đã dừng và xóa instance LocalDB riêng sau khi chạy.

### Chạy lại từ PowerShell

~~~powershell
Set-Location -LiteralPath 'D:\PetHotel\PetHotel'
git status --short --branch
dotnet tool restore
dotnet restore .\PetHotel.slnx
dotnet build .\PetHotel.slnx --no-restore
dotnet test .\PetHotel.slnx --no-build
.\tools\Test-M1BookingLocal.ps1 -Suite M7
~~~

Nếu PowerShell đang dùng tài khoản Windows thông thường, suite M7 tạo một LocalDB riêng theo tiền tố PetHotelQa_, kiểm tra cơ sở đang dùng, chạy migration trong môi trường kiểm thử đó và dọn instance của suite. SQL Server Development hoặc Staging của Human không nằm trong suite này.

Chạy lại kiểm tra Chrome bằng thư mục kết quả tuyệt đối.

~~~powershell
$env:M7_REOPEN_BROWSER_FIXTURE = Join-Path $PWD 'artifacts\m7-reopen-browser'
New-Item -ItemType Directory -Force -Path $env:M7_REOPEN_BROWSER_FIXTURE | Out-Null
dotnet test .\tests\PetHotel.Tests.Integration\PetHotel.Tests.Integration.csproj --no-build --filter 'FullyQualifiedName~M7BusinessBrowserFixtureTests'
npm --prefix .\tests\e2e ci
node .\tests\e2e\m7-business-browser.cjs $env:M7_REOPEN_BROWSER_FIXTURE
Remove-Item Env:M7_REOPEN_BROWSER_FIXTURE
~~~

## J. Lệnh dành cho Human

Chỉ áp dụng migration lên Development hoặc Staging sau khi kiểm tra đúng máy chủ, tên database và kết quả suite SQL.

### Development

~~~powershell
Set-Location -LiteralPath 'D:\PetHotel\PetHotel'
$env:DOTNET_ENVIRONMENT = 'Development'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__PetHotelDb = 'Server=lpc:(local);Database=PetHotel;Integrated Security=True;TrustServerCertificate=True'
$infra = '.\src\PetHotel.Infrastructure\PetHotel.Infrastructure.csproj'
$web = '.\src\PetHotel.Web\PetHotel.Web.csproj'

dotnet ef migrations list --project $infra --startup-project $web --context AppDbContext --no-build
dotnet ef migrations has-pending-model-changes --project $infra --startup-project $web --context AppDbContext --no-build
dotnet ef database update 20261127141000_AddM7BusinessReporting --project $infra --startup-project $web --context AppDbContext --no-build
dotnet run --project $web --no-build --no-launch-profile --urls http://127.0.0.1:5080
~~~

Trong PowerShell khác, dùng Invoke-RestMethod 'http://127.0.0.1:5080/health/live' và Invoke-RestMethod 'http://127.0.0.1:5080/health/ready'. Đăng nhập qua ba tài khoản thuộc đúng vai trò rồi mở /Home/Admin, /Home/Staff, /Home/Customer. Từ Admin vào Quản trị kinh doanh để thử công bố giá, tạo đơn, kiểm tra bảng kê, ghi chi phí, mở báo cáo và CSV.

### Staging

~~~powershell
Set-Location -LiteralPath 'D:\PetHotel\PetHotel'
$env:DOTNET_ENVIRONMENT = 'Development'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__PetHotelDb = 'Server=lpc:(local);Database=PetHotel;Integrated Security=True;TrustServerCertificate=True'
$infra = '.\src\PetHotel.Infrastructure\PetHotel.Infrastructure.csproj'
$web = '.\src\PetHotel.Web\PetHotel.Web.csproj'
$script = Join-Path $env:TEMP 'mypet-m7-staging.sql'

dotnet ef migrations script 0 20261127141000_AddM7BusinessReporting --idempotent --project $infra --startup-project $web --context AppDbContext --no-build --output $script
sqlcmd -S 'lpc:(local)' -d 'PetHotel_Staging' -E -C -b -Q 'SELECT DB_NAME(); SELECT TOP (8) MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId DESC;'
# Đọc script nếu cần soát thay đổi. Dùng quy trình hiện hữu để cập nhật Staging.
Remove-Item Env:ConnectionStrings__PetHotelDb
Remove-Item Env:ASPNETCORE_ENVIRONMENT
Remove-Item Env:DOTNET_ENVIRONMENT
.\tools\Initialize-MyPetStaging.ps1
sqlcmd -S 'lpc:(local)' -d 'PetHotel_Staging' -E -C -b -Q 'SELECT DB_NAME(); SELECT TOP (8) MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId DESC;'
.\tools\Start-MyPetStaging.ps1
~~~

Log trên máy Human xác nhận `STAGING_SCHEMA_READY: 20261127141000_AddM7BusinessReporting`, `STAGING_ADMIN_EXISTS` và `STAGING_DATABASE_SETUP_OK`. Cần xác minh Web sau khi khởi động qua http://127.0.0.1:8081/health/ready.

### Commit nhánh M7

~~~powershell
Set-Location -LiteralPath 'D:\PetHotel\PetHotel'
if ((git branch --show-current) -ne 'feature/M7-BUSINESS-REVENUE-INTELLIGENCE') { throw 'Cần ở đúng nhánh M7.' }
git status --short
git diff --check
git add -- src/PetHotel.Infrastructure src/PetHotel.Web tests/PetHotel.Tests.Unit tests/PetHotel.Tests.Integration tests/e2e/m7-business-browser.cjs database/GrantMyPetStagingRuntime.sql tools/Test-M1BookingLocal.ps1 docs/qa/M7-REOPEN-HANDOVER-20261127.md
git diff --cached --stat
git commit -m "feat(m7): add business pricing, operating costs and revenue reporting"
git rev-parse HEAD
git status --short --branch
~~~

## K. Các quyết định và giới hạn cần lưu ý

- Kỳ lưu trú qua nhiều biểu giá giữ giá theo ngày nhận bé. Dịch vụ bổ sung theo ngày hẹn, riêng dịch vụ theo đêm lấy mốc bắt đầu. Giá Spa theo ngày và giờ hẹn đã chọn. Nếu đổi giá trước khi khách gửi yêu cầu, hệ thống yêu cầu xem lại.
- Giá trị bình quân và biến động số lượt nói về đơn đã thực hiện. Báo cáo không suy ra tác động nhân quả của chương trình.
- Ca Spa dùng năng lực quản trị hiện có và dữ liệu ca đã ghi. Phiếu bảo trì bị hủy trước khi diễn ra không làm giảm sức chứa.
- Lãi và biên lãi cần tháng chốt. Chưa đủ căn cứ phân bổ thì chỉ kết luận ở cấp toàn cơ sở khi sổ chi phí đã hoàn tất.
- Cần xác minh luồng web trên database đích với cấu hình tích hợp của môi trường nghiệm thu. Bằng chứng Chrome dùng bộ dữ liệu của kiểm thử UI.

## L. Kết luận

**Suite SQL M7 đạt 19/19.** M7 vẫn ở trạng thái **RETURN TO DEVELOPMENT** vì các hạng mục phân tích biến động giá tại CP08 và giữ chân khách hàng tại CP09 còn mở. Baseline M8 tiếp tục chờ Human nghiệm thu M7.
