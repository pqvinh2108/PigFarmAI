# Cập nhật giao diện và nghiệp vụ — 10/11/2026

## Đã thực hiện
- Sidebar theo vai trò, bổ sung truy cập theo dõi/chốt ngày; nhóm tính năng chưa triển khai được thu gọn.
- Dashboard xanh lá–trắng, số liệu từ phiếu và sổ phát sinh trong phạm vi phân công; bỏ hoạt động và biểu đồ giả.
- Bảng có tìm kiếm tiếng Việt không dấu, trạng thái, số kết quả, phân trang 10 dòng trên trình duyệt.
- Trang đăng nhập responsive với minh họa CSS, hỗ trợ hiện mật khẩu, bàn phím và autofill.
- Kiểm tra phạm vi lô khi duyệt/trả lại/hủy/gửi lại phiếu, kiểm tra phân công hiện tại và tài khoản hoạt động.
- Tài khoản bị tắt bị từ chối đăng nhập và phiên đăng nhập bị kiểm tra lại.
- Kiểm tra ngày đã chốt, lô đã mở đàn, thời điểm phát sinh; lưu xác nhận không phát sinh để không mất khi duyệt sau.
- Khóa giao dịch khi tạo/sửa lô, kiểm tra lại mở đàn dưới khóa, bảo vệ chốt ngày khi còn phiếu chờ.
- Số đàn quá khứ dùng thời điểm phát sinh; kiểm tra số dư theo toàn bộ dòng thời gian và tổng dòng của phiếu.
- Không thêm migration hoặc cập nhật database.

## Kiểm tra
- `dotnet build PigFarmAI.slnx --no-restore`
- `dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj`
- Bộ kiểm tra số đàn độc lập: mở đàn/chết, chết trước mở đàn cùng ngày, tổng giảm vượt đàn, nhập muộn làm âm trung gian, xác nhận chết bằng 0, hết đàn, thứ tự đầu vào.
- Trang đăng nhập được kiểm tra HTTP và Chrome headless. Server preview chạy với `SeedData:Enabled=false` và connection string preview riêng; không dùng database thật.

## Giới hạn và công việc tiếp theo
- Chưa kiểm thử tích hợp SQL Server, tài khoản thật và giao dịch đồng thời. Build và bộ kiểm tra thuần không thay thế các kiểm thử này.
- Tìm kiếm/phân trang chạy trên danh sách đã tải. Với dữ liệu lớn cần chuyển sang phân trang phía server.
- Cân mẫu/kiểm đếm, xuất bán, điều chỉnh/đảo bút toán, khóa kỳ, Excel/chứng từ, tiêm phòng/điều trị và AI vẫn cần triển khai nghiệp vụ.
- Luồng sửa phiếu trả lại, vòng đời kết thúc/mở lại lô và các trường hợp phân công lịch sử cần hoàn thiện thêm.
- Biểu đồ dashboard hiện thể hiện quy mô đàn theo lô, không phải biểu đồ tăng trưởng theo thời gian.
- Tổng số đàn dashboard giới hạn ở các lô đang hoạt động trong phạm vi người dùng.
- Có thể tắt seed khởi động bằng `SeedData:Enabled=false`; mặc định giữ hành vi seed hiện có.