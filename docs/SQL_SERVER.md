# Tạo và xem database PigFarmAI bằng SQL Server / SSMS

Project hiện có 7 migrations: Identity, chuồng/lô/phân công, phiếu/nhật ký/sổ phát sinh, lịch sử xử lý, khóa kỳ/thời điểm hiệu lực, đối chiếu kiểm đếm và index nghiệp vụ. Dùng migrations làm nguồn tạo schema để giữ đúng kiểu dữ liệu, khóa ngoại, chỉ mục và lịch sử EF; không tạo các bảng thủ công.

## 1. Cài phần mềm trên Windows

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0): cần SDK, chỉ cài Runtime là chưa đủ.
- [SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads): chọn Express cho máy phát triển nhỏ hoặc Developer cho phát triển/kiểm thử. Ghi lại tên instance khi cài, ví dụ `SQLEXPRESS`.
- [SQL Server Management Studio (SSMS)](https://learn.microsoft.com/en-us/ssms/install/install): ứng dụng riêng để kết nối, xem bảng và chạy SQL. Cài SSMS không đồng nghĩa đã cài SQL Server Database Engine.

Mở lại Terminal sau khi cài. Kiểm tra `dotnet --info`. Trong Windows Services, SQL Server tương ứng phải đang chạy, ví dụ `SQL Server (SQLEXPRESS)`.

## 2. Tạo database và cấu hình web

Tại thư mục gốc project, dùng Windows Authentication:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Setup-Database.ps1 -Server '.\SQLEXPRESS' -Apply
```

Thay server bằng tên instance thực tế. Nếu cài default instance, có thể dùng `localhost`. Script lưu kết nối trong User Secrets, khôi phục dependencies, xuất `artifacts/sql/PigFarmAI.Migrations.sql`, rồi tạo/cập nhật database bằng EF. Tài khoản Windows cần quyền tạo database hoặc quyền cập nhật database đã được cấp sẵn.

Trước khi nâng cấp database đã tồn tại, script tạo backup `COPY_ONLY` có checksum trong thư mục backup mặc định trên máy SQL Server và chạy `RESTORE VERIFYONLY`. Nếu backup/verify lỗi thì dừng, không áp dụng migrations. Tài khoản cũng cần quyền backup; dịch vụ SQL Server cần quyền ghi thư mục backup. Đường dẫn được in ra Terminal; sao chép file đó ra nơi lưu riêng nếu cần chuyển máy. Nên dừng web trước khi chạy để tránh lỗi khóa file build.

Muốn chỉ backup, không đổi schema:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Backup-Database.ps1 -Server '.\SQLEXPRESS' -Database PigFarmAI
```

Web kiểm tra migrations còn thiếu khi khởi động và báo lệnh cần chạy; không tự nâng cấp schema. Script setup truyền kết nối đích tường minh cho EF để backup và cập nhật cùng database.

Muốn chỉ xuất SQL để xem trước, bỏ `-Apply`. Lệnh này vẫn lưu cấu hình kết nối nhưng không áp dụng schema. Script dùng chứng chỉ tự ký cho phát triển local; kết nối production cần chứng chỉ tin cậy.

Nếu dùng SQL Authentication, cấu hình kết nối bằng công cụ User Secrets trên máy bạn theo README rồi chạy `dotnet ef database update --project src/PigFarmAI.Web`; script trên chỉ dành cho Windows Authentication.

## 3. Mở database bên ngoài ứng dụng bằng SSMS

1. Mở SSMS → Connect → Database Engine.
2. Server name: nhập đúng tên đã dùng ở bước 2, ví dụ `.\SQLEXPRESS`.
3. Authentication: Windows Authentication. Nếu gặp lỗi chứng chỉ tự ký trên máy phát triển, bật **Trust server certificate** trong tùy chọn kết nối.
4. Connect → Object Explorer → Databases → Refresh → PigFarmAI → Tables.
5. Chuột phải bảng → **Select Top 1000 Rows** để xem dữ liệu.
6. Dùng File → Open → File để mở `scripts/sql/Inspect-Database.sql`, sau đó Execute/F5 để xem migrations, số dòng và dữ liệu chính.

Nếu muốn tạo qua SSMS: chạy `scripts/sql/Create-Database.sql`, chọn database PigFarmAI trong danh sách của cửa sổ query, rồi mở và chạy file `artifacts/sql/PigFarmAI.Migrations.sql` đã xuất ở bước 2. File migrations kiểm tra lịch sử để chỉ áp dụng các migration còn thiếu. Nếu đổi tên database, sửa `USE [PigFarmAI]` trong hai script tiện ích cho khớp.

Database nằm trên SQL Server; SSMS là công cụ xem/quản lý, không phải file database cần mở từ thư mục source. Web và SSMS phải cùng trỏ đến một server và database.

## 4. Các bảng cần xem

| Bảng | Nội dung |
|---|---|
| AspNetUsers, AspNetRoles, AspNetUserRoles | Tài khoản, vai trò, phân quyền |
| Chuongs | Chuồng và sức chứa |
| LoNuois | Lô nuôi thuộc chuồng |
| PhanCongs | Người phụ trách lô, khoảng thời gian |
| PhieuNghiepVus, ChiTietGhiNhans | Phiếu nghiệp vụ và chi tiết |
| SoPhatSinhs | Bút toán thay đổi số đàn |
| NhatKyNgays | Nhật ký/chốt ngày |
| LichSuXuLys | Lịch sử xử lý phiếu |
| __EFMigrationsHistory | Các migrations đã áp dụng |

Migrations tạo cấu trúc, không tạo đầy đủ dữ liệu thử nghiệm. Khi chạy web, seed mặc định tạo vai trò và hai chuồng nếu bảng chuồng trống. Muốn tạo tài khoản mẫu, đặt mật khẩu riêng bằng `SeedData:DefaultPassword` theo README trước khi chạy web. Không chèn mật khẩu trực tiếp bằng SQL. Đăng nhập tài khoản chủ trại để tạo lô và phân công qua giao diện.

```powershell
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

## 5. Khi không kết nối được

- Không thấy server: kiểm tra đúng tên instance và dịch vụ đang chạy.
- Login failed: kiểm tra Windows/SQL Authentication và quyền của tài khoản.
- Không thấy PigFarmAI: Refresh Databases, đối chiếu server và lỗi khi chạy setup.
- Invalid object name: kiểm tra database đang chọn và đã chạy đủ migrations.
- Kết nối từ máy khác: cần SQL Server cho phép TCP/IP và firewall cho phép cổng đã cấu hình; dùng tên máy/IP cùng cổng thực tế, không dùng `localhost` của máy đang mở SSMS.

Tham khảo: [Microsoft: áp dụng migrations và script idempotent](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying).
