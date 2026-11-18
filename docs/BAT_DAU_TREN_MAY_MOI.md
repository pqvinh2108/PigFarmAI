# Làm tiếp PigFarmAI trên máy Windows mới

## 1. Chuẩn bị trên máy cũ

- Code đã có trên https://github.com/pqvinh2108/PigFarmAI, nhánh `main`.
- Trong SSMS: Databases → chuột phải PigFarmAI → Tasks → Back Up → Full → Disk → OK. Chờ báo thành công rồi sao chép file `.bak` sang USB hoặc nơi lưu riêng. Ghi lại đường dẫn backup ở màn hình này để tìm file.
- Database backup chứa tài khoản, mật khẩu đã băm, quyền và dữ liệu nghiệp vụ. Không đưa backup lên GitHub.
- Kế hoạch cám hiện lưu riêng tại `src/PigFarmAI.Web/App_Data/feed_quotas.json` nếu đã sử dụng. File này không nằm trong backup SQL; dừng web rồi sao chép riêng, đặt lại đúng đường dẫn trên máy mới trước khi chạy. Không đưa dữ liệu vận hành này vào Git.
- Nếu tiếp tục sửa code sau lần push gần nhất, commit và push trước khi chuyển máy.

## 2. Cài phần mềm trên máy mới

1. Git: https://git-scm.com/downloads
2. .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0 — chọn Windows x64 cho Intel/AMD hoặc Arm64 cho Windows ARM.
3. SQL Server Express: https://www.microsoft.com/en-us/sql-server/sql-server-downloads — ghi lại tên instance, ví dụ `SQLEXPRESS`.
4. SSMS: https://learn.microsoft.com/en-us/ssms/install/install
5. VS Code hoặc Antigravity để mở thư mục code. Chỉ cần dùng một trình soạn thảo.

Mở Terminal mới, kiểm tra:

```powershell
git --version
dotnet --list-sdks
```

Phải thấy SDK `10.0.x`. SQL Server phải đang chạy trong Windows Services.

## 3. Lấy code từ GitHub

Mở PowerShell và chạy:

```powershell
cd $env:USERPROFILE
git clone https://github.com/pqvinh2108/PigFarmAI.git
cd PigFarmAI
```

Nếu repo riêng tư, đăng nhập tài khoản GitHub có quyền truy cập khi được yêu cầu. Nếu thư mục repo đã có trên máy mới, mở Terminal ở repo rồi dùng `git pull` thay vì clone lần nữa; lưu/commit thay đổi đang làm trước khi pull.

Trong VS Code: File → Open Workspace from File → chọn `PigFarmAI.code-workspace` ở thư mục vừa clone. Trong Antigravity: Open Folder → chọn thư mục `PigFarmAI`.

## 4. Khôi phục dữ liệu cũ trong SSMS

1. Mở SSMS, kết nối `localhost\SQLEXPRESS`, Windows Authentication. Dùng đúng tên instance đã cài; nếu dùng chứng chỉ tự ký local, chọn Trust server certificate.
2. Sao chép file `.bak` sang thư mục backup mà SQL Server có quyền đọc. Trong hộp thoại chọn file của SSMS, xem thư mục backup mặc định và dùng thư mục đó nếu chưa biết chọn đâu.
3. Chuột phải Databases → Restore Database.
4. Source: Device → nút `...` → Add → chọn file `.bak`.
5. Destination database: `PigFarmAI`. Kiểm tra tab Files, đường dẫn đích phải hợp lệ trên máy mới; dùng tùy chọn di chuyển file về thư mục dữ liệu của instance nếu đường dẫn máy cũ không tồn tại.
6. Nhấn OK, chờ thông báo khôi phục thành công. Refresh Databases → PigFarmAI → Tables.

Không cần tạo database trống trước khi restore. Nếu đã có database cùng tên trên máy mới, kiểm tra dữ liệu đó trước, không chọn ghi đè khi chưa muốn thay thế.

## 5. Cấu hình kết nối và cập nhật schema

Trong Terminal tại thư mục gốc repo:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Setup-Database.ps1 -Server 'localhost\SQLEXPRESS' -Apply
```

Thay server nếu instance có tên khác. Script khôi phục dependencies/công cụ EF, lưu kết nối vào User Secrets của máy mới, xuất SQL vào `artifacts/sql` và áp dụng migrations còn thiếu. Nó không xóa rồi tạo lại database đã restore.

Khi đã restore dữ liệu cũ, tắt dữ liệu mẫu để giữ nguyên tài khoản và dữ liệu đang có:

```powershell
dotnet user-secrets set "SeedData:Enabled" "false" --project src/PigFarmAI.Web
```

User Secrets và API key không đi theo Git. Nếu cần tính năng AI, cấu hình key riêng trên máy mới theo `docs/OPENAI_SETUP.md`.

## 6. Chạy và đăng nhập

```powershell
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Chờ `Now listening on: http://localhost:5148`, mở http://localhost:5148. Giữ Terminal chạy. Đăng nhập bằng tài khoản và mật khẩu đã dùng trên máy cũ; database restore giữ nguyên quyền. Phiên trình duyệt không đi theo database nên máy mới cần đăng nhập lại.

Nếu không có file backup: bước 5 sẽ tạo database mới, nhưng không có dữ liệu cũ. Để tạo tài khoản mẫu mới, bật `SeedData:Enabled=true` và đặt `SeedData:DefaultPassword` trong User Secrets theo README rồi khởi động web. Đây không phải cách khôi phục dữ liệu cũ.

## 7. Các file cần mở khi làm tiếp

| File/thư mục | Dùng để làm gì |
|---|---|
| `PigFarmAI.code-workspace` | Mở project bằng VS Code; Terminal → Run Task → Chạy PigFarmAI |
| `src/PigFarmAI.Web/Controllers` | Luồng xử lý nghiệp vụ và phân quyền |
| `src/PigFarmAI.Web/Views` | Giao diện web |
| `src/PigFarmAI.Web/Models` | Dữ liệu và view models |
| `src/PigFarmAI.Web/Data/ApplicationDbContext.cs` | Cấu hình bảng, quan hệ và ràng buộc |
| `src/PigFarmAI.Web/Migrations` | Lịch sử thay đổi schema, không sửa tùy tiện migrations đã áp dụng |
| `scripts/sql/Inspect-UserRoles.sql` | Mở trong SSMS, F5 để xem tài khoản và quyền |
| `scripts/sql/Inspect-Database.sql` | Mở trong SSMS để xem bảng và migrations |
| `README.md` | Tổng quan, chức năng và lệnh chạy |

## 8. Mỗi lần làm việc sau đó

1. Mở repo bằng VS Code hoặc Antigravity.
2. Lấy code mới bằng `git pull` khi không có thay đổi chưa lưu/commit.
3. Chạy web bằng lệnh ở bước 6. SSMS chỉ cần mở khi muốn xem dữ liệu.
4. Lưu file code, kiểm tra thay đổi, commit và push khi xong. Backup SQL riêng khi cần mang dữ liệu sang máy khác.

Không cần cài lại phần mềm hay restore database mỗi lần mở đồ án. Nếu code mới có migrations bổ sung, áp dụng bằng `dotnet ef database update --project src/PigFarmAI.Web` trước khi chạy web.
