# Tiến độ hoàn thiện nghiệp vụ — 18/11/2026

Mốc nguồn: feature/frontend, commit 881e489; các thay đổi dưới đây đang ở local, chưa commit/push.
Báo cáo này cập nhật tiến độ sau docs/DOI_CHIEU_FRONTEND_881e489.md; không thay thế bản so sánh commit lịch sử.

## 1. Trạng thái theo danh sách ưu tiên

| Mục | Công việc đã triển khai | Còn lại |
|---|---|---|
| 1. Điều chỉnh phiếu | Nhận diện nghiệp vụ qua dòng chi tiết; hỗ trợ điều chỉnh tiếp phiếu thay thế, kể cả kiểm đếm; bảo toàn thông tin nguồn/chứng từ; kiểm tra hình dạng/số liệu; chặn âm đàn, ngày đã chốt và kỳ khóa; tách thời điểm hiệu lực với ngày ghi sổ; cập nhật bằng chứng cám; chống hai yêu cầu cùng thay một nguồn | Kiểm thử giao diện/HTTP toàn luồng và dữ liệu legacy đa dạng hơn |
| 2. Khóa kỳ tháng | Có KyKhoa, màn hình /KhoaKy, khóa/mở theo lô; chỉ chủ trại thao tác; lý do và audit; unique lô/tháng; chặn phiếu dở/nhật ký chưa chốt/kiểm đếm chưa khớp; kiểm tra mọi đường SaveChangesAsync có dữ liệu theo ngày | Thử vận hành giao diện và chính sách mở kỳ trên dữ liệu mẫu của nhóm |
| 3. Kiểm đếm | Có /KiemDem: lập/sửa/gửi phiếu, duyệt theo quy trình 4 mắt, lưu số sổ lúc duyệt, đối chiếu lại sau xử lý chứng từ; không tự ghi đè tồn; chặn khóa kỳ/kết thúc lô khi còn lệch; sửa số đếm sai qua điều chỉnh của chủ trại | Kiểm thử giao diện và dữ liệu lớn |
| 4. Chỉ số | Dashboard/chi tiết/AI lấy ngày mở đàn; ADG tổng kỳ dùng ngày cân cuối; mẫu cân xếp theo ngày đo; báo cáo nhận ngày mở đàn sau điều chỉnh; đọc được phiếu thay thế; chuẩn hóa độ làm tròn mẫu cân và nhãn lịch | Rà soát thêm các màn hình phụ/biên bản trên dữ liệu lứa nuôi thực tế |
| 5. OpenAI | Giữ bản sửa phân quyền/scope, giới hạn đầu vào, nhãn ước tính, lịch sử theo tài khoản/lô; controller đã được gọi với dữ liệu SQL thật và nhà cung cấp giả lập | Chưa gọi API thật; chưa kiểm thử widget/lịch sử bằng trình duyệt |
| 6. Kiểm thử | Có kiểm thử SQL thật: giao dịch, rollback âm đàn, điều chỉnh tiếp, ngày chốt, ghi vào kỳ khóa, duyệt đồng thời, kiểm đếm và đối chiếu số liệu giữa controller | Chưa bao phủ toàn bộ HTTP/cookie/antiforgery, Excel đồng thời và thao tác giao diện |
| 7. Thú y/chứng từ | Các trường chứng từ hiện có của phiếu được bảo toàn khi điều chỉnh | Chưa có module tiêm phòng/điều trị và đính kèm chứng từ hoàn chỉnh; không đánh dấu đã xong |
| 8. Excel/báo cáo/hiệu năng/tài liệu | Các đường nhập Excel cùng chịu kiểm tra kỳ khóa tại DbContext; thêm index phiếu/chi tiết/phân công/audit; cập nhật hướng dẫn và bộ kiểm thử | Còn test Excel end-to-end vào kỳ khóa, benchmark dữ liệu lớn, tính bền/đồng thời của quỹ cám JSON |

## 2. Cách sử dụng

### Điều chỉnh

- Mở phiếu chính thức → Lập Phiếu Điều Chỉnh.
- Điền số liệu đúng và lý do; chủ trại duyệt hoặc quản lý gửi chủ trại duyệt.
- Các dòng phiếu gốc giữ nguyên; phiếu cũ hết hiệu lực, phiếu thay thế được dùng trong báo cáo.
- Phiếu thay thế vẫn có thể lập điều chỉnh tiếp; kiểm đếm cũng sửa sai qua luồng này.
- Nếu ngày gốc/ngày mới đã chốt: mở chốt trước. Nếu tháng đã khóa: chủ trại mở lại kỳ có lý do trước, sau xử lý thì khóa lại.
- GhiSoLuc là thời điểm thực sự ghi sổ; PhatSinhLuc trên bút toán đảo giữ thời điểm hiệu lực lịch sử. Bút toán đảo cũ có trường mới NULL vẫn dùng cách đọc trước đây.

### Khóa kỳ

- Menu Khóa kỳ theo tháng → chọn lô, tháng đã kết thúc, nhập lý do.
- Không khóa được khi còn phiếu nháp/chờ duyệt/trả lại trong tháng, nhật ký hiện có chưa chốt hoặc kiểm đếm chưa đối chiếu/không khớp.
- Kỳ khóa chặn cả thay đổi đầu phiếu, dòng chi tiết, nhật ký và ghi sổ, gồm phiếu chỉ có cám/cân mẫu, duyệt nhiều phiếu và nhập Excel.
- Đổi ngày của một dòng ra khỏi tháng đã khóa hoặc xóa dòng cũ cũng bị chặn.
- Chỉ chủ trại mở lại kỳ, bắt buộc lý do; quản lý chỉ xem kỳ trong phạm vi được phép.
- Kiểm tra dùng cùng khóa hàng Lô với ghi sổ để tránh việc khóa tháng và ghi dữ liệu đi qua nhau.
- Không tự tạo nhật ký cho những ngày chưa ghi; việc đối soát đầy đủ hồ sơ trước khóa kỳ vẫn cần người vận hành xác nhận.

### Kiểm đếm

- Menu Kiểm đếm thực tế → chọn lô, thời điểm, số thực tế và cách kiểm đếm → gửi duyệt.
- Nhân viên lập thì quản lý/chủ trại duyệt; quản lý lập cần chủ trại duyệt.
- Hệ thống lưu số sổ tại thời điểm kiểm đếm khi duyệt. Chênh lệch = thực tế − số sổ đang được đối chiếu.
- Phiếu kiểm đếm không sinh bút toán tăng/giảm đàn.
- Khi lệch: tìm chứng từ thiếu/sai, lập phát sinh phù hợp hoặc điều chỉnh phiếu sai; sau đó nhấn Đối chiếu lại.
- Chỉ xác nhận đối chiếu được khi số sổ khớp số thực tế. Nếu gõ sai số đếm của phiếu đã duyệt, chủ trại lập điều chỉnh phiếu kiểm đếm.

## 3. Migrations và chạy trên máy phát triển

Có ba migration mới:

1. AddMonthlyPeriodLocksAndLedgerEffectiveTime: bảng khóa kỳ và thời điểm hiệu lực bút toán đảo.
2. AddStockCountReconciliation: số sổ tại lúc duyệt và thời điểm đối chiếu của dòng kiểm đếm.
3. AddOperationalLookupIndexes: index theo lô/trạng thái/loại phiếu, loại ghi nhận/thời gian/phiếu, phân công theo nhân sự và lịch sử theo phiếu.

Chưa áp dụng các migration này lên database trại hiện có. Trước khi chạy web bản này, dùng đúng database phát triển đã chọn và áp dụng migrations:

```powershell
dotnet ef database update --project src/PigFarmAI.Web
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Build không tự cập nhật database. Đưa code mới vào chạy trên schema cũ sẽ thiếu bảng KyKhoas/các cột mới.

## 4. Kiểm tra đã thực hiện

```powershell
dotnet build PigFarmAI.slnx
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --sql
dotnet ef migrations has-pending-model-changes --project src/PigFarmAI.Web
```

Bộ --sql tạo database PigFarmAI_Checks_<GUID> trên .\SQLEXPRESS, chạy migrations, gọi dịch vụ/controller thật với Identity/SQL thật, rồi xóa đúng database được tạo trong lần chạy. Không lấy connection string của ứng dụng và không đọc/sửa database trại.

Các nhóm ca kiểm tra:

- Phân quyền theo phân công đang hiệu lực/hết hạn/tương lai, nhân viên chưa phân công, quản lý xem lịch sử, Admin bị chặn dữ liệu chăn nuôi.
- OpenAI từ chối lô ngoài quyền trước khi gọi provider; sai scope/thiếu lô/câu hỏi dài; ADG từ hai số cân và ngày mở đàn khác ngày tạo hồ sơ.
- Điều chỉnh số chết/cám; số dư lịch sử; hai context duyệt cạnh tranh; rollback cả phiếu và sổ khi điều chỉnh làm âm đàn.
- Ngày đã chốt chặn điều chỉnh; mở chốt cho phép xử lý; thời điểm ghi sổ đảo là hiện tại nhưng hiệu lực ở lịch sử.
- Điều chỉnh tiếp một phiếu thay thế, cám sửa về 0 không giữ cờ cấp cám cũ.
- Khóa kỳ chỉ chủ trại; chặn hồ sơ dở; khóa lặp không nhân bản; ghi phiếu cám, sửa đầu phiếu, đổi ngày, xóa chi tiết, mở chốt trong kỳ khóa đều bị từ chối; mở kỳ có audit.
- Nhân viên gửi kiểm đếm qua controller; quản lý duyệt; số đếm không làm thay đổi sổ; chỉ đối chiếu sau khi có chứng từ hợp lệ; chủ trại điều chỉnh số kiểm đếm, kể cả điều chỉnh tiếp.
- Controller dashboard/báo cáo/chi tiết lô khớp ngày nuôi, ADG và FCR sau điều chỉnh.

Chưa kiểm thử trình duyệt hoặc OpenAI thật. Index mới chưa được benchmark dữ liệu lớn; không suy diễn rằng mọi vấn đề hiệu năng đã giải quyết.

## 5. Việc tiếp theo

- Hoàn thiện module tiêm phòng/điều trị và chứng từ có phân quyền.
- Kiểm thử HTTP/giao diện 4 vai trò, nhất là form lỗi, trả lại/sửa lại, lịch sử chat và mobile.
- Chạy OpenAI thật với key cấu hình riêng trên máy, dữ liệu mẫu được phép gửi và hạn mức phù hợp.
- Kiểm thử Excel vào kỳ khóa/nhập trùng/đồng thời; tối ưu các truy vấn N+1 và kiểm tra kế hoạch truy vấn với dữ liệu lớn.
- Làm bền dữ liệu quỹ cám hiện lưu JSON và kiểm tra tổng phân bổ khi đổi hạn mức.
- Hoàn thiện các ca nhập muộn và chốt ngày theo chính sách nhóm thống nhất; không coi tất cả ca của mục 6 đã được bao phủ.