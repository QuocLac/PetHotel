# MyPet · Khảo sát nghiệp vụ và nghiệm thu luồng khách hàng

## Giá lưu trú

AEON Petemo công bố giá theo giờ từ 50.000–150.000 đồng và giá theo ngày từ 200.000–1.000.000 đồng/phòng. Siêu Pet công bố giá theo ngày theo cân nặng. Hai ví dụ cho thấy cơ sở có thể công bố hai đơn giá riêng hoặc chỉ bán theo ngày. Bảng giá theo ngày của từng cơ sở chưa đủ để suy ra mốc giao nhận 24 giờ. [AEON Petemo](https://corp.aeon.com.vn/ban-tin-aeon-viet-nam/aeon-petemo/) · [Siêu Pet](https://sieupet.com/trong-giu-thu-cung.html)

FLUFFY Pet Hotel ở TP.HCM niêm yết giá qua đêm theo cân nặng và giá giữ theo giờ, nửa ngày và cả ngày. MyPet dùng cùng một form lưu trú cho mọi thời lượng. Khách chọn ngày giờ gửi và đón. Giờ đón gợi ý theo giờ gửi và có thể thay đổi. [FLUFFY Pet Hotel](https://www.fluffy.vn/en/pet-hotel/)

| Thời lượng | Giá phòng MyPet |
|---|---|
| Dưới 24 giờ | Giá giờ nhân thời lượng thực tế, tối đa bằng giá một ngày |
| Từ 24 giờ | Giá ngày nhân tổng số phút rồi chia 1.440. Phần lẻ dùng cùng tỷ lệ giá ngày |

Ví dụ minh họa với giá 200.000 đồng mỗi 24 giờ. Từ 10h ngày 26/11 đến 8h ngày 28/11 là 46 giờ.

| Thời lượng | Tiền phòng |
|---|---:|
| 24 giờ | 200.000 đồng |
| 44 giờ | 366.667 đồng |
| 46 giờ | 383.333 đồng |
| 48 giờ | 400.000 đồng |

MyPet dùng giá đêm hiện có làm giá mỗi 24 giờ. Giá giờ do quản trị công bố theo bậc cân nặng hoặc tự tính bằng giá ngày chia 24 khi để trống. Nếu có giá thêm bé ở cùng, đơn giá giờ của bé thêm áp dụng cùng tỷ lệ với giá ngày của bé đó. Đơn đã gửi giữ công thức tại thời điểm báo giá. Báo giá mới hiển thị đơn giá, thời lượng và thành tiền trước khi khách gửi yêu cầu.

Phòng được xét trùng theo khoảng gửi và đón. Khi hai yêu cầu cùng nhắm vào một phòng, MyPet kiểm lại lịch khi xác nhận hoặc đổi lịch. Ngày có bảo trì chặn đặt phòng.

## Những câu khách cần được giải đáp trong đơn

| Khách hỏi | Câu trả lời trong luồng |
|---|---|
| Tại sao tôi gửi yêu cầu mà chưa thấy nút trả tiền? | MyPet xác nhận phòng trước, rồi mục Chi phí và thanh toán hiển thị khoản đến hạn. Khách xem tổng giá dự kiến, ưu đãi và điều kiện cọc trước khi gửi. |
| Tôi đặt cọc ở đâu? | Mở chi tiết kỳ lưu trú, chọn Đặt cọc qua VNPay. Cổng VNPay mở theo số tiền của đơn và đưa khách về lại giao dịch trong đơn. Tiền cọc được trừ khỏi số phải trả. |
| Quay về MyPet rồi mà sao chưa thấy đã trả? | Dòng giao dịch hiển thị đang chờ cho đến khi MyPet xác minh kết quả từ VNPay. Khách có thể kiểm tra trạng thái trong đơn và đọc thời điểm, số tiền, phương thức, mã giao dịch khi có. |
| Tôi cần đổi lịch hoặc thêm dịch vụ? | Trong chi tiết đặt chỗ, chọn tác vụ tương ứng. Khách xem lịch và chênh lệch chi phí dự kiến trước khi gửi, sau đó đọc phản hồi của MyPet ngay trong đơn. |
| Nếu muốn hủy thì sao? | Mở form hủy, chọn lý do hoặc điền mục Khác. Đơn lưu trú hiển thị kết quả xử lý yêu cầu và khoản đã trả. Lịch Spa độc lập có form xác nhận hủy riêng. |
| Spa sẽ thu tiền khi nào? | Lịch Spa riêng hiển thị số phải trả sau khi chốt các dịch vụ thực hiện. Dịch vụ đề xuất thêm có giá để khách duyệt. Spa gắn với lúc lưu trú được thanh toán cùng đơn lưu trú. |
| Tôi chọn Google thì đi đâu? | Khách chọn tài khoản tại Google. Tài khoản mới hoàn tất hồ sơ MyPet; tài khoản đã liên kết quay lại bước hợp lệ mà khách đang thực hiện. |
| Mây hiểu tôi đang ở bước nào? | Mây lấy ngữ cảnh từ trang và phần khách tương tác. Hội thoại hiển thị tin của khách và câu trả lời riêng, báo khi đang trả lời và hỗ trợ gửi lại khi có lỗi. |

Cách đưa khách từ đơn vào cổng dựa trên checkout của TMDT_LT. VNPay phân biệt chuyển hướng trình duyệt về đơn, thông báo máy chủ và truy vấn trạng thái. Môi trường phát triển dùng VNPay Sandbox đã cấu hình, với truy vấn đã ký khi cổng trả về localhost. Khoản Sandbox được trình bày trong đơn của khách và hạch toán thu thực tế dùng sổ riêng. [TMDT_LT](https://github.com/QuocLac/TMDT_LT/blob/stabilize-lac12/Controllers/CheckoutController.cs) · [VNPay PAY](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html) · [VNPay QUERYDR](https://sandbox.vnpayment.vn/apis/docs/truy-van-hoan-tien/querydr%26refund.html)

## Điều kiện nghiệm thu trên dữ liệu MyPet

- Migration 20261126034534_AddTimedRoomStays thêm thời điểm đón theo lịch và cột giá giờ. Cơ sở dữ liệu của bản đang chạy cần có migration này để tra chỗ trống và lưu lịch gửi đón theo giờ.
- Xác minh trên SQL Server hai lịch trùng và hai lịch nối tiếp cùng phòng, đặt qua đêm với lịch giờ, thay đổi giá sau báo giá, đổi lịch, nhận và trả bé. Xác minh thanh toán qua VNPay sandbox trên đơn mới, gồm thành công, hủy và giao dịch chờ.
- Xác minh Google với callback đã đăng ký, email trên Mailtrap và câu trả lời Gemini với cấu hình đang dùng.
