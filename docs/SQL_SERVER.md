# Tạo và xem database PigFarmAI bằng SQL Server / SSMS

Project hiện có **29 EF Core migrations** (từ `InitialIdentity` đến `VietHoaTenBangVaCot`), quản lý **31 bảng** (7 bảng ASP.NET Core Identity và 24 bảng nghiệp vụ/kiểm toán, chưa tính `__EFMigrationsHistory`), **40 quan hệ khóa ngoại (0 khóa ngoại vòng)** cùng các ràng buộc `CHECK`, `UNIQUE`, `ROWVERSION` và cột tính toán. Dùng migrations làm nguồn tạo schema để giữ đúng kiểu dữ liệu, khóa ngoại, chỉ mục và lịch sử EF; không tạo các bảng thủ công.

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
6. Dùng File → Open → File để mở `scripts/sql/Inspect-Database.sql` (xem migrations, số dòng và dữ liệu chính) hoặc `scripts/sql/Verify-Schema-And-Constraints.sql` (kiểm tra toàn bộ bảng, PK, FK, `CHECK` và `UNIQUE`), sau đó Execute/F5.

Nếu muốn tạo qua SSMS: chạy `scripts/sql/Create-Database.sql`, chọn database PigFarmAI trong danh sách của cửa sổ query, rồi mở và chạy file `artifacts/sql/PigFarmAI.Migrations.sql` đã xuất ở bước 2. File migrations kiểm tra lịch sử để chỉ áp dụng các migration còn thiếu. Nếu đổi tên database, sửa `USE [PigFarmAI]` trong hai script tiện ích cho khớp.

Database nằm trên SQL Server; SSMS là công cụ xem/quản lý, không phải file database cần mở từ thư mục source. Web và SSMS phải cùng trỏ đến một server và database.

## 4. Các bảng cần xem và đối chiếu chuẩn hóa 3NF

| Bảng | Khóa chính (PK) | Nội dung & vai trò |
|---|---|---|
| `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles` | `Id` / `(UserId, RoleId)` | Tài khoản, 4 vai trò (`ADMIN`, `CHUTRAI`, `QUANLY`, `NHANVIEN`), phân quyền |
| `Chuong`, `LoNuoi`, `LoNuoiChuong` | `ChuongId`, `LoId`, `(LoId, ChuongId)` | Chuồng, lô nuôi và liên kết nhiều–nhiều giữ lịch sử nhiều lứa nuôi (`BR-01`: 1 chuồng tối đa 1 lô đang nuôi tại một thời điểm) |
| `PhanCong` | `PhanCongId` | Người phụ trách lô theo khoảng thời gian hiệu lực (`CHECK DenLuc IS NULL OR DenLuc > TuLuc`) |
| `PhieuNghiepVu`, `PhieuDieuChinh` | `PhieuId` | Hồ sơ phiếu nghiệp vụ (`KhoaYeuCau` UNIQUE, `PhienBanDong` ROWVERSION) và liên kết phiếu điều chỉnh (`CHECK PhieuGocId < PhieuId`) |
| `ChiTietGhiNhan`, `TepDinhKem` | `ChiTietId`, `TepId` | Các dòng chi tiết theo `(PhieuId, STT)` và chứng từ đính kèm (PDF/JPG/PNG ≤ 10 MB) |
| `SoPhatSinh`, `ButToanGoc`, `ButToanDao` | `ButToanId` | Sổ phát sinh bất biến theo mô hình kế thừa TPT để tính tồn đàn và lưu bút toán đảo |
| `NhatKyNgay`, `KyKhoa` | `NhatKyId`, `KyId` | Nhật ký theo `(LoId, Ngay)` và khóa kỳ tháng `(LoId, Thang)` (`CHECK DAY(Thang) = 1`) |
| `KeHoachCam`, `KeHoachCamTuan`, `DeXuatCamTuan` | `KeHoachId`, `(KeHoachId, TuanSo)`, `Id` | Kế hoạch cám tháng, phân bổ 4 tuần (`TuanSo 1..4`) và đề xuất cám tuần |
| `HoSoTaiChinhLo`, `KhoanChiPhiLo` | `HoSoId`, `ChiPhiId` | Theo dõi tiền giống, doanh thu và chi phí cơ bản theo lô (cột `ThanhTien` tính toán ở SQL) |
| `LichSuXuLy`, `NhatKyDangNhap`, `NhatKySuDungAI`, `CauHinhHeThong` | `LichSuId` / `Id` | Nhật ký kiểm toán phiếu, đăng nhập, thống kê token AI và cấu hình đơn dòng (`CHECK Id = 1`) |
| `LichSuHoiDapAI`, `NguonHoiDapAI` | `Id`, `(LichSuId, ThuTu)` | Lịch sử hội thoại AI tách theo phạm vi quyền và bản chụp nguồn đối chiếu |
| `__EFMigrationsHistory` | `MigrationId` | Danh sách 29 migrations đã áp dụng |

**Điểm chuẩn hóa 3NF tiêu biểu (đã tách bảng trong migrations):**
- Tách `ChiTietGhiNhan` theo `(PhieuId, STT)` và `KeHoachCamTuan` theo `(KeHoachId, TuanSo)` để loại bỏ thuộc tính lặp (1NF/2NF).
- Tách `PhieuDieuChinh(PhieuId, PhieuGocId)` khỏi `PhieuNghiepVu` và dùng cột tính toán `LoId = COALESCE(LoGocId, dbo.LoCuaPhieuGoc(PhieuId))` để loại bỏ phụ thuộc bắc cầu `PhieuId -> PhieuGocId -> LoId` (3NF).
- Tách `ButToanGoc` và `ButToanDao` khỏi `SoPhatSinh` (TPT) để loại bỏ cột khóa ngoại NULL trộn loại thực thể.
- Đồ thị 40 khóa ngoại hoàn toàn không có chu trình (**0 khóa ngoại vòng**).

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
