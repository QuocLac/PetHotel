# Pet Hotel — OPS-01

.NET 10 MVC/Razor + EF Core 10 + SQL Server. Modular Monolith với Service Layer, chưa có chức năng nghiệp vụ/Identity.

## Solution và chạy local

- Mở `PetHotel.slnx` bằng Visual Studio 2026: đúng 2 source projects và 2 xUnit projects.
- `src/PetHotel.Web` → `src/PetHotel.Infrastructure`; Unit → Infrastructure; Integration → Web + Infrastructure. Infrastructure không tham chiếu Web.
- Domain/Application/Persistence/Integrations nằm trong Infrastructure; logic nghiệp vụ về sau đặt ngoài MVC Controllers.
- Chọn **PetHotel.Web → Set as Startup Project**, **Build → Build Solution**, Ctrl+F5 profile **https**. Nếu VS còn giữ đường dẫn project cũ, mở lại solution.
- Home: `https://localhost:7204/`. `/health/live` kiểm tra tiến trình; `/health/ready` truy vấn bootstrap SQL, trả 200 khi khỏe và 503 khi database chưa sẵn sàng.
- Trong Solution Explorer, mở **PetHotel.Web → appsettings.Development.json** và kiểm tra `ConnectionStrings:PetHotelDb`. `Server=lpc:(local)` kết nối qua Shared Memory tới instance mặc định trên máy Windows, database `PetHotel`. `Integrated Security=True` dùng tài khoản Windows của tiến trình Web.
- Development local chấp nhận quyền `sysadmin` hiện có của tài khoản Windows để chạy Web và cập nhật schema. Việc áp dụng quyền chi tiết cho runtime được thực hiện khi đưa Web lên Docker. Production lấy chuỗi kết nối từ cấu hình triển khai.
- Khi chạy qua profile **http** hoặc **https**, `PetHotel.Web/Properties/launchSettings.json` đặt `ConnectionStrings__PetHotelDb` cùng giá trị để ưu tiên cấu hình Windows trước User Secrets cũ. Nếu chạy không qua launch profile, kiểm tra **PetHotel.Web → Manage User Secrets** và biến môi trường `ConnectionStrings__PetHotelDb` nếu cần xác định giá trị thực tế.

## SQL local và migration

Web không tự tạo database hoặc chạy migration. SQL local và Docker là hai instance độc lập. Tra các migration đã áp dụng trong `dbo.__EFMigrationsHistory`.

Nếu Visual Studio báo `Invalid column name 'TimedDepartureLocal'`, database đang chạy cần migration `20261126034534_AddTimedRoomStays`. Với profile `https` hoặc `http` mặc định, chạy từ thư mục chứa `PetHotel.slnx` để cập nhật đúng database Windows mà profile dùng:

```powershell
dotnet ef database update 20261126034534_AddTimedRoomStays --project src/PetHotel.Infrastructure --startup-project src/PetHotel.Web --context AppDbContext --configuration Release --connection "Server=lpc:(local);Database=PetHotel;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5" -- --environment Development
```

Nếu profile đã đổi máy chủ hoặc database, dùng kết nối của profile đó. Migration thêm `dbo.Booking.TimedDepartureLocal` và `dbo.RoomPricingTier.PricePerHourVnd`. Mở lại Web và kiểm tra `/health/ready` sau khi cập nhật.

Trong SSMS, kết nối đúng **instance**, chọn database **PetHotel**, kiểm tra Tables trước khi áp dụng `database/InitialBootstrap.sql`. Script có guard tên database, transaction và kiểm tra lịch sử migration; chạy lại không nhân đôi seed. Nếu có schema/dữ liệu không rõ nguồn gốc, dừng để kiểm tra. Không drop/recreate, sửa lịch sử hoặc chạy migration ngược.

```sql
SELECT DB_NAME() AS DatabaseName;
SELECT * FROM dbo.__EFMigrationsHistory;
SELECT Id, Version FROM dbo.BootstrapState;
```

Kiểm tra tài khoản Windows trong SSMS bằng **Windows Authentication**, chọn database `PetHotel`, rồi chạy `SELECT DB_NAME() AS [Database], ORIGINAL_LOGIN() AS [Login], IS_SRVROLEMEMBER('sysadmin') AS IsSysadmin;`.

## Build và tests

PowerShell tại thư mục solution:

```powershell
dotnet restore PetHotel.slnx
dotnet build PetHotel.slnx --no-restore
dotnet test PetHotel.slnx --no-build --settings tests/PetHotel.Local.runsettings
```

Trong VS, chọn `tests/PetHotel.Local.runsettings` tại **Test → Configure Run Settings → Select Solution Wide runsettings File**. Lượt chạy thông thường không cấp chuỗi kết nối SQL cho test. Các bài SQL cần cấu hình riêng sẽ SKIP nếu chưa bật.

### QA booking M1 trên Windows

Chạy ba bài lifecycle G03–G04 bằng SQL Server Express LocalDB:

```powershell
& .\tools\Test-M1BookingLocal.ps1
```

Lệnh dùng tài khoản Windows và tạo một instance riêng cho lượt chạy. Fixture tạo database mới, áp dụng migration, chạy thử nghiệp vụ và dọn database do lượt chạy tạo. Cài thành phần **SQL Server Express LocalDB** qua Visual Studio Installer nếu thiếu `SqlLocalDB.exe`. Luồng QA này không cần Docker, mật khẩu SQL hoặc quyền cấp từng bảng.

Các suite kiểm thử quyền SQL vẫn dùng môi trường SQL cô lập đã cấu hình cho chúng. Khi kiểm thử ghi booking bằng trình duyệt, dùng một Web host trỏ tới database QA riêng cùng bộ tài khoản kiểm thử.

EF tools cục bộ và kiểm tra model:

```powershell
dotnet tool restore
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef migrations has-pending-model-changes --project src/PetHotel.Infrastructure --startup-project src/PetHotel.Web --no-build
```

EF Core/Design/Tools ghim 10.0.14; Pkcs ghim 10.0.14 để thay dependency gián tiếp bị NuGet audit cảnh báo. `.config/dotnet-tools.json` chứa manifest công cụ, không phải governance contract.

## Docker local development

`Dockerfile` multi-stage .NET 10, runtime non-root. Compose gồm `sql` (SQL Server 2022 Developer) và `web`; volume `pethotel-ops01_sql-data`. SQL host `127.0.0.1:14333`, Web `127.0.0.1:18080`; Web dùng tên service `sql`, không dùng SQL local.

1. Copy `.env.example` thành `.env` nếu chưa có; sửa/lưu tại máy. Điền `PETHOTEL_SQL_SA_PASSWORD` và `PETHOTEL_DOCKER_CONNECTION`. Connection string Web phải dùng `Server=sql;Database=PetHotel;User ID=pethotel_app`, cùng mật khẩu của dedicated login. Mật khẩu phải đủ mạnh và đạt chính sách SQL Server (tối thiểu 8 ký tự); escape theo ADO.NET và cú pháp `.env`. Dùng nháy đơn cho giá trị `.env` có `$` để tránh Compose nội suy. Không ghi đè `.env` đang dùng.
2. `docker compose config --quiet` kiểm tra cấu hình; không in config đầy đủ vì có secrets. Theo dõi RAM: SQL container giới hạn 3 GiB (SQL memory 2560 MB), Web 512 MiB; giới hạn không phải lượng RAM bảo đảm còn đủ cho Windows/WSL. Không thay WSL/Docker memory toàn hệ thống.
3. `docker compose up -d sql`. Chờ SQL healthy. Với volume có sẵn, kiểm tra trước, không reset hoặc xóa volume. Nếu SQL dừng vì password policy, sửa secret tại máy rồi chạy lại; sửa `.env` không tự đổi mật khẩu của SQL đã khởi tạo thành công.
4. Chỉ lần đầu: trong SSMS kết nối `localhost,14333` bằng tài khoản quản trị Docker. Sau khi xác nhận instance/schema, tạo database `PetHotel` nếu chưa có, áp dụng `database/InitialBootstrap.sql`. Tạo SQL login `pethotel_app` nếu chưa có bằng mật khẩu đã cấu hình cho Web; map user cùng tên vào PetHotel, không chọn server/database roles đặc quyền. Chỉ cấp `GRANT SELECT ON OBJECT::dbo.BootstrapState TO [pethotel_app]`. Nếu login có sẵn, xác minh quyền/mật khẩu, không tự reset mật khẩu.
5. `docker compose up -d --build web`. Web chờ SQL healthy; readiness chỉ khỏe khi database, migration, seed và login phù hợp. Kiểm tra `/`, `/health/live`, `/health/ready` tại `http://localhost:18080`: đều phải HTTP 200.
6. Docker Desktop → Containers → `pethotel-ops01`: kiểm tra hai services healthy, RAM, logs và ports. Có thể dùng `docker compose ps` và `docker stats --no-stream`; không in secrets khi chẩn đoán. Dừng bằng nút Stop hoặc `docker compose stop`, giữ volume. Không thao tác Oracle `qlqa_standby`.

Docker Desktop hỗ trợ xem health/logs và start/stop sau khi tạo Compose lần đầu. Các lệnh Compose ban đầu chạy trong terminal tích hợp. HTTP loopback và `TrustServerCertificate=True` chỉ dành cho local; triển khai public cần HTTPS/chứng chỉ hợp lệ.

## Workspace

`.env`, `.vs`, mọi `bin/obj`, user settings, test results và artifacts được Git ignore. Giữ nguyên source, migration, SQL script, cấu hình và test projects. Cache cũ không cần xóa để làm đẹp thư mục. README là tài liệu kỹ thuật OPS-01 duy nhất; không lưu báo cáo phiên/context pack trong source. HUMAN tự thực hiện Git commit/push/merge.

## Vận hành Docker

Cổng Web host mặc định là 18080 vì 8080 bị dịch vụ khác chiếm; cổng bên trong Web container vẫn là 8080. Không dừng dịch vụ ngoài PetHotel để lấy cổng.

SQL process limit hiện là `MSSQL_MEMORY_LIMIT_MB=2560`, container cap 3 GiB; giữ 512 MiB headroom. Mức 2048 MB trước đó gây áp lực bộ nhớ SQL trong khi host còn RAM: process memory-low=1, SQL target chỉ khoảng 151 MiB. Sau điều chỉnh được HUMAN phê duyệt, memory-low=0, ba HTTP endpoints và readiness phục hồi sau restart; migration/seed/login được giữ trong named volume. Không thay `max server memory`, secrets hoặc cấu hình WSL/Docker toàn hệ thống.

SQL 2022 CU21 có launcher background không forward SIGTERM, khớp [upstream issue #968](https://github.com/microsoft/mssql-docker/issues/968). Compose mount read-only `docker/sql-entrypoint.sh` và gọi wrapper bằng Bash, giữ nguyên image và user `mssql`. Wrapper gọi đúng các script Microsoft `permissions_check.sh`, source `init_custom_setup.sh`, rồi chạy SQL và `run_custom_setup.sh`; không sửa script trong image hoặc bỏ qua custom setup.

Wrapper chuyển SIGTERM/SIGINT tới SQL watchdog, chờ exit thực sự kể cả khi `wait` bị tín hiệu ngắt, thu gom child và dừng setup nếu SQL thoát/setup lỗi. Custom setup có process group riêng để dọn cả descendants. `init: true` hỗ trợ reap orphan; không thay thế signal forwarding. `stop_grace_period: 60s` chỉ là deadline, không phải bản sửa.

Dùng `docker compose stop sql` và `docker compose start sql` để vận hành chuẩn. Nghiệm thu đã xác minh SQL nhận SIGTERM, exit 0 trước deadline, không SIGKILL/137; recovery trên cùng named volume giữ nguyên migration, một seed OPS-01 và login, Web/readiness trở lại healthy, không có SQL 701 mới. Không chạy lại migration khi stop/start.

Giữ file wrapper UTF-8 không BOM và newline LF. Workaround được kiểm chứng với image CU21 hiện tại; khi chủ động nâng image ở task khác, đối chiếu launcher upstream và kiểm thử lại startup/custom setup/shutdown trước khi giữ hoặc gỡ wrapper.

Tham khảo [hướng dẫn giới hạn bộ nhớ SQL trên Linux của Microsoft](https://learn.microsoft.com/en-us/sql/linux/configure/performance-best-practices-sql-server-memory?view=sql-server-ver17). Không coi riêng SQL healthcheck `SELECT 1` là bằng chứng readiness ứng dụng.

### M7 Live Chat (Customer Support)

Migration `20261127120000_AddM7LiveChat` bổ sung kênh LIVE_CHAT với khách hàng xác thực và cho phép số điện thoại rỗng riêng đối với luồng này. Không thay đổi dữ liệu callback cũ; không chạy migration tự động khi Web khởi động.

Kiểm thử nhanh: `./tools/Test-M7ProductLocal.ps1 -FocusSupport -CheckModel` (cần dotnet-ef). LocalDB QA áp dụng migration trên database kiểm thử riêng. Chạy `./tools/Test-M7ProductLocal.ps1` để nghiệm thu đầy đủ. Chỉ Human áp dụng migration Development/Staging sau khi xác nhận đúng database và sao lưu. Không dùng rollback khi đã có Live Chat nếu chưa có phương án bảo toàn lịch sử.
