# M6 — Shared Spa catalog cards

## Khảo sát trước chỉnh sửa
- Public catalog: auto-fit grid expanded small categories; variable text and missing covers changed card height.
- Customer booking: plain checkbox list without cover, price/duration preview or quick details.
- Staging hiển thị 9 dịch vụ/gói từ 3 ảnh khác nhau. Bản sửa có 9 ảnh minh họa theo dịch vụ/gói và mở rộng lựa chọn ảnh trong Admin. Các bản ghi lưu ảnh mặc định cũ sẽ dùng ảnh minh họa tương ứng khi hiển thị.
- Preserve role-specific views in Areas, public Views/Grooming, shared partial in Views/Shared/Grooming, presentation model in Models/Grooming, styles in existing css/mypet/grooming.css, catalog behavior in js/mypet/grooming-catalog.js. Existing operator/hero script js/grooming.js stays in place to avoid unrelated route/layout changes.
- Server quote/validation and signed quote proof unchanged.

## Tiêu chí bản sửa
- Equal card dimensions within the same viewport, including categories with one item; full content via native dialog.
- Every card displays an approved local cover; missing cover uses fallback.
- `/Grooming` giữ bố cục đã duyệt tại `cbc6c96`. Kiểm tra nút chuyển sang đặt Spa có giữ dịch vụ đã chọn. Kiểm tra dialog trong màn đặt Spa của Customer.
- Customer quick preview: select/unselect without posting, retain pet, note, date and previous selections; quote re-entry required if selections change after quote.
- Kiểm tra 1440, 1280, 390 và 360 px, cả ảnh có sẵn lẫn ảnh bị thiếu. Ghi rõ môi trường và phiên bản đã kiểm tra.
- Run grooming-public-smoke.cjs with PETHOTEL_GROOMING_REQUIRE_CATALOG=1 for a seeded local database; grooming-booking-smoke.cjs uses local fixture account via environment variables. Neither creates bookings.

Đối chiếu vị trí ảnh trong [danh mục ảnh](../../src/PetHotel.Web/wwwroot/images/mypet/spa/ASSETS.md) và kết quả trong [Báo cáo QA cuối M5–M6](M5-M6-FINAL-QA-20261126.md).
