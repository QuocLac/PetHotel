# Rà soát quy trình lưu trú G04

## Điều kiện và cách xử lý

| Bước | Điều kiện thực thi |
|---|---|
| Đặt chỗ | Báo giá theo danh sách bé, nửa khoảng ngày lưu trú và giá nguyên đồng. Hiển thị mức cọc trước khi chấp thuận. Gửi lại cùng khóa biểu mẫu trả về đơn cũ. Yêu cầu mới có cùng bé và giao ngày với đơn chờ duyệt, đã xác nhận hoặc đang lưu trú bị từ chối. |
| Xác nhận | Khóa nghiệp vụ lịch phòng, kiểm tra lịch của từng bé, phòng, nhân viên và giá đã chấp thuận. Khi xác nhận thành công, đóng các yêu cầu chờ trùng lịch cũ, cập nhật từng bé và ghi lịch sử trong cùng giao dịch. Đơn đã có giao dịch cần đối soát trước. |
| Nhận bé | Kiểm tra ngày, phòng, tình trạng, thuốc, vaccine và cọc đã xác nhận. Nhân viên phụ trách có thể thu phần cọc còn thiếu tại quầy. |
| Quyết toán | Tổng phí và số tiền thu thực nằm trong một bảng. Cọc được tính vào khoản đã trả. Chuyển khoản chờ đối soát và giao dịch mô phỏng hiển thị riêng. |
| Trả từng bé | Nhân viên phụ trách kiểm tra người nhận, tình trạng, thuốc, vật dụng và quyết toán. Sau khi lưu biên bản, không tạo thêm lần bàn giao nếu gửi lại. Đơn chỉ hoàn tất khi tất cả bé không hủy đã trả. Phòng chuyển chờ vệ sinh sau khi bé cuối cùng rời phòng. |

Mức cọc Development là **30% tổng giá khách chấp thuận**, làm tròn lên nguyên đồng và lưu trên đơn. Thu cọc trước hoặc khi nhận bé. Giá và mức cọc đã xác nhận của các đơn cũ được bảo toàn. Hai nguồn tham khảo mô tả cách tính cọc theo tỷ lệ, khấu trừ tiền cọc lúc trả bé và quyết toán tại quầy. Điều kiện hủy, thời hạn giữ chỗ, phụ phí và chính sách pháp lý của từng cơ sở có phạm vi riêng. [FLUFFY Pet Hotel](https://www.fluffy.vn/delivery-payment-returns/) · [PetSmart PetsHotel](https://s7d2.scene7.com/is/content/PetSmart/PetsHotel-PSA-2023_English)

## Mã nghiệp vụ

- SQL cấp mã mới cho nhân viên `STF`, booking `BK`, hồ sơ thú cưng `PET`, khoản thu `PAY`, hoàn tiền `REF`, sự cố `INC` và phiếu hỗ trợ `HLP`. Tiền tố nhân viên, booking và thú cưng theo mẫu từ từ điển dữ liệu. `HLP` giữ hậu tố ngẫu nhiên 12 ký tự như quy tắc hiện hành.
- Khóa chống gửi lặp booking độc lập với mã booking. Mã cũ vẫn tra cứu được. Hiệu chỉnh mã nhân sự có lý do và nhật ký tiếp tục dùng quy trình hiệu chỉnh đã duyệt.
- Mã cấu hình như mã phòng thực tế, mã khuyến mại và tham chiếu trên sao kê được nhập theo nghiệp vụ tương ứng. [Từ điển dữ liệu](https://github.com/QuocLac/PetHotel/blob/governance/v2-active/docs/architecture/DBA-001_DATA_DICTIONARY_v1_1.md)

## Phạm vi kiểm thử

Suite `G04` dựng LocalDB riêng để kiểm tra mã tự sinh, yêu cầu trùng, đóng yêu cầu cũ, cọc, thu từng phần, phân quyền, trả hai bé cùng phòng và đổi trạng thái vệ sinh. Migration cũng đóng yêu cầu trùng lịch cũ nếu đơn chờ chưa phát sinh giao dịch, kèm lịch sử. Hạ migration giữ các trạng thái nghiệp vụ đã ghi.

Trả trước ngày dự kiến được chuyển điều phối để xử lý giá và đêm phòng. Phụ thu trả muộn, xử lý bé không tới, đổi lịch và hoàn tiền thuộc luồng ngoại lệ cần hoàn thiện riêng.
