# Thiết kế mở rộng trợ lý AI PigFarmAI

## 1. Mục tiêu

Chủ trại dùng tài khoản của mình để hỏi về số liệu toàn trại, tiến độ công việc và thông tin quản trị phục vụ giám sát. Ví dụ, Chủ trại có thể hỏi hôm nay ai phụ trách từng lô, lô nào còn phiếu chờ duyệt và số liệu đó lấy từ đâu. Trợ lý tra cứu ở chế độ chỉ đọc để giữ nguyên số liệu gốc và quyền thao tác của từng vai trò.

Thiết kế này mô tả yêu cầu triển khai. Năm phạm vi ở mục 3 đã có trong mã nguồn. Mục dưới đây ghi rõ cách sử dụng tra cứu đích danh hiện tại.

### Tra cứu đích danh

- Dùng mã lô hoặc mã phiếu. Có thể đặt mã trong dấu ngoặc kép, ví dụ “Xem phiếu "PC-001" của lô "LO-A"”.
- Dùng tên hiển thị trong dấu ngoặc kép sau từ chỉ vai trò hoặc đối tượng, ví dụ “Nhân viên "Nguyễn Văn A" đang phụ trách lô nào?”. Nếu trùng tên, thêm mã lô để thu hẹp kết quả.
- Dùng ngày theo dạng ngày/tháng/năm hoặc năm-tháng-ngày. Khoảng ngày hiện áp dụng cho ngày lập phiếu, ngày nhật ký và khoảng phân công theo tên. Kết quả ghi số bản ghi hiển thị trên tổng số bản ghi phù hợp.
- Máy chủ lọc phạm vi được cấp quyền trước khi truy vấn theo tên, mã hoặc ngày. Kết quả và các nguồn dùng cùng phạm vi đã lọc.

## 2. Hiện trạng

| Thành phần | Hành vi hiện tại |
|---|---|
| Phạm vi hỏi | Có ba chế độ: hỏi chung, một lô và tổng hợp toàn trại. Chế độ tổng hợp chỉ lấy các lô đang nuôi trong phạm vi được cấp quyền. |
| Nội dung trả lời | Chủ yếu là chỉ số chăn nuôi như tồn đàn, hao hụt, lượng cám, cân mẫu, ADG và FCR. Nguồn kiểm chứng hiện tập trung vào phiếu và trạng thái nhật ký liên quan. |
| Phân quyền | Chủ trại xem được các lô. Quản lý có thể xem lô đã bắt đầu được phân công, gồm lịch sử sau khi kết thúc phân công. Nhân viên xem lô có phân công đang hiệu lực. Quản trị viên bị chặn khỏi trợ lý AI nghiệp vụ. |
| Lịch sử | Lịch sử được lọc theo tài khoản, chế độ hỏi, lô và khóa quyền. Máy chủ kiểm tra lại phạm vi trước khi lưu và trả kết quả hỏi đáp. |

Nguồn đối chiếu: [Controller trợ lý AI](../src/PigFarmAI.Web/Controllers/TroLyAIController.cs), [Dịch vụ phân quyền chăn nuôi](../src/PigFarmAI.Web/Services/LivestockAuthorizationService.cs), [Dịch vụ gọi OpenAI](../src/PigFarmAI.Web/Services/OpenAiChatService.cs).

## 3. Phạm vi use case nhóm 06

| Use case | Vai trò | Dữ liệu và giới hạn |
|---|---|---|
| **06.01 · Hỏi về chủ đề chung** | Chủ trại, Quản lý, Nhân viên | Kiến thức chung và hướng dẫn thao tác theo quyền. Chế độ này không truy xuất dữ liệu nghiệp vụ để trả lời. |
| **06.02 · Tra cứu dữ liệu lô nuôi** | Chủ trại, Quản lý, Nhân viên | Phân tích một lô xác định. Kiểm tra cả quyền xem lô và quyền xem từng loại dữ liệu, chỉ số và nguồn dẫn. Quyền xem lịch sử của Quản lý được áp dụng theo chính sách hiện hành. |
| **06.03 · Tổng hợp dữ liệu các lô phụ trách** | Quản lý | Tổng hợp các lô có phân công đang hiệu lực tại thời điểm tra cứu. Có thể xem người phụ trách, tiến độ, phiếu chờ duyệt và chỉ số nghiệp vụ trong phạm vi này. |
| **06.04 · Tra cứu công việc được giao** | Nhân viên | Xem phân công của chính mình, các mục kiểm tra chưa hoàn tất, nhật ký cần bổ sung và trạng thái phiếu do mình lập ở lô có phân công đang hiệu lực. |
| **06.05 · Tra cứu dữ liệu toàn hệ thống** | Chủ trại | Tra cứu số liệu của cả lô đang nuôi và lô đã kết thúc. Đọc dữ liệu quản trị phục vụ giám sát theo danh sách trường được phép. |

**Dịch vụ AI (OpenAI)** hỗ trợ tạo câu trả lời. PigFarmAI xác thực người hỏi, áp dụng quyền và chọn dữ liệu trước khi gọi dịch vụ. Quyền đọc bổ sung của Chủ trại chỉ áp dụng trong luồng AI. Các quyền quản trị như gán vai trò, khóa tài khoản hoặc đặt lại mật khẩu vẫn thuộc chức năng quản trị hiện hành.

### Dữ liệu cần hỗ trợ

| Nhóm dữ liệu | Chủ trại | Quản lý | Nhân viên |
|---|---|---|---|
| Chuồng, lô, số liệu đàn | Toàn trại, gồm cả lô đã kết thúc | Trong phạm vi được cấp quyền | Lô đang được phân công và các chỉ số được phép xem |
| Phân công và tiến độ | Ai đang phụ trách lô nào, lịch sử bàn giao và tiến độ toàn trại | Nhân sự và tiến độ của lô thuộc phạm vi quản lý | Phân công của mình và các mục công việc cần hoàn thành |
| Nhật ký, phiếu, sổ phát sinh | Chi tiết và tổng hợp, gồm trạng thái duyệt và chốt | Theo quyền trên lô và loại phiếu | Nhật ký và sổ phát sinh được phép xem, trạng thái phiếu của mình. Áp dụng quyền hiện hành cho các phiếu khác. |
| Kỳ khóa, kế hoạch cám, báo cáo | Trạng thái kỳ, định mức tháng, phân bổ tuần, số liệu thực tế và báo cáo | Kỳ, kế hoạch và báo cáo trong phạm vi được phép | Số liệu cấp cám và thông tin được cấp quyền để thực hiện công việc |
| Tài khoản và vai trò | Tên hiển thị, vai trò, trạng thái tài khoản và phân công liên quan. Có thể tổng hợp thống kê quản trị đã được cấu hình cho Chủ trại. | Thông tin nhân sự cần thiết để điều hành lô phụ trách | Thông tin tài khoản và phân công của mình |

Các trường bí mật như mật khẩu, mã OTP, mã băm mật khẩu, token, khóa API và chuỗi kết nối nằm ngoài phạm vi truy vấn. Chỉ lấy các trường cần cho câu hỏi. Với dữ liệu tài khoản, mặc định dùng tên hiển thị và vai trò thay cho thông tin liên hệ.

## 4. Luồng xử lý đề xuất

1. **Xác thực phạm vi.** Máy chủ lấy tài khoản từ phiên đăng nhập, xác định vai trò và danh sách lô được phép. Phạm vi, mã lô hoặc tên người trong câu hỏi chỉ dùng làm điều kiện tra cứu. Kiểm tra quyền trước khi truy vấn và trước mỗi lần gửi dữ liệu sang OpenAI.
2. **Xác định nhu cầu.** Ánh xạ câu hỏi vào một hoặc nhiều truy vấn đã định nghĩa, chẳng hạn tìm phân công hiện tại, đếm phiếu chờ duyệt hoặc tổng hợp cám theo kỳ. Nếu tên lô trùng, mốc thời gian ảnh hưởng kết quả hoặc phạm vi chưa rõ, hỏi lại ngắn gọn. Tên các lô gợi ý cũng phải được lọc quyền.
3. **Truy xuất chỉ đọc.** Truy vấn với bộ tham số và trường dữ liệu cho phép. Tính số lượng, tỷ lệ, đơn vị và trạng thái tại máy chủ bằng quy tắc nghiệp vụ hiện có. Giới hạn số bản ghi và khoảng thời gian theo từng truy vấn. Chỉ cho phép các truy vấn đã đăng ký, kể cả khi AI hỗ trợ phân loại câu hỏi.
4. **Tạo câu trả lời.** Gửi câu hỏi, dữ kiện cần thiết và phần lịch sử còn đúng phạm vi. Máy chủ đính kèm nguồn đã xác thực. Với câu hỏi về số liệu nghiệp vụ, thiếu nguồn hoặc thiếu dữ liệu thì thông báo rõ phần còn thiếu.
5. **Kiểm tra lại rồi lưu kết quả.** Kiểm tra vai trò, phạm vi lô và quyền đối với dữ liệu đã dùng trước khi trả kết quả. Nếu quyền thay đổi trong lúc chờ, từ chối trả kết quả cũ. Lưu câu trả lời và nguồn của phiên được phép. Áp dụng cùng chính sách khi xem lại, xóa hoặc dùng lịch sử làm ngữ cảnh.

**Quy tắc trình bày.** Đặt kết luận trước. Dùng bảng nếu có nhiều lô, người hoặc mốc thời gian. Kèm phạm vi, kỳ hoặc thời điểm, đơn vị và nguồn. Phân biệt số liệu bằng 0, chưa ghi nhận, đang chờ duyệt và đã chốt. Khi không có quyền, trả thông báo chung để tránh lộ dữ liệu hoặc sự tồn tại của bản ghi ngoài phạm vi.

**Ví dụ.** Với câu hỏi “Hôm nay mỗi Quản lý phụ trách lô nào và lô nào còn phiếu chờ duyệt?”, Chủ trại nhận bảng gồm **Quản lý**, **Lô phụ trách**, **Số phiếu chờ duyệt** và **Nguồn**. Số phiếu do máy chủ đếm theo lô và ngày được hỏi. Trợ lý giải thích kết quả bằng tiếng Việt.

## 5. Thành phần cần chỉnh sửa

| Thành phần | Thay đổi cụ thể |
|---|---|
| [TroLyAIController.cs](../src/PigFarmAI.Web/Controllers/TroLyAIController.cs) | Mở rộng kiểm tra phạm vi tại `ResolveScopeAsync`. Dùng chung quy tắc cho `Ask`, `History` và `ClearHistory`. Chuyển phần dựng ngữ cảnh và nguồn sang dịch vụ truy vấn chỉ đọc để controller điều phối và kiểm tra quyền. |
| [AppConstants.cs](../src/PigFarmAI.Web/Models/Constants/AppConstants.cs) và [OpenAiChatService.cs](../src/PigFarmAI.Web/Services/OpenAiChatService.cs) | Dùng thống nhất mã phạm vi ở hằng số, mô hình yêu cầu và giao diện. Giữ hai chế độ hỏi chung và theo lô. Thêm mã riêng cho ba phạm vi theo vai trò. Giữ ý nghĩa của mã tổng hợp cũ nếu tiếp tục hỗ trợ lịch sử của chế độ đó. |
| [LivestockAuthorizationService.cs](../src/PigFarmAI.Web/Services/LivestockAuthorizationService.cs) và dịch vụ truy vấn AI mới | Dùng lại kiểm tra quyền trên lô. Bổ sung kiểm tra phân công theo thời điểm và quyền xem từng nguồn, từng chỉ số trong luồng AI. Xây truy vấn chỉ đọc cho phân công, nhật ký, phiếu, sổ phát sinh, kỳ khóa, cám, báo cáo và tài khoản. Dùng danh sách trường cho phép theo vai trò để chọn dữ liệu trả về. |
| [OpenAiChatService.cs](../src/PigFarmAI.Web/Services/OpenAiChatService.cs) | Điều chỉnh hướng dẫn trả lời theo định dạng đã thống nhất. Dùng dữ kiện do máy chủ cung cấp để giải thích số liệu. Giữ cấu hình hiện có cho việc gọi API, đồng thời tránh ghi câu hỏi, ngữ cảnh hoặc dữ liệu nhạy cảm vào log vận hành. |
| [Index.cshtml](../src/PigFarmAI.Web/Views/TroLyAI/Index.cshtml), [ai-chat.js](../src/PigFarmAI.Web/wwwroot/js/ai-chat.js) và [_ChatbotWidget.cshtml](../src/PigFarmAI.Web/Views/Shared/_ChatbotWidget.cshtml) | Hiện phạm vi phù hợp với từng vai trò, gợi ý câu hỏi và danh sách lô được phép. Đồng bộ nhãn giữa trang AI và widget. Hiển thị nguồn, trạng thái số liệu, lỗi quyền và yêu cầu bổ sung phạm vi. Hiển thị nội dung do AI trả về theo cách an toàn. |
| [LichSuHoiDapAI.cs](../src/PigFarmAI.Web/Models/Entities/LichSuHoiDapAI.cs) và [ApplicationDbContext.cs](../src/PigFarmAI.Web/Data/ApplicationDbContext.cs) | Kiểm tra giới hạn 12 ký tự của mã phạm vi khi đặt mã mới. Mô hình nguồn hiện bắt buộc có lô và thiên về phiếu. Bổ sung loại nguồn cùng mã tham chiếu phù hợp để lưu nguồn phân công, báo cáo, kỳ khóa hoặc tài khoản. Chỉ tạo migration nếu đổi cấu trúc lưu. Giữ khả năng đọc nguồn phiếu cũ và không đưa lịch sử cũ vào phạm vi mới khi quyền hoặc ý nghĩa phạm vi đã thay đổi. |
| [Program.cs](../src/PigFarmAI.Web/Program.cs) và cấu hình vận hành | Đăng ký dịch vụ truy vấn. Dùng lại giới hạn tần suất hỏi hiện tại và áp dụng giới hạn truy vấn theo nhu cầu. Chỉ bổ sung cấu hình trong `appsettings.json` nếu có tham số vận hành mới. Quy tắc cấp quyền nằm ở máy chủ. |

### Lịch sử và nguồn khi quyền thay đổi

- Khóa lịch sử phải phản ánh tài khoản, phạm vi hỏi, lô, vai trò và các thay đổi chính sách ảnh hưởng đến dữ liệu được đọc. Khi phạm vi phân công đổi, loại lịch sử không còn đủ quyền khỏi kết quả và ngữ cảnh hội thoại.
- Kiểm tra quyền trên các nguồn khi đọc lại lịch sử. Nếu câu trả lời cũ đã chứa dữ liệu nay bị hạn chế, loại cả câu trả lời và nguồn liên quan. Kiểm tra quyền tại đích khi người dùng mở liên kết dẫn nguồn.
- Lưu bản tóm tắt nguồn cần thiết để kiểm chứng, gồm loại nguồn, mã hiển thị, thời điểm và trạng thái khi trả lời. Với nguồn tổng hợp, ghi phạm vi và kỳ tính để người dùng đối chiếu.

## 6. Thứ tự triển khai

1. Chốt danh sách trường Chủ trại được tra cứu trong dữ liệu quản trị và danh sách chỉ số Nhân viên được xem theo từng nguồn.
2. Xây cách phân giải phạm vi, truy vấn chỉ đọc và kiểm tra quyền cho từng loại dữ liệu.
3. Tích hợp các truy vấn vào luồng hỏi đáp. Bổ sung câu trả lời có căn cứ và mở rộng phần lưu nguồn nếu cần.
4. Cập nhật trang trợ lý và widget theo vai trò.
5. Kiểm thử quyền, độ đúng số liệu, nguồn dẫn và khả năng đọc lịch sử cũ trước khi đưa vào sử dụng.

## 7. Tiêu chí nghiệm thu

| Tình huống | Kết quả mong đợi |
|---|---|
| Chủ trại hỏi ai đang phụ trách từng lô và việc nào còn tồn | Trả được người phụ trách, lô, số liệu hoặc trạng thái, thời điểm và nguồn. Chủ trại sử dụng tài khoản của mình. |
| Chủ trại hỏi về lô đã kết thúc hoặc tài khoản Quản lý | Trả về số liệu lô hoặc các trường tài khoản được phép. Mật khẩu, OTP, khóa API và dữ liệu xác thực vắng mặt trong dữ liệu gửi AI và kết quả. |
| Quản lý tổng hợp các lô đang phụ trách | Chỉ tính các lô có phân công hiệu lực. Khi hỏi lịch sử từng lô, áp dụng quyền xem lịch sử riêng. |
| Nhân viên hỏi việc của mình hoặc phiếu do mình lập | Chỉ trả dữ liệu trong phạm vi được cấp. Các chỉ số nhạy cảm hoặc thông tin nguồn bị hạn chế được loại trước khi gọi OpenAI. |
| Tài khoản gửi yêu cầu trực tiếp với phạm vi vượt quyền | Máy chủ từ chối cả truy vấn, lịch sử và thao tác xóa lịch sử vượt quyền. Áp dụng tương tự khi Quản trị viên truy cập trợ lý nghiệp vụ. |
| Quyền bị thu hồi trong lúc chờ trả lời hoặc trước khi mở lịch sử | Câu trả lời và nguồn ngoài quyền không được hiển thị hoặc tái sử dụng. |
| Câu hỏi yêu cầu thay đổi số liệu, duyệt phiếu hoặc gán vai trò | Trợ lý giải thích phạm vi chỉ đọc. Các bảng nghiệp vụ giữ nguyên, còn hệ thống có thể lưu lịch sử hỏi đáp theo quy định. |
| Không có số liệu, có số liệu bằng 0 hoặc dữ liệu chưa chốt | Câu trả lời phân biệt rõ ba trường hợp. Số liệu có kỳ, đơn vị và nguồn đối chiếu. |
| Dịch vụ AI gặp lỗi hoặc hết thời gian chờ | Hiển thị lỗi rõ ràng và không ghi nhận một câu trả lời thành công. |
