# PigFarmAI

> Nhánh bàn giao database: file **`database-backup/PigFarmAI.bak`**, hướng dẫn khôi phục tại [database-backup/README.md](database-backup/README.md). Cần SQL Server 2025 hoặc mới hơn. Code làm việc chung ở nhánh `feature/frontend`.

Website quản lý trang trại heo thịt sử dụng ASP.NET Core MVC, .NET 10, Entity Framework Core, SQL Server và ASP.NET Core Identity. Có tích hợp OpenAI API cho hỏi đáp kiến thức chung.

## Yêu cầu

- .NET 10 SDK; VS Code hoặc IDE hỗ trợ .NET.
- SQL Server có thể truy cập từ máy chạy web.
- Git để cộng tác. API key OpenAI chỉ cần khi dùng trợ lý AI.
- macOS: dùng SDK Arm64 cho Apple Silicon, x64 cho Intel; SQL Server có thể đặt trên Windows/server từ xa. Code hiện dùng SQL Server và các lệnh khóa riêng của SQL Server, không thể chỉ đổi connection string sang SQLite/PostgreSQL.

## Lấy code

```bash
git clone https://github.com/pqvinh2108/PigFarmAI.git
cd PigFarmAI
```

Nếu repository Private, chủ repo phải mời tài khoản GitHub của bạn vào Collaborators trước. Có thể dùng Download ZIP để lấy source nhưng Git thuận tiện hơn khi gửi thay đổi.

## Chạy lần đầu

Các lệnh dưới đây chạy từ thư mục gốc project. Không dùng database production cho lần thiết lập thử nghiệm.

### 1. Khôi phục và build

```bash
dotnet restore
dotnet tool restore
dotnet build
```

### 2. Cấu hình database trên máy của bạn

Windows với SQL Server Express và Windows Authentication:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=PigFarmAI;Trusted_Connection=True;TrustServerCertificate=True" --project src/PigFarmAI.Web
```

macOS hoặc SQL Authentication (thay IP, cổng, tài khoản và mật khẩu):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" 'Server=IP_SQL_SERVER,1433;Database=PigFarmAI;User Id=TAI_KHOAN_SQL;Password=MAT_KHAU_SQL;Encrypt=True;TrustServerCertificate=True' --project src/PigFarmAI.Web
```

Đây là cấu hình phát triển. Server SQL phải cho phép kết nối TCP và tài khoản có đủ quyền tạo/cập nhật database thử nghiệm. User Secrets nằm ngoài source và không được tải lên GitHub.

### 3. Tạo schema từ migrations

Tool manifest nằm tại `.config/dotnet-tools.json`; chạy từ thư mục gốc:

```bash
dotnet ef database update --project src/PigFarmAI.Web
```

Lệnh này cập nhật database được cấu hình trên máy bạn. GitHub chứa migrations, không chứa dữ liệu, tài khoản hoặc mật khẩu từ database của người phát triển trước.

### 4. Khởi tạo tài khoản thử nghiệm

Quyền Quản trị viên đầu tiên được cấp thông qua khởi tạo tài khoản từ cấu hình máy chủ. Hãy hoàn tất bước này trước khi mở đăng ký cho người dùng.

Chỉ trên database phát triển mới, đặt mật khẩu mạnh do bạn tự chọn:

```bash
dotnet user-secrets set "SeedData:DefaultPassword" "THAY_BANG_MAT_KHAU_MANH_CUA_BAN" --project src/PigFarmAI.Web
```

Khi khởi động, hệ thống tạo các tài khoản chưa tồn tại:

| Vai trò | Email |
|---|---|
| Quản trị viên | admin@pigfarm.vn |
| Chủ trại | chutrai@pigfarm.vn |
| Quản lý | quanly@pigfarm.vn |
| Nhân viên | nhanvien@pigfarm.vn |

Mật khẩu là giá trị bạn đặt ở bước trên. Seed không đặt lại mật khẩu tài khoản đã tồn tại. Chủ trại có thể tạo chuồng/lô và phân công; quản lý/nhân viên chỉ xem lô được phân công. Admin quản lý tài khoản, không mặc nhiên xem dữ liệu chăn nuôi.

Có thể tắt seed bằng cấu hình `SeedData:Enabled=false`; khi đó vai trò/tài khoản cần có sẵn. Không dùng các tài khoản mẫu làm tài khoản production.

### 5. Chạy web

```bash
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Mở http://localhost:5148 và giữ Terminal chạy. Nhấn Ctrl+C để dừng. Nếu không mở được, kiểm tra log `Now listening on` và lỗi database trong Terminal.

### 6. OpenAI (không bắt buộc)

```bash
dotnet user-secrets set "OpenAI:ApiKey" "THAY_BANG_KEY_THAT" --project src/PigFarmAI.Web
```

Khởi động lại web, mở `/TroLyAI`. Không có key thì các nghiệp vụ quản lý vẫn dùng được, AI hiển thị chưa cấu hình. Xem [hướng dẫn OpenAI](docs/OPENAI_SETUP.md).

## Kiểm tra

```bash
dotnet build PigFarmAI.slnx
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj
```

Bộ mặc định kiểm tra số đàn, chỉ số, OTP, Excel parser và adapter OpenAI dùng HTTP giả lập; không gọi API tính phí hoặc kết nối database. Có hai chế độ cần SQL Server `.\SQLEXPRESS` và quyền tạo/xóa database tạm:

```powershell
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --sql
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --http
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --browser
```

`--sql` kiểm tra dịch vụ/controller với SQL thật. `--http` chạy web thật trên cổng riêng, kiểm tra cookie/antiforgery, 4 vai trò và luồng phiếu đến kết thúc lô. Mỗi bộ tạo database GUID riêng rồi dọn, không dùng database trại. HTTP chưa thay thế kiểm thử JavaScript/trình duyệt/mobile; xem [kết quả và giới hạn](docs/THEO_DOI_LAM_TIEP_2026-11-18.md).

`--browser` chạy HTTP rồi điều khiển Microsoft Edge headless trên Windows qua Playwright; cần cài Edge. `--browser-only` bỏ phần HTTP để lặp kiểm tra giao diện; `--responsive` chỉ kiểm tra đăng nhập/menu/viewport. Các chế độ vẫn tạo database tạm. Ảnh và chẩn đoán nằm trong `artifacts/browser-checks`, không được đưa vào Git. Xem tài liệu tiến độ để biết vòng nào đã đạt và vòng nào còn lỗi; có mã kiểm thử không có nghĩa mọi ca đã đạt.

## Chức năng hiện có

- Tài khoản/vai trò, chuồng, lô nuôi, phân công và bàn giao; quyền thao tác theo phân công còn hiệu lực.
- Phiếu mở đàn, chăm sóc, cân mẫu, xuất bán; lưu nháp, gửi duyệt, trả lại và sửa lại; quản lý không tự duyệt phiếu mình lập.
- Điều chỉnh phiếu chính thức bằng bút toán đảo và số liệu thay thế; giữ dữ liệu gốc, kiểm tra tồn đàn lịch sử và điều chỉnh tiếp khi cần.
- Khóa/mở kỳ tháng theo lô có lý do và nhật ký; kiểm tra dùng chung cho các đường ghi dữ liệu, duyệt và nhập Excel.
- Kiểm đếm thực tế, lưu số sổ khi duyệt, xử lý/đối chiếu chênh lệch bằng chứng từ; không tự ghi đè tồn đàn.
- Dashboard, cảnh báo, báo cáo/CSV, nghiệm thu lô và định mức cám tháng/tuần/ngày. Kế hoạch cám hiện lưu JSON, chưa phải sổ kho.
- Trợ lý OpenAI: hỏi đáp chung, một lô hoặc các lô được phép xem; số liệu được chuẩn bị ở backend. API thật và giao diện vẫn cần kiểm thử riêng.

Xem [tiến độ và hướng dẫn nghiệp vụ 18/11/2026](docs/TIEN_DO_HOAN_THIEN_2026-11-18.md) để biết phạm vi đã kiểm thử, migrations và phần còn lại. Trước khi chạy code mới cần cập nhật schema bằng migrations trên database phát triển đã chọn.

## Cần làm tiếp

- Module tiêm phòng/điều trị, đính kèm chứng từ có phân quyền.
- Kiểm thử HTTP/giao diện toàn luồng và OpenAI thật; kiểm thử thêm nhập muộn, Excel đồng thời và dữ liệu lớn.
- Làm bền dữ liệu quỹ cám; tối ưu truy vấn theo kết quả đo thực tế.

Một số trang trong `Views/Placeholder` là giao diện cũ; ưu tiên các controller và menu hiện đang sử dụng.
## Cấu trúc

```text
src/PigFarmAI.Web/     Web MVC, Identity, EF Core, migrations, CSS/JS
tests/PigFarmAI.Checks/ Kiểm tra độc lập
docs/                  Đặc tả và hướng dẫn
PigFarmAI.slnx          Solution
.config/dotnet-tools.json Local tool manifest EF Core
```

## Tài liệu và cộng tác

- [Bàn giao cho người làm tiếp — nhánh feature/frontend](docs/BAN_GIAO_LAM_TIEP.md)
- [Theo dõi các đợt làm tiếp nghiệp vụ](docs/THEO_DOI_LAM_TIEP_2026-11-18.md)
- [Bắt đầu làm tiếp trên máy mới](docs/BAT_DAU_TREN_MAY_MOI.md)
- [Tạo database và mở bằng SQL Server Management Studio](docs/SQL_SERVER.md)
- [Đặc tả nghiệp vụ](docs/DAC_TA_HE_THONG.md)
- [Bàn giao cho người phát triển tiếp](CONTRIBUTING.md)
- [Cập nhật giao diện và giới hạn](docs/CAP_NHAT_GIAO_DIEN.md)
- [Kết nối OpenAI](docs/OPENAI_SETUP.md)

Các tài liệu tiến độ cũ có thể mô tả kế hoạch trước khi thay đổi giao diện và OpenAI; ưu tiên README này và mã nguồn hiện tại. Chưa có giấy phép nguồn mở; quyền sử dụng/phân phối cần thống nhất với chủ dự án.
