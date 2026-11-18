> Cập nhật triển khai sau báo cáo này: xem [Tiến độ 18/11/2026](TIEN_DO_HOAN_THIEN_2026-11-18.md). Bảng dưới giữ hiện trạng tại lần so sánh commit 881e489.

# Đối chiếu cập nhật feature/frontend và việc cần làm tiếp

Ngày kiểm tra: 17/11/2026 (Asia/Bangkok).
Repo: https://github.com/pqvinh2108/PigFarmAI.git
Mốc cũ: 7c04f43. Mốc mới của thành viên: 881e489 (fix: fearute phê duyệt).
So sánh Git: thêm 1 commit, thay đổi 36 file, 3950 dòng thêm và 392 dòng xóa.
Đây là thống kê thay đổi trong code; không phải chứng nhận mọi chức năng đã được kiểm thử giao diện hoặc vận hành thực tế.

## 1. Thành viên đã bổ sung/sửa gì trong commit mới?

| Nhóm | Thay đổi xác nhận trong mã nguồn | Giới hạn |
|---|---|---|
| Phê duyệt | Chặn quản lý tự duyệt phiếu của mình; chủ trại duyệt phiếu quản lý; chặn duyệt trực tiếp từ nháp; có duyệt nhiều phiếu | Cần tiếp tục kiểm tra đồng thời toàn bộ các action tạo/sửa/duyệt và hành vi ngày đã chốt |
| Phiếu điều chỉnh | Có CreateDieuChinh, màn hình nhập và PostDieuChinhPhieuAsync; đảo biến động cũ, ghi mới; đánh dấu phiếu gốc HUY để tránh cộng trùng cám | Chưa hỗ trợ điều chỉnh tiếp phiếu DIEU_CHINH; đang dùng MaNguonNgoai để liên kết nguồn; còn cần rà soát mọi nơi lọc loại phiếu sau điều chỉnh |
| Chỉ số | Thêm LivestockMetricService dùng chung cho giai đoạn, tỷ lệ sống/chết, ADG, FCR, trọng lượng ước tính | Công thức chung không tự bảo đảm controller truyền đúng ngày đo/ngày mở đàn; OpenAI vẫn sai các mốc này trước bản sửa local |
| Giai đoạn | Chuẩn hóa chính 1–30, 31–70, 71–110 và trên 110 ngày | Còn vài nhãn/nhắc cân viết cứng cần dọn; chưa phải quy tắc sinh học được tự động xác thực |
| Cảnh báo | Có cảnh báo chết đột biến trong ngày và cảnh báo mẫu cân ít; gợi ý giảm cám theo số heo chết | Ngưỡng và định mức đang là quy tắc ứng dụng, cần nhóm thống nhất/cấu hình theo trại |
| Kế hoạch cám | Thêm FeedQuotaService: quỹ tháng → phân bổ 4 tuần → lệnh cấp ngày theo số đàn | Lưu App_Data/feed_quotas.json; chưa phải quản lý kho, chưa có giao dịch SQL/liên tiến trình, cần kiểm tra nhất quán khi đổi quỹ tháng |
| Nhật ký ngày | Cộng nhiều bữa cám; chốt nhiều lô; chốt tuần tự; chốt bù; mở chốt kèm ghi chú | Chốt ngày khác khóa kỳ; chính sách nhập/duyệt ngày đã chốt cần thống nhất và kiểm thử riêng |
| Báo cáo | Mở rộng báo cáo và màn hình nghiệm thu/quyết toán lô Settlement | Không đồng nghĩa đã có kế toán tài chính hoặc sổ kho hoàn chỉnh |
| Giao diện | Sửa dashboard, danh sách phiếu, form chăm sóc/cân mẫu, điều hướng, hiển thị nghiệp vụ | Chưa xác nhận bằng thao tác trình duyệt/mobile trong phiên này |
| Kiểm thử | Thêm ca chỉ số, định mức cám và quy tắc phê duyệt | Nhiều ca cũ tính lại biểu thức trên dữ liệu giả, chưa gọi controller/dịch vụ phân quyền thật |

## 2. So với danh sách việc cần làm trước đó

| Mục | Hiện trạng sau commit mới |
|---|---|
| Điều chỉnh phiếu/đảo bút toán | Đã có triển khai, thay vì thiếu hoàn toàn; còn cần hoàn thiện các nhánh đặc biệt và đọc dữ liệu sau điều chỉnh |
| Khóa kỳ tháng | Chưa có bảng/quy trình KyKhoa; menu vẫn dẫn về nhật ký ngày |
| Kiểm đếm thực tế | Chưa có luồng lập/duyệt KIEM_DEM và xử lý chênh lệch hoàn chỉnh |
| Thống nhất chỉ số | Có tiến triển lớn nhờ service chung; còn phải đối chiếu nguồn dữ liệu/ngày đo ở từng màn hình |
| OpenAI | Đã dùng metric service, nhưng các lỗi ngày/ADG, scope và lịch sử tài khoản vẫn còn ở commit mới; đã sửa local trong phiên này |
| Phân quyền/đồng thời | Có nguyên tắc 4 mắt, nhưng commit mở quá rộng quyền theo lô đang hoạt động; đã siết lại local và kiểm thử SQL |
| Tiêm phòng/điều trị/chứng từ | Chưa có module hoàn chỉnh tương ứng đặc tả; có hằng số hoặc trường ghi chú chưa đủ |
| Excel/báo cáo/hiệu năng | Có chức năng và kiểm thử nền; chưa kiểm thử toàn diện dữ liệu lớn/concurrency/nhập lỗi |
| Kiểm thử SQL/toàn luồng | Phiên này bổ sung và chạy SQL thật cho các ca dưới đây; còn thiếu kiểm thử HTTP/cookie/antiforgery và giao diện toàn luồng |

## 3. Các sửa đổi local đã làm tiếp trên 881e489

1. Khôi phục giới hạn theo phân công: chủ trại toàn trại; quản lý xem lịch sử các lô từng phụ trách, ghi/duyệt phải có phân công còn hiệu lực; nhân viên không được tự truy cập mọi lô khi chưa có phân công.
2. Giữ bản vá OTP trước đó: tối đa 5 lần thử, chuẩn hóa email, chỉ một lần xác thực thành công kể cả đồng thời.
3. AI trả 400 cho scope/LoId không hợp lệ và câu hỏi trên 2000 ký tự; trả 403 khi lô ngoài quyền, không gọi nhà cung cấp để diễn giải việc từ chối.
4. AI lấy ngày bắt đầu từ chi tiết mở đàn và dùng ngày cân mẫu cho ADG; nhận diện phiếu mở đàn đã được thay thế bằng DIEU_CHINH thông qua loại chi tiết.
5. Ngữ cảnh AI phân biệt trọng lượng/FCR ước tính và số đo; phạm vi tổng hợp ghi rõ là các lô được phép xem.
6. Lịch sử widget đổi sang khóa có tài khoản + scope + LoId; xóa khóa cũ dùng chung và làm mới hội thoại khi đổi phạm vi/lô. Phần này đã build Razor nhưng chưa kiểm thử trong trình duyệt.
7. Nhãn có API key không còn khẳng định đã kết nối thành công. Không hướng dẫn đưa key vào appsettings trên giao diện.
8. Điều chỉnh bắt buộc có transaction; sau khi lấy khóa SQL, tải lại trạng thái phiếu gốc và phiếu điều chỉnh, kiểm tra liên kết trước khi ghi. Hai yêu cầu cạnh tranh không được áp dụng cùng một phiếu gốc.
9. Bộ checks tham chiếu assembly web để kiểm thử đúng triển khai thật; thêm tùy chọn --sql.

## 4. Bằng chứng kiểm tra

- Baseline 881e489: build thành công, bộ checks sẵn có đạt.
- Sau sửa local: bộ checks/OTP đạt; migrations không lệch model.
- SQL Express local: chạy migrations trong database PigFarmAI_Checks_<GUID> riêng, không đọc connection string ứng dụng.
- Gọi dịch vụ phân quyền thật với chủ trại/quản lý/nhân viên/admin: lô đang phân công, lô không được phân công, phân công hết hạn/tương lai, nhân viên chưa có phân công.
- Gọi TroLyAIController với chat giả lập: ngoài quyền trả 403 và không gọi provider; sai scope/thiếu lô/câu hỏi dài bị từ chối.
- Tạo hồ sơ trước ngày nhập đàn 20 ngày, cân sau nhập đàn 10 ngày: AI dùng đúng 20 ngày nuôi và ADG 1000 g/ngày từ hai số cân 20 → 30 kg.
- Sổ thật: mở 100, chết nhầm 10, bán 20 → tồn 70; điều chỉnh chết còn 2 → tồn 78; số dư lịch sử trước bán là 98.
- Cám 1000 → 100 kg sau điều chỉnh: truy vấn phiếu chính thức chỉ còn 100 kg; chi tiết gốc giữ nguyên.
- Hai context đã đọc cùng phiếu xuất bán, cùng gửi điều chỉnh: chỉ một yêu cầu được ghi; tồn cuối là 83 hoặc 88 tùy yêu cầu thắng, không bị giảm hai lần.
- Database thử được xóa trong finally; không áp dụng migration lên database trại hiện có.
- Chưa gọi OpenAI thật (chưa xác nhận key/hạn mức), chưa kiểm thử giao diện bằng trình duyệt. Máy không có Node nên chưa chạy kiểm tra JavaScript bằng Node.

Lệnh chạy:

```powershell
dotnet build PigFarmAI.slnx
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj
# Tạo và dọn đúng database thử riêng trên .\SQLEXPRESS:
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --sql
```

## 5. Thứ tự tiếp tục

- [ ] Hoàn thiện điều chỉnh: các truy vấn mở đàn/cân mẫu/checklist cần đọc đủ phiếu thay thế; sửa tiếp phiếu đã điều chỉnh; phân biệt thời điểm ghi sổ và thời điểm hiệu lực bút toán đảo; thử rollback khi điều chỉnh làm âm đàn và ảnh hưởng ngày đã chốt.
- [ ] Khóa kỳ theo tháng và kiểm tra tại mọi đường ghi/duyệt, nhập Excel, điều chỉnh.
- [ ] Kiểm đếm thực tế và quy trình duyệt chênh lệch, không ghi đè tồn đàn.
- [ ] Thống nhất chính sách ngày đã chốt/nhập muộn; rà soát tạo/sửa/duyệt hàng loạt và nhật ký kiểm toán.
- [ ] Làm bền dữ liệu kế hoạch cám (lưu SQL hoặc cơ chế phù hợp), không âm/vượt tổng quỹ khi cập nhật, kiểm tra đồng thời và audit; quyết định có làm sổ kho không.
- [ ] Đối chiếu chỉ số giữa tất cả màn hình, gồm sau điều chỉnh mở đàn/cân mẫu/xuất bán; dọn các nhãn lịch cũ.
- [ ] Kiểm thử chat theo tài khoản/phạm vi trong trình duyệt; thử API thật với key riêng trên máy và dữ liệu mẫu được phép gửi.
- [ ] Tiêm phòng/điều trị và chứng từ theo phạm vi nhóm thống nhất.
- [ ] Kiểm thử HTTP/giao diện trên 4 vai trò, nhập Excel lỗi/trùng/dữ liệu lớn, hiệu năng truy vấn và kế hoạch sao lưu.
- [ ] Cập nhật README, hướng dẫn database/cấu hình, tình trạng chức năng và bàn giao.

## 6. Bảo toàn công việc cũ

- Trước cập nhật đã lưu toàn bộ sửa src/tests cũ bằng stash có mô tả `codex-backup-before-881e489-otp-and-corrections`.
- Bản điều chỉnh cũ và migration AddTicketCorrections nằm trong bản sao lưu; không chép đè chức năng mới của thành viên, không áp dụng migration đó.
- Chỉ lấy lại OtpService và OtpChecks từ bản sao lưu, tích hợp với code mới.
- Hai file TONG_HOP_CONG_VIEC_2026-11-11.md/.docx của người dùng giữ nguyên.
- Chưa commit/push các sửa đổi local trong phiên này. Không tự áp dụng cả stash vì sẽ có thay đổi trùng chức năng mới.