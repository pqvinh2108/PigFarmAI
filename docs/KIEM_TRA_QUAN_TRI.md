# Kiểm tra quản trị tài khoản

Thực hiện trên database SQL Server thử nghiệm, không dùng dữ liệu production.

- Khi chưa có admin, hai tài khoản đồng thời xác nhận khởi tạo: chỉ một tài khoản được cấp ADMIN. Tài khoản thắng chỉ có vai trò ADMIN và vào được danh sách người dùng ngay sau chuyển hướng.
- Tài khoản bị ngừng hoạt động không được khởi tạo admin.
- Gán vai trò không thuộc danh sách hoặc chưa tồn tại trong database: hiển thị lỗi, giữ nguyên quyền cũ.
- Gán quyền bình thường: tài khoản chỉ còn vai trò được chọn. Nếu thao tác Identity thất bại sau bước xóa quyền, giao dịch phải khôi phục quyền cũ.
- Admin đang hoạt động cuối cùng không được hạ quyền hoặc bị khóa. Hai admin đồng thời hạ quyền nhau phải giữ lại ít nhất một admin hoạt động.
- Admin tự hạ quyền khi còn admin khác: chuyển về trang chủ, phiên đăng nhập nhận quyền mới.
- Không cho phép tự khóa tài khoản đang đăng nhập.
- Khóa tài khoản khác: phiên cũ bị từ chối ở yêu cầu tiếp theo. Mở khóa trước khi phiên cũ gửi yêu cầu cũng không làm phiên đó có hiệu lực trở lại; người dùng phải đăng nhập lại.
- Khi cập nhật trạng thái thất bại, không hiển thị thông báo thành công và database giữ nguyên trạng thái.

Các thao tác khởi tạo, đổi quyền và đổi trạng thái dùng chung khóa giao dịch `PigFarmAI.AdminManagement` qua `sp_getapplock`, kể cả khi chạy nhiều web instance. Các công cụ sửa trực tiếp database và seed không đi qua khóa này; không chạy chúng đồng thời với bài kiểm tra.

Kiểm tra biên dịch và bộ kiểm tra độc lập từ thư mục gốc:

```powershell
dotnet build PigFarmAI.slnx
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj
```
