# Phân công nhiệm vụ và Kế hoạch kiểm thử PigFarmAI (Tuần 8–10)

Tài liệu tổng hợp phân công công việc giữa hai thành viên nhóm (**Phạm Quang Vinh** và **Nguyễn Tấn An**), phạm vi chốt ở Checkpoint 1 (Tuần 8), kế hoạch kiểm thử và kịch bản trình diễn Checkpoint 2 (Tuần 9–10).

---

## 1. Phạm vi sản phẩm và mức ưu tiên (MoSCoW)

| Mức độ | Chức năng trong phạm vi |
| :--- | :--- |
| **Bắt buộc (Must Have)** | Đăng nhập, phân quyền theo vai trò và phân công, quản lý chuồng/lô (1 lô nhiều chuồng), lập & duyệt phiếu chăm sóc, chốt nhật ký ngày, sổ phát sinh số đàn, kiểm đếm/điều chỉnh (bút toán đảo), khóa kỳ theo tháng và báo cáo cơ bản theo lô. |
| **Nên có (Should Have)** | Cân mẫu, xuất bán, kết thúc/mở lại lô, nhập lô từ Excel (bỏ qua mã đã tồn tại), xuất báo cáo Excel/PDF/CSV, Trợ lý AI tra cứu theo quyền có nguồn đối chiếu (hỗ trợ OpenAI và Gemini dự phòng). |
| **Có thể bổ sung (Could Have)** | Đính kèm chứng từ (PDF/JPG/PNG ≤ 10 MB), tra cứu AI nhiều lô & lưu lịch sử nâng cao, phân bổ định mức cám 3 cấp (tháng/tuần/ngày), theo dõi chi phí và lãi/lỗ cơ bản theo lô, tối ưu hiển thị trên thiết bị di động. |
| **Ngoài phạm vi (Won't Have)** | Quản lý từng cá thể bằng RFID, đàn giống/phả hệ/sinh sản, quy trình chuyển/ghép lô, quản lý kho vật tư & kế toán thuế doanh nghiệp, quản lý đa trang trại, cảm biến IoT tự động, AI tự chẩn đoán bệnh hoặc tự thao tác ghi sổ nghiệp vụ. |

---

## 2. Phân công mảng phụ trách chính

| STT | Mảng chức năng | Ưu tiên | Người phụ trách | Trọng tâm rà soát & kiểm chứng |
| :-: | :--- | :--- | :--- | :--- |
| 1 | Tài khoản, phân quyền, chuồng/lô, phân công | Bắt buộc | **Phạm Quang Vinh** | Kiểm tra quyền 4 vai trò và phạm vi lô trước & sau bàn giao; xác minh 1 chuồng chỉ thuộc 1 lô đang hoạt động (`BR-01`). |
| 2 | Phiếu chăm sóc và luồng phê duyệt | Bắt buộc | **Phạm Quang Vinh** | Thử lưu nháp, gửi duyệt, trả phiếu, chặn tự duyệt (nguyên tắc 4 mắt) và chặn duyệt lặp hai lần. |
| 3 | Chốt nhật ký ngày, sổ phát sinh, khóa kỳ | Bắt buộc | **Phạm Quang Vinh** | Kiểm thử chốt ngày khi còn phiếu chờ hoặc thiếu 3 mục kiểm tra; kiểm thử chặn thao tác ghi vào kỳ đã khóa. |
| 4 | Đính kèm chứng từ và tiện ích mở rộng | Có thể bổ sung | **Phạm Quang Vinh** | Rà soát quyền tải lên, xem và xóa tệp đính kèm theo phạm vi lô và trạng thái phiếu. |
| 5 | Thiết kế CSDL, Migrations, 3NF và Script SQL | Bắt buộc | **Nguyễn Tấn An** | Đối chiếu sơ đồ CSDL, khóa chính/ngoại, phụ thuộc hàm, chuẩn hóa 3NF, kiểm thử `--sql` và quản lý script cài đặt/sao lưu SQL Server (`scripts/`). |
| 6 | Kiểm đếm và phiếu điều chỉnh | Bắt buộc | **Nguyễn Tấn An** | Đối chiếu chênh lệch kiểm đếm (không tự ghi đè tồn đàn) và xác minh bút toán đảo (`ButToanDao`) khớp phiếu gốc. |
| 7 | Cân mẫu, xuất bán, nhập lô từ Excel | Nên có | **Nguyễn Tấn An** | Kiểm thử vòng đời lô, tính ADG/FCR và xác minh nhập lại file Excel trùng `MaLo` không tạo lô trùng. |
| 8 | Báo cáo kỹ thuật, tài chính lô và xuất tệp | Bắt buộc / Nên có | **Nguyễn Tấn An** | Đối chiếu số liệu giữa màn hình báo cáo, sổ phát sinh và 3 tệp xuất (Excel/PDF/CSV) ở cùng bộ lọc. |
| 9 | Trợ lý AI theo quyền và có nguồn kiểm chứng | Nên có | **Nguyễn Tấn An** | Kiểm thử AI với dữ liệu đủ, thiếu dữ liệu, lô ngoài quyền, chế độ chỉ đọc và chuyển dự phòng OpenAI → Gemini. |

---

## 3. Kế hoạch chi tiết Tuần 8 – Tuần 10

| Giai đoạn | Người phụ trách | Công việc thực hiện | Đầu ra bàn giao |
| :--- | :--- | :--- | :--- |
| **Tuần 8 (Checkpoint 1)** | Cả nhóm | Rà soát mã nguồn, chốt phạm vi MoSCoW, đối chiếu CSDL và sơ đồ thiết kế, thống nhất 3 luồng cốt lõi và chia nhiệm vụ Tuần 9–10. | Báo cáo Tuần 8, bảng phân công nhiệm vụ. |
| **Tuần 9** | **Phạm Quang Vinh** | Kiểm thử phân quyền theo vai trò/lô trước & sau bàn giao, luồng lập/duyệt/trả/duyệt lặp phiếu chăm sóc, chốt nhật ký ngày và khóa kỳ. | Kết quả chạy `PigFarmAI.Checks` (`--http`, `--browser-only`), mã nguồn đã sửa lỗi. |
| **Tuần 9** | **Nguyễn Tấn An** | Đối chiếu CSDL, khóa chính/ngoại, 3NF, script SQL (`scripts/`) & kiểm thử `--sql`; kiểm thử kiểm đếm, điều chỉnh (bút toán đảo), cân mẫu, xuất bán, nhập Excel; đối chiếu báo cáo/tệp xuất và Trợ lý AI. | Script SQL & kết quả đối chiếu CSDL/3NF, kết quả đối chiếu báo cáo/tệp xuất, dữ liệu mẫu và kết quả kiểm thử AI. |
| **Tuần 10 (Hoàn thiện)** | **Phạm Quang Vinh & Nguyễn Tấn An** | Chạy lại toàn bộ 3 luồng chính trên cùng một bộ dữ liệu mẫu sau khi sửa lỗi; cập nhật sơ đồ, tài liệu hướng dẫn và chuẩn bị trình diễn Checkpoint 2. | Mã nguồn bàn giao, bảng kết quả kiểm thử, tài liệu cập nhật và kịch bản demo 4 phút. |

---

## 4. Ba luồng nghiệp vụ cốt lõi và Danh sách ca kiểm thử (TC01–TC14)

Kịch bản xuyên suốt trên **1 lô mẫu A** (tồn đầu kỳ **100 con**, kỳ đang mở) và **lô B** (ngoài phạm vi quyền để kiểm tra chặn truy cập):
1. **Luồng 1 — Lập & duyệt phiếu chăm sóc:** Nhân viên lập phiếu báo 2 con chết → Quản lý duyệt (số đàn giảm từ 100 xuống 98) → thử duyệt lặp không làm giảm lần hai.
2. **Luồng 2 — Chốt nhật ký ngày & đối chiếu báo cáo:** Thử chốt khi còn phiếu chờ/thiếu mục (bị chặn) → hoàn tất 3 mục và chốt ngày → lọc báo cáo và xuất tệp khớp đúng 98 con.
3. **Luồng 3 — Tra cứu Trợ lý AI theo quyền:** Hỏi về lô A (trả đúng 98 con kèm nguồn) và hỏi về lô B ngoài quyền (bị từ chối).

| Mã | Chức năng | Tình huống kiểm thử | Phụ trách | Kết quả mong đợi | Trạng thái thực tế (`PigFarmAI.Checks`) |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **TC01** | Đăng nhập | Đăng nhập bằng tài khoản hợp lệ (4 vai trò). | Vinh | Vào đúng không gian theo vai trò. | **Đạt** |
| **TC02** | Đăng nhập | Nhập sai mật khẩu. | Vinh | Từ chối đăng nhập và hiển thị thông báo lỗi. | **Đạt** |
| **TC03** | Quyền theo lô | Tài khoản ngoài lô mở trực tiếp URL chi tiết lô A. | Vinh | Bị từ chối (HTTP 403), không lộ dữ liệu lô. | **Đạt** |
| **TC04** | Phân công | Kiểm tra quyền trước và sau khi bàn giao có hiệu lực. | Vinh | Quyền thao tác phản ánh đúng phân công đang hiệu lực. | **Đạt** |
| **TC05** | Phiếu chăm sóc | Lập, gửi và duyệt phiếu báo 2 con chết khi tồn 100 con. | Vinh | Phiếu thành `CHINH_THUC`, sổ phát sinh giảm còn 98 con. | **Đạt** |
| **TC06** | Duyệt lặp | Gửi lại yêu cầu duyệt phiếu đã `CHINH_THUC` ở TC05. | Vinh | Không ghi giảm lần hai; số tồn giữ nguyên 98 con. | **Đạt** |
| **TC07** | Chốt nhật ký | Chốt ngày khi đã đủ 3 mục kiểm tra và hết phiếu chờ. | Vinh | Chốt thành công, lưu người chốt và thời điểm chốt. | **Đạt** |
| **TC08** | Chốt nhật ký | Thử chốt khi còn phiếu chờ hoặc thiếu mục kiểm tra. | Vinh | Bị chặn, hiển thị rõ lý do và giữ ngày chưa chốt. | **Đạt** |
| **TC09** | Khóa kỳ | Thử ghi/duyệt nghiệp vụ có ngày phát sinh trong kỳ đã khóa. | Vinh | Bị chặn bởi `PeriodWriteGuard`, số liệu không đổi. | **Đạt** |
| **TC10** | Báo cáo | Lọc, xem và xuất Excel/PDF/CSV lô A ở cùng mốc thời gian. | An | Số đàn khớp sổ phát sinh và khớp giữa màn hình với tệp xuất. | **Đạt** |
| **TC11** | Nhập Excel | Xác nhận nhập lại tệp có `MaLo` đã tồn tại. | An | Bỏ qua mã đã có, không tạo lô trùng. | **Đạt** |
| **TC12** | Trợ lý AI | Hỏi lô A (trong quyền), lô B (ngoài quyền) và câu hỏi thiếu dữ liệu. | An | Lô A trả số liệu có nguồn; lô B bị từ chối; thiếu dữ liệu báo rõ. | **Đạt** |
| **TC13** | Kiểm đếm | Lập phiếu kiểm đếm lệch sổ và bấm đối chiếu lại. | An | Hiển thị chênh lệch để đối chiếu, không tự ghi đè số tồn đàn. | **Đạt** |
| **TC14** | Điều chỉnh | Lập & duyệt phiếu `DIEU_CHINH` (kèm thử điều chỉnh gây âm đàn). | An | Sinh bút toán đảo (`ButToanDao`) khớp phiếu gốc; chặn giao dịch nếu gây âm đàn. | **Đạt** |

> **Bằng chứng kiểm thử tự động mới nhất:** Unit Test **88/88 PASS**, SQL Regression (`--sql`) **12/12 PASS**, HTTP Integration (`--http`) **434/434 PASS**, Playwright E2E + Responsive (`--browser-only`) **35/35 PASS** (0 lỗi JavaScript).

---

## 5. Kịch bản trình diễn Checkpoint 2 (4 phút)

Cả hai thành viên dùng chung **1 lô mẫu** để giảng viên theo dõi số liệu liền mạch từ đầu đến cuối:

| Thời gian | Phụ trách trình bày | Nội dung trình diễn |
| :--- | :--- | :--- |
| **0:00 – 0:40** | Phạm Quang Vinh | Giới thiệu vấn đề, lô mẫu, 4 vai trò tài khoản và số đàn ban đầu (100 con). |
| **0:40 – 1:45** | Phạm Quang Vinh | Lập phiếu báo 2 con chết, gửi và duyệt → Sổ phát sinh cập nhật từ 100 xuống 98 con; minh họa duyệt lặp không giảm thêm. |
| **1:45 – 2:35** | Phạm Quang Vinh | Thử chốt ngày khi thiếu điều kiện (bị chặn có lý do), sau đó hoàn thành đủ điều kiện để chốt ngày và giới thiệu khóa kỳ. |
| **2:35 – 3:20** | Nguyễn Tấn An | Mở báo cáo của cùng lô để đối chiếu số đàn với sổ phát sinh, kiểm đếm và xuất tệp Excel/PDF/CSV theo cùng bộ lọc. |
| **3:20 – 4:00** | Nguyễn Tấn An | Trình diễn Trợ lý AI hỏi lô trong quyền (kèm nguồn đối chiếu) và giải thích cơ chế chặn lô ngoài quyền / thiếu dữ liệu. |

---

## 6. Quy ước Git: Tên nhánh, Commit và Luồng Pull Request

Mỗi nhiệm vụ tách một nhánh riêng từ `main` mới nhất theo mẫu `<loại>/<người-làm>-<nhiệm-vụ>` (viết thường, không dấu, ngăn cách bằng `-`) và commit theo chuẩn Conventional Commits (`<type>(<scope>): <mô tả>`).

### Phạm Quang Vinh (`vinh`)

| Đầu việc | Tên nhánh | Mẫu tên Commit |
| :--- | :--- | :--- |
| Fix race-condition khi duyệt lặp đồng thời (`Approve`) | `fix/vinh-care-approval` | `fix(tickets): reload ticket after row lock to prevent concurrent duplicate approval` |
| Fix kiểm tra ngày trước chưa chốt & phiếu trả lại (`ChotNgay`) | `fix/vinh-daily-log-lock` | `fix(daily-log): detect missing previous day closure and block pending returned tickets` |
| Kiểm tra phân quyền 4 vai trò & bàn giao phân công | `feat/vinh-rbac-handover` | `fix(auth): verify role permissions before and after assignment handover` |
| Rà soát khóa kỳ theo tháng | `test/vinh-period-lock` | `test(period-lock): verify monthly period lock and write guard behavior` |

### Nguyễn Tấn An (`an`)

| Đầu việc | Tên nhánh | Mẫu tên Commit |
| :--- | :--- | :--- |
| Khôi phục 5 file `scripts/` (SQL & backup) và kiểm tra | `chore/an-restore-sql-scripts` | `chore(scripts): restore SQL Server setup, backup, and inspection scripts` |
| Đối chiếu sơ đồ CSDL, khóa chính/ngoại, 3NF & kiểm thử `--sql` | `docs/an-db-3nf-review` | `docs(db): align schema documentation, keys, and 3NF examples with migrations` |
| Kiểm đếm đối chiếu & phiếu điều chỉnh (bút toán đảo) | `feat/an-count-adjustment` | `feat(ledger): verify stock reconciliation and reversal ledger entries` |
| Cân mẫu, xuất bán & nhập lô Excel chống trùng | `feat/an-weigh-sale-excel` | `test(excel): verify idempotent batch import and batch lifecycle flows` |
| Đối chiếu báo cáo kỹ thuật, tài chính lô & xuất tệp | `fix/an-report-exports` | `fix(reports): sync report metrics with Excel, PDF, and CSV exports` |
| Kiểm thử Trợ lý AI với API Key thật & kiểm soát quyền | `test/an-ai-live-check` | `test(ai): verify scoped lookup, verified sources, and out-of-scope rejection` |

### Cả nhóm (Hoàn thiện Tuần 10)

| Đầu việc | Tên nhánh | Mẫu tên Commit |
| :--- | :--- | :--- |
| Chốt dữ liệu mẫu, chạy lại 3 luồng chính & kịch bản demo | `chore/team-week10-demo` | `chore(release): finalize demo dataset, test results, and presentation guide` |

### Quy trình 4 bước khi hoàn thành một nhiệm vụ
1. Cập nhật `main` và tạo nhánh mới: `git checkout main && git pull && git checkout -b <ten-nhanh>`
2. Chạy kiểm thử `dotnet run --project tests/PigFarmAI.Checks` xác nhận PASS.
3. Commit đúng quy ước và đẩy nhánh: `git push -u origin <ten-nhanh>`
4. Tạo Pull Request vào `main` để thành viên còn lại kiểm tra nhanh và merge.

---

## 7. Phân tách phạm vi file để tránh xung đột Git (Merge Conflict)

Để hai thành viên làm song song không bị ghi đè mã nguồn của nhau, mỗi người chỉ chỉnh sửa trong vùng file mình phụ trách:

### Vùng file của Phạm Quang Vinh *(An không sửa trực tiếp)*
- **Controllers:** `ChuongController.cs`, `PhanCongController.cs`, `NhatKyNgayController*.cs`, `KhoaKyController.cs`, `AdminController*.cs`, `PhieuNghiepVuController.Attachments.cs`, `PhieuNghiepVuController.QuickFeed.cs`.
- **Views:** `Views/Chuong/*`, `Views/LoNuoi/*`, `Views/PhanCong/*`, `Views/NhatKyNgay/*`, `Views/KhoaKy/*`, `Areas/Identity/*`.
- **Services:** `LivestockAuthorizationService.cs`, `PeriodLockService.cs`, `PeriodWriteGuard.cs`, `OtpService.cs`, `StrongPasswordValidator.cs`.

### Vùng file của Nguyễn Tấn An *(Vinh không sửa trực tiếp)*
- **Database & Scripts:** `Data/ApplicationDbContext.cs`, `Migrations/*`, `scripts/*`, `database-backup/*`, `docs/SQL_SERVER.md`.
- **Controllers:** `KiemDemController.cs`, `SoPhatSinhController.cs`, `BaoCaoController.cs`, `TaiChinhLoController.cs`, `TroLyAIController.cs`.
- **Views:** `Views/KiemDem/*`, `Views/SoPhatSinh/*`, `Views/BaoCao/*`, `Views/TaiChinhLo/*`, `Views/TroLyAI/*`.
- **Services:** `SoPhatSinhService.cs`, `StockTimeline.cs`, `StockReconciliation.cs`, `LivestockMetricService.cs`, `FcrPeriod.cs`, `BaoCaoExport.cs`, `LoNuoiExcelImportService.cs`, `Services/Excel/*`, `Services/AiAssistant/*`, `OpenAiChatService*.cs`.
- **SQL Tests:** `tests/PigFarmAI.Checks/SqlRegressionChecks.cs`, `CountAndMetricSqlChecks.cs`, `PrioritySqlChecks.cs`, `TaiChinhLoChecks.cs`.

### 3 file dùng chung cần phối hợp trước khi sửa
1. **`Controllers/PhieuNghiepVuController.cs`:** Vinh sửa nhánh `Approve`/`CreateChamSoc`, An sửa nhánh `CreateDieuChinh`/`CreateCanMau`/`CreateXuatBan` — báo nhau trước khi sửa, merge từng PR một rồi `git pull` trước khi làm tiếp.
2. **`wwwroot/css/site.css` & `Views/Shared/_Layout.cshtml`:** Chỉ bổ sung block CSS ở cuối file theo comment khu vực riêng, không sửa chéo dòng của nhau.
3. **`tests/PigFarmAI.Checks/HttpWorkflowChecks.cs` & `BrowserWorkflowChecks.cs`:** Luôn `git pull` nhánh chính mới nhất trước khi thêm/sửa ca kiểm thử và tách PR nhỏ theo từng nhiệm vụ.

### Checklist 5 quy tắc trước khi mở Pull Request (tránh lỗi CI & conflict)
1. **Chạy đủ 2 lệnh CI ngay trên máy:** `dotnet build PigFarmAI.slnx` (0 lỗi) và `dotnet run --project tests/PigFarmAI.Checks` (100% PASS) trước khi push.
2. **Không phá chữ ký dùng chung:** Khi cập nhật `ApplicationDbContext`, `Entity`, `ViewModel` hoặc `Service` interface (`ISoPhatSinhService`, `ILivestockAuthorizationService`), báo trước cho người còn lại và ưu tiên dùng tham số mặc định (optional) thay vì sửa/xóa trực tiếp.
3. **Đồng bộ `main` trước khi tạo PR:** Chạy `git fetch origin` rồi `git merge origin/main` trên nhánh cá nhân và chạy lại kiểm thử để giải quyết xung đột (nếu có) trước khi đẩy lên GitHub.
4. **Đúng chữ hoa/thường tên file & đường dẫn:** GitHub Actions chạy trên Linux (`ubuntu-latest`) phân biệt hoa/thường, nên tên View, Partial, CSS và hình ảnh phải khớp chính xác từng ký tự.
5. **1 PR = 1 nhiệm vụ nhỏ & không commit bí mật:** Tuyệt đối không đưa mật khẩu, chuỗi kết nối cá nhân, API Key (`OpenAI`/`Gemini`/`SMTP`) hay thư mục tạm `artifacts/` vào Git (luôn dùng `dotnet user-secrets`).
