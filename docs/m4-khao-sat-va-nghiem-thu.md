# MyPet M4 · Khảo sát và nghiệm thu quy trình lưu trú

Ngày khảo sát 22/11/2026. Phạm vi gồm BOOK-04, BOOK-05, BOOK-06, PROMO-01 và màn hình thanh toán theo đơn cho Customer, Staff và Admin.

## Khảo sát

| Nguồn | Quy trình quan sát được | Áp dụng cho MyPet |
|---|---|---|
| FLUFFY Pet Hotel, Việt Nam | Công bố mức cọc, thời hạn giữ phòng và cách phân biệt cọc đến đúng hạn với giao dịch đến muộn. Mã chuyển khoản gắn với booking. Cọc được trừ khi đón bé. | Công bố khoản cọc và cách chuyển trước form khai báo. Hiển thị giờ hạn nếu đã được ghi trên đơn. Phương án cọc trễ, thời hạn và mức giữ cọc cần quyết định riêng. [Chính sách FLUFFY](https://www.fluffy.vn/delivery-payment-returns/) |
| PetSmart PetsHotel | Khách xem giá dịch vụ trước khi gửi bé. Lịch và thời điểm đón ảnh hưởng khoản phải trả. Quyết toán khi kết thúc kỳ lưu trú. | Chốt số lượng dịch vụ thực hiện và kết luận phụ thu dựa trên thời điểm thực tế. Staff xem trạng thái trên chính ca. [Thỏa thuận PetsHotel](https://s7d2.scene7.com/is/content/PetSmart/PetsHotel-PSA-2023_English) |
| Rover | Thay đổi lịch, dịch vụ và giá trong chính booking. Chủ nuôi xem và xác nhận thay đổi. Hoàn tiền liên quan đến điều kiện đã áp dụng và phương thức đã trả. | Khi đổi ngày, trình bày lại từng dòng chi phí, giữ số đã thực nhận và hồ sơ ban đầu. Chỉ kết luận hoàn khi có quyết định và thực chi đã xác nhận. [Đổi booking](https://support.rover.com/hc/en-us/articles/115005121123-How-do-I-modify-a-booking) · [Hủy và hoàn tiền](https://support.rover.com/hc/en-us/articles/203405024-How-do-I-cancel-a-booking-and-receive-a-refund) |
| Baymard | Tổng phải hiện trước khi điền thông tin thanh toán. Nút mô tả kết quả của thao tác. | Tiến trình theo ca cho biết bước tiếp theo. Màn hình phân biệt tổng giá, cọc còn thiếu, khoản chờ xác nhận và số còn lại sau khi đủ cọc. [Payment UX](https://baymard.com/blog/payment-ux) |
| Luật Bảo vệ quyền lợi người tiêu dùng, Điều 37–38 | Giao dịch từ xa phải cung cấp thông tin về giá, phí phát sinh, cách tính, phương thức, thời hạn thanh toán, điều kiện và quy trình xử lý. Hợp đồng đã xác nhận cần có cách xem lại và tải về. Điều 38 còn quy định xử lý trong những trường hợp thông tin cung cấp thiếu hoặc sai. | Lưu điều kiện và bảng giá lúc khách gửi yêu cầu, cho chính chủ xem và tải lại. MyPet còn cần duyệt nội dung hợp đồng, thông tin pháp nhân và chính sách trước khi áp dụng giao dịch từ xa thật. [Công báo Luật 19/2023/QH15](https://datafiles.chinhphu.vn/cpp/files/vbpq/2023/7/luat19_2023.pdf#page=28) |
| NAPAS | VietQR cung cấp dữ liệu để khởi tạo chuyển khoản. | M4 nhận thông tin tài khoản đã xác minh từ cấu hình. Kết quả đối soát vẫn do Admin xác nhận theo sao kê. [NAPAS 247](https://www.napas.com.vn/dich-vu-chuyen-tien-nhanh-napas-247) |

Các tỷ lệ, phí, thời hạn và quy tắc hoàn của từng đơn vị trên được dùng để so sánh cách công bố. Điều kiện MyPet đang thực thi trong Development gồm cọc 30% nguyên đồng trước khi tiếp nhận, thanh toán thủ công, quyết toán trước bàn giao và các quy tắc giá đã được công bố trong dữ liệu môi trường tương ứng.

## Đánh giá bản M4 ban đầu và thay đổi

| Phạm vi | Khoảng trống ở bản đầu | Luồng sau khi chỉnh |
|---|---|---|
| Thu cọc và chuyển khoản | Màn hình lấy toàn bộ dư nợ làm thông tin chính. Mục đích mặc định có thể lệch số tiền điền sẵn. Một khoản chuyển đang chờ gắn mục đích tổng chi phí vẫn có thể dẫn đến yêu cầu thu cọc thêm. | Trước khi nhận bé, đưa cọc cần thu lên đầu và giữ tổng giá bên dưới. Khoản đang chờ được tính vào giới hạn có thể thu, còn sổ tiền thực nhận chỉ thay đổi khi đã xác nhận. Có đường lấy thông tin tài khoản nhận trước khi chuyển. |
| BOOK-04 đổi ngày | Đơn có dịch vụ hoặc ưu đãi bị chuyển xử lý thủ công dù có thể tính lại. Bảng kê mới không hiển thị từng dòng. | Chuyển ngày hẹn dịch vụ theo ngày tương đối của kỳ lưu trú. Tính lại số đêm, giá, phí và mã đang áp dụng. Khách xem bảng kê mới, Admin kiểm tra lại điều kiện và lịch phòng trước khi duyệt. Dòng cũ và điều kiện gốc được lưu. Nếu ưu đãi mất điều kiện, đơn vị giá đổi hoặc lịch dịch vụ bị loại khỏi kỳ mới, MyPet cần thống nhất lại với khách. |
| BOOK-04 hủy và hoàn | Hồ sơ đã duyệt có thể treo nếu thực chi không thành công. | Ghi thất bại có lý do, giữ dấu vết, cho lập hồ sơ mới sau đối soát. Tổng đã hoàn chỉ lấy từ các phiếu đã xác nhận thực chi. Hạn mức hoàn bám khoản gốc và số còn có thể hoàn. |
| BOOK-05 dịch vụ theo bé | Một dòng nhiều đơn vị chỉ có kết quả làm đủ hoặc hủy. Dịch vụ theo đêm chưa thể yêu cầu bổ sung giữa kỳ. | Chốt số lượng thực hiện và đơn giá đã chấp thuận. Dòng báo giá cũ được giữ khi thay bằng dòng thực hiện. Khách có thể yêu cầu dịch vụ theo đêm từ ngày chọn đến hết đêm cuối trong kỳ đang lưu trú. Trùng dịch vụ theo bé hoặc theo đêm được kiểm tra. |
| BOOK-06 giờ nhận và trả | Mức dự kiến có thể chưa được xử lý dù bé cuối đã bàn giao. Quy tắc có thể thay đổi sau khi duyệt. | Lưu căn cứ báo giá giờ. Admin ghi giờ thực tế và kết luận có phí hoặc không phát sinh. Đối chiếu giữ mức tối đa đã chấp thuận. Bàn giao bé cuối chờ kết quả của khoản đã duyệt. Ngoài báo giá, Admin ghi căn cứ quyết định điều phối để chốt hồ sơ. Quyết định này giữ nguyên bảng kê. |
| PROMO-01 | Điều kiện về trần giảm và thời hạn thiếu trên báo giá. Đổi ngày có thể bị giới hạn lượt do chính booking giữ mã. | Hiện trần giảm, giới hạn theo khách, giờ hết hạn và quy tắc ngày lễ. Khi tái báo giá, lượt của chính booking được loại khỏi số lượt cạnh tranh. Mức giảm cũ vẫn có trong bảng kê gốc. |
| Tiến trình giao dịch | Customer, Staff và Admin phải ghép thông tin từ số dư, lịch sử và trạng thái booking. | Một thanh tiến trình dùng chung cho từng đơn gồm Xác nhận đơn, Tiền cọc, Quyết toán và Bàn giao. Admin có lối vào đối soát, Staff biết điều kiện bàn giao và khách biết bước tiếp theo. Đơn hủy hiển thị tiến trình đóng đơn và khoản hoàn nếu có. |

## Hành trình của bé và giờ hẹn

FLUFFY dùng giờ gửi và giờ đón đã hẹn để sắp xếp chăm sóc trước bàn giao. Rover Cards cho chủ nuôi xem các hoạt động cụ thể như ăn, uống và vận động. MyPet áp dụng hai cách trình bày này vào màn Hành trình của bé. Người dùng mở từ danh sách lưu trú và chuyển giữa các bé. Mỗi lộ trình hiển thị giờ tiếp nhận và bàn giao thực tế từ hồ sơ lưu trú, cùng tối đa bốn ghi nhận gần nhất theo quyền. [FLUFFY](https://www.fluffy.vn/pet-hotel/faq/) · [Rover Cards](https://support.rover.com/hc/en-us/articles/211573246-What-are-Rover-Cards-and-how-do-I-send-them)

- Trước khi nhận bé đầu tiên, đồng hồ theo giờ gửi đã xác nhận. Khi có bé đang lưu trú, đồng hồ chuyển sang giờ đón. Nếu thiếu giờ, trang hiển thị ngày và trạng thái chờ xác nhận. Khi qua giờ hẹn, trang chờ mốc thực tế từ MyPet. Backend vẫn quyết định các điều kiện để tiếp nhận và bàn giao.
- Customer xem ghi nhận đã chia sẻ và mở nhật ký có ảnh của từng bé. Staff phụ trách xem ghi nhận nội bộ và vào đúng ca chăm sóc hoặc bàn giao. Admin xem các mốc để điều phối và dùng quy trình ghi lý do khi mở hồ sơ chăm sóc.
- Có thể đổi bé bằng chạm, vuốt hoặc bàn phím. Đường nối các mốc và hiệu ứng chuyển bé tôn trọng cài đặt giảm chuyển động. Đồng hồ có nút tạm dừng và dùng giờ Việt Nam. [WCAG 2.2.2](https://www.w3.org/TR/WCAG22/#pause-stop-hide)

## Đưa vào môi trường Development

Migration mới là `20261122223000_CompleteBookingSettlement`. Migration bổ sung dữ liệu đối chiếu giờ và số lượng thực hiện, giữ tương thích với đơn cũ có giá trị rỗng. Sau khi có dữ liệu mới, hạ migration cần kế hoạch giữ lịch sử.

```powershell
dotnet ef database update 20261122223000_CompleteBookingSettlement --project src/PetHotel.Infrastructure --startup-project src/PetHotel.Web --context AppDbContext --configuration Release --connection $m4DevelopmentConnection -- --environment Development
.\tools\Test-M1BookingLocal.ps1 -Suite M4
```

Chỉ điền các khóa `Payments:ManualTransfer:Bank`, `AccountNumber`, `AccountHolder` và đặt `Verified=true` sau khi MyPet xác minh tài khoản nhận ở môi trường tương ứng. Khi chưa xác minh, trang hướng dẫn thu tại quầy hoặc liên hệ MyPet. Người đã chuyển vẫn có thể khai báo để Admin kiểm tra.

## Kịch bản nghiệm thu

| Kịch bản | Kết quả cần thấy |
|---|---|
| Hai bé ở chung 2 đêm | Từng dòng có số đêm, đơn giá mỗi đêm và tổng đúng. Xác nhận đơn không tự thu tiền. |
| Gửi cọc bằng chuyển khoản | Mốc cọc chờ đối soát trên cả ba vai trò. Staff vẫn thấy phần thực thu chính xác, Admin mở hàng đợi và khách thấy bước chờ xác nhận. Mức có thể thu loại phần đã chờ đối soát. |
| Đã cọc, đổi lịch có dịch vụ và ưu đãi | Xem lại từng dòng, phần chênh lệch và tiền đã nhận. Lịch phòng cũ được giải phóng sau duyệt. Lượt ưu đãi vẫn thuộc cùng đơn. |
| Dịch vụ thực hiện một phần | Thu theo số lượng đã thực hiện. Gửi lại cùng kết quả không tạo dòng chi phí thứ hai. |
| Có đề nghị trả muộn đã duyệt | Bàn giao bé cuối phải qua đối chiếu giờ. Nếu khách đến trong giờ tiêu chuẩn, hồ sơ ghi kết luận không phát sinh. Nếu có phí, đối chiếu tới số thực tế và mức đã chấp thuận. |
| Hủy sau khi đã thu tiền | Tiến trình chuyển qua hồ sơ hoàn. Duyệt hồ sơ và xác nhận thực chi là hai bước. Thực chi thất bại giữ nguyên sổ đã nhận và có thể lập phiếu mới. |
| Tra bản điều kiện | Chính chủ xem và tải bản theo thời điểm chấp thuận. Cùng đơn sau đổi ngày vẫn giữ bản gốc. |
| Hai bé trả khác thời điểm | Trang của bé đầu có giờ bàn giao thực tế. Đồng hồ hẹn đón vẫn hiện cho ca còn bé lưu trú. Trang chuyển sang đã bàn giao tất cả sau khi Staff xác nhận bé cuối. |

Trước khi áp dụng với khách thật, MyPet cần quyết định thời hạn giữ chỗ và cách xử lý cọc trễ, mốc đổi/hủy theo thời điểm, ngoại lệ ngày lễ, thời gian đối soát và thực chi, người được duyệt hoàn độc lập, và cách đóng ca khi có tranh chấp phụ thu ngoài mức đã chấp thuận. Trong M4, các khoản này không được tự suy ra từ thông lệ của đối thủ.
