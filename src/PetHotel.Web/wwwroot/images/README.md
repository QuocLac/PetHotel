# Ảnh giao diện website

- `mypet/`: bộ ảnh MyPet hiện đang sử dụng, kèm hồ sơ nguồn và giấy phép.
- `site/`: nơi thêm ảnh giao diện dùng chung như logo, banner hoặc ảnh nội dung web.

Ảnh ở đây là tài nguyên công khai của website, được quản lý trong Git và build.
Ví dụ file `site/banner.jpg` có đường dẫn `/images/site/banner.jpg` sau khi thêm
và build lại ứng dụng. Giữ thông tin nguồn/giấy phép khi bổ sung ảnh bên ngoài.
Các đường dẫn ảnh hiện có trong `mypet/` giữ nguyên.

Ảnh người dùng tải lên thuộc `App_Data/uploads/`, không đặt ở thư mục này.
Việc tạo thư mục không tự bổ sung form/API upload hoặc chức năng avatar.
