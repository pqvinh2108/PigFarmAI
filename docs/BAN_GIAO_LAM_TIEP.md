# Bàn giao PigFarmAI để làm tiếp

dotnet watch --project .\src\PigFarmAI.Web\PigFarmAI.Web.csproj run -- --urls "https://localhost:7043;http://localhost:5000"
Nhánh làm việc: `feature/frontend`. Xem commit mới nhất bằng `git log -1 --oneline`.

## Lấy bản mới

Máy chưa có repo:

```powershell
git clone --branch feature/frontend https://github.com/pqvinh2108/PigFarmAI.git
cd PigFarmAI
```

Máy đã có repo: lưu/commit phần đang sửa trước, rồi chạy tại thư mục repo:

```powershell
git switch feature/frontend
git pull --ff-only origin feature/frontend
```

## Trạng thái đã kiểm tra

- Có 8 migrations (migration 8 chuyển kế hoạch cám sang SQL có concurrency token RowVersion). Database phát triển trên máy bàn giao đã backup/verify và cập nhật đủ; database trên máy khác cần tự kiểm tra/cập nhật.
- Sửa đăng nhập email khác username, kiểm tra quyền trên form nhận mã lô, ngày nuôi trong chi tiết phiếu và loại bỏ xác thực cookie/SQL cho asset công khai.
- HTTP và Edge đã đạt luồng mẫu với 4 vai trò: mở đàn, chăm sóc, trả lại/sửa/gửi duyệt, cân mẫu, điều chỉnh, kiểm đếm, xuất hết đàn và kết thúc lô.
- Đã kiểm tra dashboard 3 vai trò chăn nuôi, cookie bị thu hồi khi khóa tài khoản, startup từ chối thiếu migrations, và responsive/menu 4 vai trò.
- Build web/checks đạt 0 lỗi, 0 cảnh báo. Kết quả và giới hạn cụ thể trong `docs/THEO_DOI_LAM_TIEP_2026-11-18.md`.

## Cấu hình trên máy người nhận

Cần .NET 10 SDK, SQL Server Express và Edge nếu chạy browser checks. Mở repo trong VS Code hoặc Antigravity.

Database, User Secrets, API key, file backup và ảnh kiểm thử không được đưa lên GitHub. Muốn giữ dữ liệu cũ, cần nhận file `.bak` riêng rồi restore bằng SSMS; kế hoạch cám JSON (nếu có) cũng cần sao chép riêng theo `docs/BAT_DAU_TREN_MAY_MOI.md`. Không dùng mật khẩu hoặc API key của người bàn giao trong source.

Sau khi chọn đúng SQL Server phát triển, chạy script setup (thay instance nếu cần). Script sẽ ghi kết nối Windows Authentication vào User Secrets, restore dependencies/tools, xuất SQL và backup/verify database tồn tại trước khi migrate:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Setup-Database.ps1 -Server 'localhost\SQLEXPRESS' -Apply
dotnet run --project src/PigFarmAI.Web --launch-profile http
```

Mở http://localhost:5148. Tài khoản cũ chỉ có khi restore database cũ. Database mới cần tạo tài khoản theo README, không tự có mật khẩu chung trong code. Đọc `docs/SQL_SERVER.md` trước khi đổi kiểu đăng nhập SQL hoặc database đích.

## Lệnh kiểm tra

```powershell
dotnet build PigFarmAI.slnx
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --sql
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --http
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --browser
```

SQL/HTTP/browser checks tạo và dọn database GUID riêng trên `.\SQLEXPRESS`, không dùng database trại. Dừng web trước khi build nếu gặp lỗi file đang được sử dụng. Sửa riêng menu/layout có thể chạy `--responsive` thay cho vòng browser đầy đủ.

## Thứ tự làm tiếp

1. [ĐÃ XONG] Làm bền kế hoạch cám: Đã chuyển sang bảng SQL `KeHoachCams` (Migration 8), có `RowVersion` chống ghi đè đồng thời, kiểm tra kỳ khóa tại `PeriodWriteGuard`, tự động chuyển dữ liệu cũ từ JSON và bổ sung kiểm thử SQL.
2. Kiểm thử nhập lô và mở đàn từ Excel với kỳ khóa, dữ liệu lỗi/trùng, nhập đồng thời và tệp lớn.
3. Chứng từ theo quyền đã có trên trang chi tiết phiếu. Áp dụng migration `AddTicketAttachments` để tạo bảng lưu chứng từ riêng tư trong SQL Server.
4. Nghiệp vụ nhập muộn/chốt ngày/mở lại lô và hiệu năng với dữ liệu lớn.
5. Áp dụng migration `AddAiConversationHistory` để lưu lịch sử hỏi đáp và nguồn số liệu. Kiểm thử OpenAI thật bằng key riêng và dữ liệu mẫu được phép gửi.
6. Áp dụng migration `AddAdminSystemSettings` để dùng cấu hình hỏi đáp AI trong mục **Cấu hình hệ thống** của Admin.
7. Migration `NormalizeLoginAndAttachmentMetadata` dùng `Result` cho kết quả đăng nhập và tính dung lượng chứng từ từ nội dung. Migration kiểm tra dữ liệu cũ trước khi bỏ hai cột dư.
8. Migration `NormalizeCorrectionSource` chuyển liên kết phiếu điều chỉnh sang khóa ngoại `PhieuGocId`. Phiếu gốc phải thuộc cùng lô. Migration dừng nếu dữ liệu cũ có liên kết không hợp lệ và giữ mã nguồn nhập Excel.
9. Migration `NormalizeAiHistorySources` chuyển nguồn AI từ `NguonJson` sang `NguonHoiDapAIs`, giữ thứ tự và nội dung đã hiển thị theo quyền tại thời điểm trả lời. Migration dừng nếu JSON cũ không thể chuyển đổi.
10. Migration `NormalizeLedgerEntryTypes` tách `ButToanGocs` và `ButToanDaos` khỏi phần chung `SoPhatSinhs`. Giữ mã bút toán, phiếu căn cứ, liên kết và thời điểm. Migration dừng nếu bút toán đảo trỏ sai hoặc đảo trùng, hoặc bút toán gốc có thời điểm riêng cần đối chiếu.
11. Migration `NormalizeFeedQuota` chuyển phân bổ tuần sang `KeHoachCamTuans` với khóa `(KeHoachId, TuanSo)`. Dòng tuần có 0 kg vẫn được lưu. Mã tài khoản liên kết bằng khóa ngoại và có thể trống đối với dữ liệu cũ. Tên hiển thị được giữ theo thời điểm thao tác.
12. Migration `NormalizeCorrectionLot` tách liên kết sang `PhieuDieuChinhs`. Phiếu thường lưu lô qua `LoGocId`. Phiếu điều chỉnh dùng `LoId` tính theo chuỗi phiếu gốc. Migration đối chiếu với mã lô cũ trước khi bỏ cột lưu lặp.
13. Migration `ClarifyAiSourceSnapshots` đổi tên các cột hiển thị trong `NguonHoiDapAIs` để thể hiện dữ liệu tại thời điểm trả lời. API hỏi đáp và lịch sử giữ tên trường và thứ tự nguồn đang dùng.

**Phạm vi báo cáo 3NF** gồm các bảng nghiệp vụ. Các bảng `AspNet*` là hạ tầng ASP.NET Identity. `AspNetUsers.NormalizedEmail` là giá trị dẫn xuất từ `Email`, được lưu và lập chỉ mục để tra cứu tài khoản. Nếu đánh giá toàn bộ schema, ghi rõ ngoại lệ này trong báo cáo.

Giữ các nguyên tắc: số đàn từ sổ phát sinh; phiếu chính thức sửa bằng điều chỉnh; kiểm đếm không ghi đè tồn; quyền kiểm tra ở backend; kỳ khóa cần Chủ trại mở có lý do. Mỗi đợt sửa cần chạy kiểm tra liên quan và cập nhật tiến độ, không đánh dấu mọi tình huống đã được bao phủ chỉ vì một luồng mẫu đạt.
