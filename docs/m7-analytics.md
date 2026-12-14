# M7 Dashboard & Analytics

Sau đăng nhập, mỗi trang tổng quan có lối vào màn hình theo vai trò.

| Vai trò | Thông tin ưu tiên | Mở chi tiết |
|---|---|---|
| Customer | Bé đang được chăm sóc, cập nhật cuối đã chia sẻ và các việc cần làm | Kỳ lưu trú, lịch Spa, nhật ký, thông báo, đánh giá và hỗ trợ |
| Staff | Sự cố và ca đang chăm sóc được giao, lịch đón/trả, tin nhắn chưa đọc | Hàng đợi công việc, hồ sơ được giao, ca Spa và hội thoại |
| Admin | Giá trị đã bàn giao, dòng tiền, khoản phải thu và vận hành | Sổ giao dịch, hồ sơ đơn, phòng/bảo trì, đánh giá, hỗ trợ và CSV |

## Cách đọc số liệu

Kỳ dùng giờ Việt Nam (UTC+7), ngày đầu và ngày cuối đều được chọn. Truy vấn dùng đầu kỳ bao gồm và đầu ngày kế tiếp loại trừ. Kỳ tùy chọn tối đa 366 ngày. So sánh dùng kỳ ngay trước đó có cùng số ngày. Nếu kỳ trước bằng 0, phần trăm thay đổi không có giá trị.

| Chỉ số | Nguồn và thời điểm ghi nhận |
|---|---|
| Giá trị dịch vụ đã hoàn thành | Tổng cuối của Booking đã check-out và Spa độc lập có bàn giao, theo giờ bàn giao. Giá trị Spa kèm kỳ lưu trú nằm trong đơn lưu trú. Các dòng phí bổ sung và chiết khấu chỉ là phần phân tích của tổng đó. |
| Thực thu và đã hoàn | PaymentTransaction/RefundTransaction có trạng thái thành công, ngoài SANDBOX và đã đối soát hoặc không yêu cầu đối soát, theo PaidAtUtc/RefundedAtUtc. GroomingPayment độc lập theo ConfirmedAtUtc. Bản ghi thiếu giờ xác nhận xuất hiện trong cảnh báo, không được xếp vào ngày tạo. |
| Thu ròng | Thực thu trừ đã hoàn. Giá trị dịch vụ và khoản cọc không cộng thêm vào dòng tiền. Hiện chưa có nguồn chi phí quản trị đáng tin cậy để công bố lợi nhuận. |
| Còn phải thu | Số dư hiện tại theo đơn tạo trong kỳ, lấy khoản phải trả trừ các khoản thu đã ghi nhận rồi cộng hoàn đã thực hiện. Phần âm được đưa về 0 cho từng đơn. Kết quả không đại diện số dư lịch sử. |
| Chờ đối soát, hoàn đang xử lý | Trạng thái hiện tại của giao dịch tạo trong kỳ. Khoản hoàn chưa hoàn tất tách khỏi dòng tiền. |
| Trạng thái đơn, tỷ lệ hủy | Đơn/lịch hẹn tạo trong kỳ, theo trạng thái hiện tại. Tỷ lệ hủy bằng số đã hủy chia tổng số đơn/lịch hẹn trong nhóm. |
| Giờ phòng thực dùng | StayRecord giao với kỳ và giờ hiện tại, gộp khoảng chồng lấn trong cùng phòng. Cả lưu trú theo giờ và qua đêm dùng thời gian thực. |
| Tỷ lệ sử dụng phòng | Giờ thực dùng chia giờ có thể khai thác. Công suất dựa trên RoomCapacityEvent từ thời điểm ghi baseline; chỉ tính tử số và mẫu số trong cùng phạm vi đo, ghi rõ kỳ đo một phần. Loại trừ thời gian phòng thực tế ngừng khai thác; vệ sinh thông thường không làm giảm công suất thiết kế. Không suy diễn lịch sử trước baseline. |
| Khách quay lại | Số khách có bàn giao dịch vụ trong kỳ và ít nhất một lần bàn giao trước đầu kỳ, chia số khách đã dùng dịch vụ trong kỳ. Hồ sơ mới dùng CustomerProfile.CreatedAtUtc và là chỉ số toàn hệ thống. |
| Spa và khung giờ đón | Dòng dịch vụ đã thực hiện của lịch đã bàn giao, thời lượng spa theo StartedAtUtc đến WorkEndedAtUtc. Khung giờ đón dựa trên lần tiếp nhận thực tế. |
| Đánh giá | Cùng điều kiện công khai với trang đánh giá, theo thời điểm công bố. Nhóm 4–5 sao và 1–2 sao cùng nằm trong mẫu số. Báo cáo, ẩn và thu hồi hiển thị riêng. |
| Hỗ trợ | Yêu cầu tạo trong kỳ và số giải quyết theo thời điểm giải quyết. Thời gian phản hồi lấy tin đầu tiên của Staff hoặc Admin. Thời gian giải quyết cần ResolvedAtUtc. Hiển thị kích thước mẫu cùng trung vị và trung bình. |

CSV và bảng chi tiết dòng tiền dùng cùng điều kiện chọn giao dịch. Chi tiết mở theo ngày xác nhận, dịch vụ, và phân trang trên server. Customer chỉ đọc dữ liệu sở hữu, Staff theo phân công hiện tại, và Admin cần vai trò đang hiệu lực cho cả dashboard lẫn export. Nội dung chăm sóc chỉ lấy bản ghi đã đánh dấu cho khách xem.

Các trang chính sách đọc nội dung và phiên bản đã công bố. Giao diện hiển thị ngày phê duyệt khi có dữ liệu. Luồng consent và nội dung pháp lý của từng phiên bản giữ nguyên.

## Tham chiếu UX

MoeGo Insights dùng trang tổng quan cho quyết định nhanh và báo cáo riêng cho lọc/đối chiếu. M7 dùng cùng nguyên tắc luồng tổng quan → dữ liệu theo ngày → hồ sơ nguồn. [MoeGo Insights](https://help.moego.pet/en/articles/14190547-moego-insights-overview)

Đồ thị có nhãn, đơn vị, đường phân biệt và số liệu dạng bảng. [W3C WAI](https://www.w3.org/WAI/tutorials/images/complex/)

## Kiểm chứng

Các bài M7 nằm trong Analytics của Unit và Integration. Chạy bản kiểm thử mặc định trước khi dùng cấu hình SQL cô lập. M7 bổ sung đường đọc/giao diện và hai migration AddM7LiveChat, AddM7RoomCapacityHistory. Human xác minh và áp dụng migration còn thiếu trên đúng database; không tự động migrate lúc Web khởi động.

Môi trường có LocalDB có thể chạy nhóm Dashboard cùng SQL regression M6.1 bằng PowerShell ở thư mục repo.

~~~powershell
.\tools\Test-M1BookingLocal.ps1 -Suite M7
~~~
