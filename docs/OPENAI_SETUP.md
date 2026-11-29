# Kích hoạt OpenAI API

Tại Terminal trong D:\PigFarmAI:

```powershell
dotnet user-secrets set "OpenAI:ApiKey" "THAY_BANG_API_KEY_CUA_BAN" --project src/PigFarmAI.Web
dotnet user-secrets set "OpenAI:Model" "gpt-4.1-mini" --project src/PigFarmAI.Web
```

Thay phần THAY_BANG_API_KEY_CUA_BAN bằng key thật trên máy của bạn, không gửi key vào chat hoặc commit vào Git. Không dùng nguyên chuỗi ví dụ làm key.

Dừng web cũ (Ctrl+C), chạy lại:

```powershell
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Đăng nhập và mở http://localhost:5148/TroLyAI . Hỏi một câu ngắn để kiểm tra.

Máy chủ production dùng biến môi trường `OpenAI__ApiKey` và `OpenAI__Model`; cũng hỗ trợ `OPENAI_API_KEY`. User Secrets chỉ tự nạp trong Development.

API key phải có quyền gọi model và tài khoản API có hạn mức. Cấu hình key chưa có nghĩa đã kết nối thành công. Trang chat sẽ báo lỗi xác thực, hạn mức, model hoặc kết nối theo phản hồi thực.

## Kiểm tra kết nối thật (tùy chọn)

Để gửi một câu hỏi mẫu không chứa dữ liệu trang trại qua Responses API, đặt key trong biến môi trường của Terminal hiện tại rồi chạy:

```powershell
$env:OPENAI_API_KEY = "<key-cua-ban>"
$env:OPENAI_MODEL = "gpt-4.1-mini"
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --openai-live
Remove-Item Env:OPENAI_API_KEY
Remove-Item Env:OPENAI_MODEL
```

Lệnh gọi API thật có thể phát sinh phí. Bộ kiểm tra chỉ báo thành công và độ dài câu trả lời; không in câu trả lời hoặc API key. Không nhập dữ liệu thật của trại vào phép thử này.

## Phạm vi
- Backend dùng HttpClient gọi https://api.openai.com/v1/responses; không đưa key xuống trình duyệt.
- Hỏi đáp kiến thức chung, tối đa 2000 ký tự/câu, tối đa 6 lượt lịch sử và 12000 ký tự lịch sử.
- Chỉ người dùng đã đăng nhập và có một trong bốn vai trò mới truy cập được; POST kiểm tra antiforgery.
- Giới hạn 10 yêu cầu/phút/tài khoản trong mỗi tiến trình, không tự retry các yêu cầu có thể tính phí.
- Thời gian chờ phía server 45 giây; tối đa 1200 output tokens; `store:false`.
- Không đọc hoặc gửi dữ liệu database, không chạy SQL/tool hoặc sửa dữ liệu. Tra cứu số liệu theo phân quyền chưa triển khai.
- Nội dung chat vẫn được gửi đến OpenAI để xử lý; store:false không đồng nghĩa không có mọi hình thức lưu giữ phía nhà cung cấp.
- Không ghi nội dung câu hỏi, câu trả lời hay key vào log ứng dụng; không lưu hội thoại vào database/localStorage.
- Frontend hiển thị phản hồi bằng textContent, không thực thi HTML từ AI.

Tài liệu chính thức: https://developers.openai.com/api/docs/guides/migrate-to-responses
Model cấu hình mặc định: https://developers.openai.com/api/docs/models/gpt-4.1-mini
