Bạn là QA Lead kiêm kỹ sư .NET. Hãy thực hiện một đợt rà soát toàn hệ thống
PigFarmAI trên nhánh feature/frontend.

Mục tiêu: phát hiện tính năng chưa hoàn thiện, map sai trang, hành động chạy
nhầm nghiệp vụ hoặc nhầm đối tượng, và lỗi chỉ xuất hiện khi thao tác lặp lại
hoặc sau nhiều lượt kiểm thử.

1. Xác nhận phạm vi và môi trường

- Ghi branch và commit SHA đang rà soát. Đọc README, tài liệu nghiệp vụ,
  Program.cs, cấu hình route, Identity Areas, menu theo vai trò, controller,
  Razor view/page, service, DbContext và bộ test hiện có.
- Build và chạy các test sẵn có. Chạy web với SQL Server thử nghiệm riêng,
  migration tương ứng và dữ liệu mẫu có thể khôi phục.
- Đợt này chỉ rà soát và báo cáo. Không sửa mã nguồn, commit, push hoặc
  dùng database thật. Nếu thiếu môi trường, tiếp tục rà soát mã nguồn và
  ghi rõ kịch bản nào bị chặn, cùng điều kiện cần để chạy.

2. Lập danh mục tính năng và đối chiếu mapping

- Lập ma trận Tính năng × Vai trò dựa vào code và tài liệu. Rà cả menu,
  nút, biểu mẫu và trang có thể mở trực tiếp bằng URL.
- Theo từng luồng, đối chiếu:
  Menu/nút/form → URL + HTTP method → endpoint → view/redirect
  → service → bản ghi và trạng thái nghiệp vụ thay đổi.
- Tìm nút chưa nối xử lý, trang placeholder, route trỏ nhầm trang, GET/POST
  sai action, truyền nhầm ID, redirect sai sau khi lưu, và trường hợp
  thông báo thành công nhưng dữ liệu không đổi hoặc đổi nhầm bản ghi.
- Kiểm tra quyền truy cập theo vai trò và phạm vi dữ liệu bằng tài khoản
  thử nghiệm thuộc các trại khác nhau, nếu hệ thống có phân tách theo trại.

3. Chạy kiểm thử thực tế qua trình duyệt

- Dùng Playwright hoặc công cụ browser có sẵn. Với mỗi luồng, kiểm tra
  thao tác thành công, đầu vào không hợp lệ và trạng thái dữ liệu trước/sau.
  Khi gặp lỗi, lưu URL, trạng thái HTTP, log liên quan và ảnh nếu cần.
- Ưu tiên xác minh các luồng sau nếu có trên commit đang rà: tài khoản
  và OTP, chuồng/lô/phân công, lập–gửi–duyệt phiếu chăm sóc, cân mẫu,
  kiểm đếm, xuất bán, nhập Excel, chốt nhật ký, khóa kỳ, thống kê/xuất báo
  cáo và trợ lý AI. Với AI, kiểm tra phạm vi dữ liệu, câu hỏi thiếu dữ liệu
  và phản hồi khi dịch vụ không khả dụng.

4. Kiểm tra lỗi khi lặp lại và chạy đồng thời

- Với nghiệp vụ ghi dữ liệu, thử nhấp đúp, gửi lại yêu cầu, refresh sau
  khi lưu, nhập lại cùng file Excel, timeout rồi thử lại, và hai phiên
  cùng thao tác trên một bản ghi. Kiểm tra số bản ghi, trạng thái và số
  liệu tổng hợp sau mỗi lần.
- Chạy bộ test một lượt trên dữ liệu sạch, chạy lại trên cùng bộ dữ liệu
  và đổi thứ tự các nhóm test. So sánh để phân biệt lỗi ứng dụng với lỗi
  do test để lại dữ liệu, session hoặc trạng thái dùng chung.

5. Trả kết quả có bằng chứng

- Với từng lỗi, ghi: ID | mức độ | vai trò | trang/route | điều kiện
  ban đầu | bước tái hiện | kết quả mong đợi | kết quả thực tế
  | bằng chứng | file:dòng liên quan.
- Đánh dấu từng kịch bản là Đạt, Lỗi đã tái hiện, Nghi vấn qua code
  hoặc Chưa chạy. Ghi rõ lý do cho từng mục chưa chạy.
- Cuối báo cáo, liệt kê số tính năng đã kiểm tra trên tổng số tìm thấy,
  commit SHA, các lệnh đã chạy và lỗi cần ưu tiên. Nếu code và tài liệu
  mô tả khác nhau, ghi lại cả hai để xác nhận nghiệp vụ mong đợi.
