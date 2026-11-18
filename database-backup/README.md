# Database bàn giao PigFarmAI

Nhánh này chứa code từ `935760d` và bản chụp database hiện tại theo yêu cầu bàn giao ngày 18/11/2026.

- File cần khôi phục: **`database-backup/PigFarmAI.bak`**.
- Database: `PigFarmAI`, đã có đủ 7 migrations.
- Backup `COPY_ONLY`, có checksum và đã qua `RESTORE VERIFYONLY`.
- Dung lượng, thời điểm tạo, phiên bản SQL, danh sách migrations và SHA-256 nằm trong `backup-info.json`.
- Backup chứa tài khoản, mật khẩu đã băm, phân quyền và dữ liệu hiện có. Đây không phải file tạo bảng trống. Chỉ chia sẻ nhánh cho người được phép nhận dữ liệu.
- User Secrets, API key, cấu hình riêng trên máy và kế hoạch cám JSON không nằm trong file SQL backup này.

## 1. Tải nhánh này

```powershell
git clone --branch handoff/database-2026-11-18 https://github.com/pqvinh2108/PigFarmAI.git PigFarmAI-Database
cd PigFarmAI-Database
```

Hoặc chọn đúng nhánh trên GitHub rồi Download ZIP, giải nén. Đừng tải nhánh `main` nếu muốn lấy file backup này.

## 2. Khôi phục bằng SSMS

Backup tạo bằng **SQL Server 2025 (major 17)**. Dùng SQL Server 2025 hoặc phiên bản mới hơn; không restore bằng SQL Server 2022/2019. Cài SSMS mới không thay thế việc nâng phiên bản Database Engine. [Quy tắc tương thích của Microsoft](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-transact-sql?view=sql-server-ver17).

1. Mở SSMS, kết nối SQL Server của người nhận, ví dụ `localhost\SQLEXPRESS`, Windows Authentication.
2. Chuột phải **Databases → Restore Database**.
3. **Source → Device → ... → Add**, chọn `PigFarmAI.bak`.
4. Nếu dịch vụ SQL Server không đọc được file trong thư mục tải code, sao chép file vào thư mục backup mặc định của SQL Server rồi chọn lại.
5. **Destination → Database:** `PigFarmAI`.
6. Kiểm tra tab **Files**: đường dẫn data/log phải hợp lệ trên máy mới. Dùng tùy chọn relocate nếu đường dẫn máy cũ không tồn tại.
7. Nhấn **OK**, chờ thông báo restore thành công, rồi Refresh Databases → PigFarmAI → Tables.

Nếu đã có database PigFarmAI đang sử dụng, backup dữ liệu của máy đó trước. Không chọn ghi đè database đang làm dở.

## 3. Chạy code sau restore

Cài .NET 10 SDK. Trong Terminal tại thư mục repo vừa tải, cấu hình kết nối riêng trên máy người nhận (thay tên server nếu khác):

```powershell
dotnet restore
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=PigFarmAI;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True" --project src/PigFarmAI.Web
dotnet user-secrets set "SeedData:Enabled" "false" --project src/PigFarmAI.Web
dotnet ef database update --project src/PigFarmAI.Web
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Mở http://localhost:5148. Tài khoản và quyền đã có trong backup, đăng nhập bằng mật khẩu được chủ dự án cung cấp riêng. Không ghi mật khẩu vào Git. Chỉ đặt `SeedData:DefaultPassword` không thay đổi mật khẩu tài khoản đã có.

## 4. Làm tiếp và lưu code

Đọc `docs/BAN_GIAO_LAM_TIEP.md` và `docs/THEO_DOI_LAM_TIEP_2026-11-18.md`. Nhánh code làm việc chung là `feature/frontend`; nhánh `handoff/database-2026-11-18` chủ yếu dùng để nhận snapshot database. Có thể restore xong rồi quay về `feature/frontend` để phát triển, vì kết nối User Secrets không gắn với tên nhánh.

Không cần đưa backup mới vào mọi commit sửa code. Database này là ảnh chụp tại thời điểm trong `backup-info.json`, không tự đồng bộ với dữ liệu nhập sau đó.
