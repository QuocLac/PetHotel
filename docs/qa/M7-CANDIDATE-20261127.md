# M7 — Kết quả kiểm thử bản ứng viên · 27/11/2026

- Baseline M6.1 `a21d84ad96ea23b6b2abe1fdd0b956cdfad7f16c`.
- Source đã kiểm thử `5c40da0b7b0b2e28a72ee9f5df712587d40ad299`.
- Nhánh `feature/M7-ANALYTICS-PRODUCT-EXPERIENCE`.
- Trạng thái **chờ đối soát SQL và UAT**.

| Hạng mục | Kết quả |
|---|---|
| Build Web / Infrastructure Release | PASS, 0 cảnh báo, 0 lỗi |
| Unit | 435 PASS · 0 FAIL · 0 SKIP |
| Integration mặc định | 628 PASS · 0 FAIL · 151 SKIP |
| Chrome headless | 12/12 tổ hợp vai trò và viewport |
| EF Core model snapshot | Không có thay đổi model chờ migration |
| SQL cô lập trên LocalDB | Chưa chạy. Môi trường kiểm thử bị từ chối kết nối và truy cập cấu hình instance. |
| UAT dữ liệu thật và provider | Chưa có bằng chứng đầy đủ |

Các bài xUnit chạy trong cùng tiến trình vì VSTest cần kết nối loopback mà môi trường hiện tại chặn. Kết quả tính theo lượt hồi quy cuối cùng. Lượt chạy theo nhóm thanh toán, chính sách và Analytics dùng để kiểm tra bản sửa và nằm trong tổng hồi quy.

Chrome kiểm các trang Razor của ba vai trò bằng dữ liệu fixture ở 1440×1000, 1280×720, 820×1180 và 390×844. Các bước gồm kiểm tràn ngang, menu hồ sơ bằng hover/bàn phím/chạm, Escape trả focus, đọc bảng dòng tiền Admin bằng bàn phím, đường dẫn tới chi tiết, và đóng rồi mở lại Mây trên mobile.

Hồi quy phát hiện phần đánh giá tùy chọn có thể làm trang chi tiết lưu trú trả 503 khi kho đánh giá mất kết nối. Bản sửa giữ trang chi tiết và thanh toán hoạt động trong tình huống kho đánh giá riêng bị lỗi. Điều chỉnh trang chính sách giữ đường dẫn phiên bản cũ và nội dung đã chấp thuận.

## Đối soát tiếp bằng bản cài LocalDB

Chạy từ thư mục repo trên nhánh M7. Script tạo instance `PetHotelQa_*` riêng cho SQL Analytics và hồi quy M6.1.

~~~powershell
.\tools\Test-M1BookingLocal.ps1 -Suite M7
~~~

Việc đối soát cần kiểm giá trị giao dịch, nguồn dữ liệu thực và quyền trên SQL. Kiểm thử trực tiếp checkout, đánh giá, chat, tải ảnh, kết nối lại và chuyển từ Mây sang nhân viên vẫn cần môi trường UAT có dịch vụ vận hành. Định nghĩa chỉ số và giới hạn dữ liệu có trong [M7 Dashboard & Analytics](../m7-analytics.md).
