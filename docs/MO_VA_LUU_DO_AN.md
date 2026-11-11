# Mở và lưu đồ án

## Mã nguồn trong VS Code / Antigravity

Mã nguồn nằm tại `C:\Users\mac\PigFarmAI`. Dùng Ctrl+S để lưu file đang sửa hoặc Save All để lưu tất cả.

VS Code: File → Open Workspace from File → chọn `PigFarmAI.code-workspace`. Terminal → Run Task → Chạy PigFarmAI.

Antigravity: mở thư mục `C:\Users\mac\PigFarmAI`, mở Terminal tại thư mục gốc rồi chạy:

```powershell
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Mở http://localhost:5148. Chỉ chạy một phiên web trên cổng này. Không cần chạy lại script tạo database mỗi lần.

## SQL và SSMS

Dữ liệu đã lưu trong SQL Server `localhost\SQLEXPRESS`, database `PigFarmAI`. Đóng SSMS không xóa dữ liệu. Các file truy vấn đã nằm trong `scripts/sql`; dùng File → Open → File trong SSMS để mở chúng. Ctrl+S trong SSMS lưu câu lệnh SQL, không tạo bản sao lưu dữ liệu.

Muốn sao lưu dữ liệu hiện tại: trong SSMS, mở Databases → chuột phải PigFarmAI → Tasks → Back Up. Chọn Full, đích Disk, chọn đường dẫn file `.bak` mà dịch vụ SQL Server được phép ghi; giữ đường dẫn backup mặc định nếu chưa biết chọn thư mục nào. Nhấn OK và chờ thông báo thành công. Ghi lại đường dẫn file và sao chép bản backup ra nơi lưu riêng.

Khi chuyển máy: cần mã nguồn, file `.bak`, .NET SDK và SQL Server. Khôi phục bằng Restore Database trong SSMS rồi cấu hình lại kết nối. User Secrets nằm ngoài mã nguồn, cần đặt lại trên máy mới. Không đưa bản backup hoặc mật khẩu vào Git.

Các tài khoản và vai trò được giữ trong database. Khi mở web bằng cùng trình duyệt, Ghi nhớ đăng nhập giúp giữ phiên đến khi hết hạn hoặc bị thu hồi.
