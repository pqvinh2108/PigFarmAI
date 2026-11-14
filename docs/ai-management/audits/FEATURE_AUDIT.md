# Báo Cáo Kiểm Toán Toàn Diện Hệ Thống PigFarmAI

- **Ngày kiểm toán:** 14/11/2026
- **Phạm vi:** Toàn bộ mã nguồn `src/PigFarmAI.Web`, cấu hình `Program.cs`, Entity Framework Core (`ApplicationDbContext`, Migrations), phân quyền đa vai trò (`ADMIN`, `CHUTRAI`, `QUANLY`, `NHANVIEN`), và tính nhất quán nghiệp vụ giữa các module.
- **Phương pháp & Skills áp dụng:** `dotnet-backend`, `database-optimizer`, `api-security-best-practices`.
- **Chế độ thực thi:** Chỉ đọc và phân tích (**không** chỉnh sửa mã nguồn ứng dụng hay cơ sở dữ liệu).

---

## 1. Tóm Tắt Điều Hành (Executive Summary)

Hệ thống **PigFarmAI** đã xây dựng được kiến trúc lõi tương đối chặt chẽ quanh mô hình sổ cái phát sinh đàn (`SoPhatSinhs`), kiểm tra tồn đàn theo dòng thời gian (`StockTimeline`), khóa chốt nhật ký ngày (`NhatKyNgays`), và phân tách 4 vai trò (`ADMIN`, `CHUTRAI`, `QUANLY`, `NHANVIEN`).

Tuy nhiên, kiểm toán phát hiện **15 vấn đề trọng tâm** chia làm 4 nhóm rủi ro:
- **P0 (Nghiêm trọng - Cần xử lý ngay):** 3 vấn đề liên quan đến lỗ hổng phân quyền (`Reject` cho phép Nhân viên trả lại phiếu; Quản lý cũ vẫn giữ quyền ghi sau khi bị kết thúc phân công) và sai lệch dữ liệu Sổ phát sinh trong Trợ lý AI (`TroLyAIController` bỏ qua bút toán đảo `DaoButToan` và tính sai FCR khi đã xuất bán).
- **P1 (Cao - Ảnh hưởng nghiệp vụ & vận hành):** 4 vấn đề gồm thiếu hoàn toàn quy trình lập/duyệt phiếu **Điều chỉnh (`DIEU_CHINH`)** dù hệ thống đã khóa hủy phiếu chính thức; mâu thuẫn mốc **4 giai đoạn vòng đời heo thịt** và **công thức trọng lượng/ADG/FCR** giữa Dashboard, Chi tiết lô, Báo cáo và Trợ lý AI; rủi ro lỗi SQL `CHECK` constraint `CK_PhanCong_ThoiGian` khi tự động đóng phân công; và thiếu brute-force protection cho OTP.
- **P2 (Trung bình - Hiệu năng & CSDL):** 5 vấn đề gồm thiếu Composite Indexes trên các bảng giao dịch lớn (`PhieuNghiepVus`, `ChiTietGhiNhans`, `PhanCongs`, `LichSuXuLys`), N+1 query tại `NhatKyNgayController.Index`, race condition khi auto-create `NhatKyNgay`, `ValidationInterval = TimeSpan.Zero` gây 2 truy vấn DB mỗi HTTP request, và truy vấn dư thừa tại `ChuongController.Index`.
- **P3 (Thấp - Bảo trì & Dọn dẹp):** 3 vấn đề gồm trùng lặp 2 cài đặt SMTP Email Sender, 7 Razor Views chết tại `Views/Placeholder/`, và hardcode tên model OpenAI trong `AdminController`.

---

## 2. Chi Tiết Phát Hiện & Bằng Chứng Mã Nguồn

### 2.1. Phân Quyền & Bảo Mật (Authorization & Security)

#### [P0-01] Nhân viên (`NHANVIEN`) có quyền trả lại (`Reject`) phiếu nghiệp vụ
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs` (dòng 1070–1080)
  ```csharp
  if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid();
  ...
  if ((phieu.LoaiPhieu == LoaiPhieuConstants.MoLo || phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan) && !isChuTrai) return Forbid();
  ```
- **Phân tích:** Khác với `Approve` (dòng 945 đã chặn `if (isNhanVien && !isQuanLy && !isChuTrai) return Forbid();`), action `Reject` lại cho phép `isNhanVien` đi qua và trả lại (`TRA_LAI`) bất kỳ phiếu `CHAM_SOC` hoặc `CAN_MAU` nào thuộc lô mình được phân công — kể cả phiếu do `QUANLY` hoặc nhân viên khác lập.
- **Tác động:** Vi phạm nguyên tắc phân tách nhiệm vụ (Separation of Duties); nhân viên cấp dưới có thể từ chối phiếu của Quản lý.

#### [P0-02] Quản lý (`QUANLY`) sau khi bị gỡ/kết thúc phân công vẫn giữ toàn quyền thao tác trên lô cũ
- **Bằng chứng:** `src/PigFarmAI.Web/Services/LivestockAuthorizationService.cs` (dòng 66–70, 93–101)
  ```csharp
  if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
  {
      // Quản lý: Có quyền xem và quản lý các lô mình đang phụ trách hoặc đã từng phụ trách (kể cả lô đã đóng)
      return await _context.PhanCongs.AnyAsync(p => p.LoId == loId && p.NguoiDungId == appUser.Id);
  }
  ```
- **Phân tích:** `CanAccessLoAsync` được dùng chung cho cả **Xem** và **Ghi/Duyệt** (`Approve`, `Reject`, `ChotNgay`, `BoChotNgay`, `CreateCanMau`, `CreateChamSoc`). Vì hàm không lọc `TuLuc <= now && (DenLuc == null || DenLuc > now)` đối với `QuanLy`, một Quản lý đã bị bàn giao sang trại/lô khác (`DenLuc` đã đóng) vẫn có thể duyệt phiếu và mở khóa chốt ngày trên lô cũ vô thời hạn.
- **Tác động:** Lỗ hổng kiểm soát truy cập sau khi thu hồi quyền phân công (Broken Access Control).

#### [P1-01] Xác thực OTP thiếu giới hạn số lần thử sai (Brute-force Risk) & phân biệt hoa/thường Email
- **Bằng chứng:** `src/PigFarmAI.Web/Services/OtpService.cs` (dòng 37, 46–58, 66)
  - Không có bộ đếm số lần nhập sai trong `Validate(string email, string otp)`. Với OTP 6 chữ số (10^6 tổ hợp) sống trong 5 phút, kẻ tấn công có thể thử tự động hàng loạt mà cache không bị vô hiệu hóa.
  - Cache key `CachePrefix + email` không chuẩn hóa `Trim().ToLowerInvariant()`.
  - `b % 10` tại dòng 66 gây thiên lệch phân bố nhẹ (modulo bias) về các số 0–5 thay vì dùng `RandomNumberGenerator.GetInt32(0, 10)`.

---

### 2.2. Lỗi Logic & Sai Lệch Số Liệu (Logic Bugs & Data Accuracy)

#### [P0-03] `TroLyAIController` bỏ qua Bút toán đảo (`DaoButToan`) và tính sai FCR khi lô đã xuất bán một phần
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/TroLyAIController.cs` (dòng 85–101, 139–142, 176–205)
  1. Tại phạm vi `MOT_LO` (dòng 87–101): Đã `.Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)` nhưng vòng lặp `foreach (var s in entries)` chỉ kiểm tra `if (s.ChiTietNguon != null)` và **không xử lý `else if (s.DaoButToan?.ChiTietNguon != null)`**.
  2. Tại phạm vi `TOAN_TRAI` (dòng 176–205): Không hề `.Include(s => s.DaoButToan)` và cũng chỉ cộng `s.ChiTietNguon`.
  3. Công thức tăng trọng tính FCR tại dòng 141:
     ```csharp
     decimal kgTangTrong = (ton * trongLuongHienTai.Value) - (moDan * baseWeight);
     ```
     Công thức **thiếu `+ kgXuat`** (so với `BaoCaoController.cs` dòng 255: `(ton * (trongLuongHienTai ?? baseWeight)) + kgXuat - (moDan * baseWeight)`). Nếu lô đã xuất bán 80/100 con, `ton * trongLuongHienTai` sẽ nhỏ hơn `moDan * baseWeight` làm `kgTangTrong < 0`, dẫn đến AI báo FCR là `"Đang tích lũy"`.
  4. Dòng 139 ước tính trọng lượng không có cận trên (`trongLuongGiongBinhQuan.Value + (soNgayNuoi * 0.7m)` — lô 200 ngày sẽ ra >160 kg/con), và nếu thiếu `trongLuongGiongBinhQuan` lại gán cứng `100m`.
- **Tác động:** Trợ lý AI đưa ra số liệu tồn đàn, tỷ lệ chết và FCR sai lệch với Sổ phát sinh và Báo cáo chính thức nếu có bút toán đảo hoặc đã xuất bán đợt 1.

---

### 2.3. Mâu Thuẫn Nghiệp Vụ & Thiếu Sót Chức Năng (Contradictions & Missing Features)

#### [P1-02] Thiếu hoàn toàn chức năng Phiếu Điều Chỉnh (`DIEU_CHINH`) dù quy trình đã khóa hủy phiếu Chính thức
- **Bằng chứng:**
  - `src/PigFarmAI.Web/Models/Constants/AppConstants.cs` định nghĩa `LoaiPhieuConstants.DieuChinh = "DIEU_CHINH"`.
  - `src/PigFarmAI.Web/Controllers/PlaceholderController.cs` (dòng 33–37) điều hướng tới `PhieuNghiepVu/Index?loaiPhieu=DIEU_CHINH`.
  - `src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs` (dòng 1130):
    ```csharp
    TempData["ErrorMessage"] = "Phiếu đã Chính thức không được phép hủy trực tiếp. Phải lập yêu cầu Điều chỉnh số liệu.";
    ```
  - `src/PigFarmAI.Web/Data/ApplicationDbContext.cs` (dòng 117–129) đã thiết kế sẵn cột `DaoButToanId` trên bảng `SoPhatSinhs`.
  - **Tuy nhiên:** Không tồn tại bất kỳ action `CreateDieuChinh` / `EditDieuChinh`, không có View tạo phiếu điều chỉnh, và `SoPhatSinhService.PostApprovedPhieuAsync` chưa có luồng sinh bút toán đảo `DaoButToanId`.
- **Tác động:** Nếu Chủ trại hoặc Quản lý duyệt nhầm một phiếu (ví dụ gõ nhầm 1000 kg cám hoặc xuất nhầm số con), **hệ thống hoàn toàn bế tắc**, không có tính năng lập phiếu điều chỉnh để sửa sai số liệu.

#### [P1-03] Mâu thuẫn quy tắc "4 Giai Đoạn Vòng Đời Heo Thịt" giữa Dashboard và Chi Tiết Lô
- **Bằng chứng:**
  - `src/PigFarmAI.Web/Views/Home/Index.cshtml` (dòng 19–22):
    - GĐ1: `<= 20 ngày` | GĐ2: `21 – 60 ngày` | GĐ3: `61 – 100 ngày` | GĐ4: `> 100 ngày`
  - `src/PigFarmAI.Web/Controllers/LoNuoiController.cs` (dòng 239–286):
    - GĐ1 (Úm & Thích nghi): `1 – 30 ngày` | GĐ2 (Tăng trưởng): `31 – 75 ngày` | GĐ3 (Vỗ béo): `76 – 120 ngày` | GĐ4 (Xuất bán): `> 120 ngày`
- **Phân tích:** Một lô đang ở ngày tuổi 25 sẽ được biểu đồ Doughnut trên Dashboard xếp vào **GĐ2**, nhưng trang Chi tiết lô lại báo đang ở **GĐ1**. Mốc nhắc cân mẫu cũng lệch nhau giữa `HomeController.cs` dòng 251–254 (`42–48`, `57–63`, `87–93`, `107–113`) và `LoNuoiController.cs` dòng 258–273 (`40–50`, `58–65`, `88–95`, `105–115`).

#### [P1-04] Mâu thuẫn công thức tính Trọng lượng bình quân & Số ngày nuôi giữa 3 màn hình
- **Bằng chứng:**
  - `HomeController.cs` (dòng 242, 247): Tính `soNgayNuoi` từ `batch.NgayTao.Date`; nội suy cận trên **`115m`**.
  - `BaoCaoController.cs` (dòng 184, 214): Tính `soNgayNuoi` từ `(ngayMo ?? batch.NgayTao).Date`; nội suy cận trên **`120m`**.
  - `LoNuoiController.cs` (dòng 201): Không nội suy theo ngày nếu chưa có phiếu cân mẫu (giữ nguyên trọng lượng giống ~20 kg).
- **Tác động:** Cùng 1 lô heo, người dùng nhìn 3 màn hình (Dashboard, Chi tiết lô, Báo cáo) sẽ thấy trọng lượng ước tính và chỉ số FCR khác nhau.

---

### 2.4. Database, EF Core, Concurrency & Hiệu Năng (Database & Performance)

#### [P1-05] Nguy cơ lỗi SQL `CHECK` constraint `CK_PhanCong_ThoiGian` khi khóa/đóng phân công tự động
- **Bằng chứng:**
  - `src/PigFarmAI.Web/Data/ApplicationDbContext.cs` (dòng 57): `CK_PhanCong_ThoiGian` yêu cầu `[DenLuc] IS NULL OR [DenLuc] > [TuLuc]`.
  - `src/PigFarmAI.Web/Controllers/AdminController.cs` (dòng 399, 466) và `LoNuoiController.cs` (dòng 538): Khi đóng phân công hàng loạt, code lọc `p.DenLuc == null || p.DenLuc > now` và gán `p.DenLuc = now` **mà không kiểm tra `p.TuLuc < now`**.
- **Tác động:** Nếu có bản ghi phân công lịch tương lai (`TuLuc > DateTime.Now`), thao tác khóa user, đổi quyền user sang Admin, hoặc kết thúc lô (`CloseBatch`) sẽ văng ngoại lệ `DbUpdateException` từ SQL Server.

#### [P2-01] Thiếu Composite Indexes trên các bảng giao dịch truy vấn tần suất cao
- **Bằng chứng:** `src/PigFarmAI.Web/Data/ApplicationDbContext.cs` (dòng 72–170)
  - `PhanCongs`: Bị truy vấn ở **hầu hết mọi request** của Quản lý/Nhân viên (`Where(p => p.NguoiDungId == appUser.Id && p.TuLuc <= ...)`), nhưng chưa có composite index `(NguoiDungId, TuLuc, DenLuc)`.
  - `PhieuNghiepVus`: Thiếu index `(LoId, LoaiPhieu, TrangThai)` và `(TrangThai, TaoLuc)`.
  - `ChiTietGhiNhans`: Thiếu index `(LoaiGhiNhan, PhatSinhLuc)` phục vụ các truy vấn tổng hợp cám, cân mẫu theo ngày.
  - `LichSuXuLys`: Thiếu index `(PhieuId, ThoiDiem)` phục vụ Dashboard Admin (`Where(l => l.PhieuId == null).OrderByDescending(l => l.ThoiDiem)`).
  - `LoNuois`: Quy tắc **BR-01** (mỗi chuồng tối đa 1 lô đang hoạt động) chưa có Filtered Unique Index `ON ChuongId WHERE [DangHoatDong] = 1` ở tầng DB (hiện chỉ dựa vào lock ứng dụng).

#### [P2-02] N+1 Query & Race Condition trong `NhatKyNgayController.Index`
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs`
  - **N+1 Query (dòng 142):** Gọi `await _soPhatSinhService.GetCurrentStockAsync(l.LoId)` bên trong vòng lặp `foreach (var l in loList)` thay vì gọi `GetCurrentStocksAsync` 1 lần.
  - **Unfiltered Query (dòng 115–118):** Truy vấn `todayTickets` không lọc theo `loList` (lấy toàn bộ phiếu trong ngày của cả trại trước khi lọc trong RAM).
  - **Race Condition (dòng 82–106):** Kiểm tra `existingTodayLoIds` rồi `Add(new NhatKyNgay)` không nằm trong transaction/lock. Hai người dùng mở `NhatKyNgay/Index` đồng thời vào đầu ngày mới có thể gây lỗi trùng khóa `IX_NhatKyNgays_LoId_Ngay`.

#### [P2-03] `SecurityStampValidatorOptions.ValidationInterval = TimeSpan.Zero` gây 2 DB roundtrips mỗi request
- **Bằng chứng:** `src/PigFarmAI.Web/Program.cs` (dòng 101–130)
  - Thiết lập `ValidationInterval = TimeSpan.Zero` kết hợp `OnValidatePrincipal` gọi `users.GetUserAsync` khiến **mọi HTTP request đã đăng nhập** phải thực hiện thêm ít nhất 2 truy vấn DB (`AspNetUsers`) để kiểm tra Stamp và `DangHoatDong`.

#### [P2-04] `ChuongController.Edit` không kiểm tra sức chứa mới so với số heo đang nuôi thực tế
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/ChuongController.cs` (dòng 216)
  - Cho phép hạ `chuong.SucChua = model.SucChua` xuống thấp hơn tổng số con đang sống trong lô hoạt động của chuồng đó (ví dụ đang nuôi 90 con nhưng cho phép sửa sức chứa thành 50 con).

#### [P2-05] Truy vấn dư thừa tại `ChuongController.Index` sau khi bỏ cột "Tồn hiện tại & Lấp đầy"
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/ChuongController.cs` (dòng 56–65) vs `src/PigFarmAI.Web/Views/Chuong/Index.cshtml`
  - View `Chuong/Index.cshtml` đã bỏ hiển thị `SoHeoHienTai` và `TyLeLapDay`, nhưng Controller vẫn thực hiện truy vấn `_soPhatSinhService.GetCurrentStocksAsync(activeLoIds)` trên mỗi lần tải trang.

---

### 2.5. Trùng Lặp & Tồn Đọng Bảo Trì (Duplication & Technical Debt)

#### [P3-01] Trùng lặp 2 cài đặt SMTP Email Sender trong cùng dự án
- **Bằng chứng:**
  - `src/PigFarmAI.Web/Program.cs` (dòng 292–354): `GmailIdentityEmailSender : IEmailSender` dùng `System.Net.Mail.SmtpClient`.
  - `src/PigFarmAI.Web/Services/EmailService.cs`: `EmailSender : IAppEmailSender` dùng `MailKit`.
  - Cả 2 cùng đọc section `"Smtp"` trong cấu hình.

#### [P3-02] 7 Razor Views không còn được sử dụng trong `Views/Placeholder/`
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/PlaceholderController.cs` (dòng 19–65) trả về `RedirectToAction(...)` ở tất cả 7 action, khiến 7 tệp `.cshtml` (`BaoCao`, `CanMauKiemDem`, `DieuChinh`, `KhoaKy`, `NhapExcel`, `TroLyAI`, `XuatBan`) trong `src/PigFarmAI.Web/Views/Placeholder/` trở thành mã chết.

#### [P3-03] Hardcode tên model OpenAI trong `AdminController.Index`
- **Bằng chứng:** `src/PigFarmAI.Web/Controllers/AdminController.cs` (dòng 45): `OpenAiModel = "gpt-4.1-mini";` gán cứng thay vì đọc từ `IOptions<OpenAiOptions>` (`OpenAiChatService.cs` dòng 13).

---

## 3. Ma Trận Tác Động Giữa Các Module (Cross-Module Impact)

| Module nguồn | Module bị tác động | Cơ chế tác động |
| :--- | :--- | :--- |
| **`LivestockAuthorizationService`** | `PhieuNghiepVu`, `NhatKyNgay`, `BaoCao`, `Chuong` | Nếu sửa `CanAccessLoAsync` cho `QuanLy`, cần tách quyền **Đọc (kể cả lô đã đóng/đã bàn giao)** và quyền **Ghi/Duyệt (chỉ phân công đang hiệu lực)** để Quản lý vẫn xem được báo cáo lịch sử nhưng không duyệt được phiếu lô cũ. |
| **`LoNuoi` (Giai đoạn & Trọng lượng)** | `Home`, `BaoCao`, `TroLyAI` | Công thức tính tuổi đàn, trọng lượng nội suy và phân loại 4 giai đoạn cần trích ra 1 Service/Helper dùng chung (`FarmMetricsCalculator`) để đồng nhất 100% số liệu giữa 4 nơi. |
| **`PhieuNghiepVu` (`DIEU_CHINH`)** | `SoPhatSinh`, `BaoCao`, `LoNuoi` | Bổ sung phiếu Điều chỉnh sẽ sinh bút toán đảo `DaoButToanId` trong `SoPhatSinhs`; mọi nơi đọc `SoPhatSinhs` (bao gồm `TroLyAIController`) phải cộng/trừ đúng bút toán đảo. |
| **`ApplicationDbContext` (Indexes)** | Toàn hệ thống | Thêm Composite Indexes không làm thay đổi logic hay phá vỡ dữ liệu, nhưng cải thiện trực tiếp tốc độ `GetPermittedLoIdsAsync`, Dashboard, và Báo cáo. |

---

## 4. Đề Xuất Lộ Trình Khắc Phục Theo Mức Độ Ưu Tiên

| Ưu tiên | Mã vấn đề | Hạng mục xử lý đề xuất | Độ phức tạp |
| :---: | :---: | :--- | :---: |
| **P0** | `P0-01` | Chặn `AppRoles.NhanVien` trong `PhieuNghiepVuController.Reject` (chỉ cho `ChuTrai` và `QuanLy` thực hiện). | Thấp |
| **P0** | `P0-02` | Tách `CanAccessLoForWriteAsync` (chỉ hiệu lực khi phân công còn hạn `DenLuc == null \|\| DenLuc > now`) tách biệt khỏi quyền xem lịch sử của `QuanLy`. | Trung bình |
| **P0** | `P0-03` | Sửa `TroLyAIController`: Include và xử lý `DaoButToan` tại cả `MOT_LO` & `TOAN_TRAI`, bổ sung `+ kgXuat` vào công thức FCR, giới hạn cận trên trọng lượng nội suy. | Thấp |
| **P1** | `P1-02` | Hoàn thiện luồng **Phiếu Điều Chỉnh (`DIEU_CHINH`)** + hỗ trợ ghi nhận `DaoButToanId` trong `SoPhatSinhService.PostApprovedPhieuAsync` (hoặc ẩn hẳn luồng placeholder nếu chưa triển khai ở giai đoạn này). | Cao |
| **P1** | `P1-03`, `P1-04` | Hợp nhất mốc 4 giai đoạn (1–30, 31–75, 76–120, >120) và công thức tính Trọng lượng / ADG / FCR vào 1 helper dùng chung giữa `Home`, `LoNuoi`, `BaoCao`, `TroLyAI`. | Trung bình |
| **P1** | `P1-05` | Khi tự động đóng phân công (`AdminController`, `LoNuoiController.CloseBatch`), nếu `p.TuLuc >= now` thì xóa phân công chưa hiệu lực hoặc gán `DenLuc = p.TuLuc.AddSeconds(1)` để không vi phạm `CK_PhanCong_ThoiGian`. | Thấp |
| **P1** | `P1-01` | Bổ sung đếm số lần nhập sai OTP tối đa (5 lần) trong `OtpService.Validate`, chuẩn hóa email lowercase và dùng `RandomNumberGenerator.GetInt32`. | Thấp |
| **P2** | `P2-01` | Tạo 1 Migration bổ sung các Composite Index (`PhanCongs`, `PhieuNghiepVus`, `ChiTietGhiNhans`, `LichSuXuLys`) và Filtered Unique Index cho BR-01 trên `LoNuois`. | Trung bình |
| **P2** | `P2-02` | Tối ưu `NhatKyNgayController.Index`: dùng `GetCurrentStocksAsync`, lọc `todayTickets` theo `loIds`, xử lý idempotent khi tạo dòng `NhatKyNgay` đầu ngày. | Thấp |
| **P2** | `P2-03` | Điều chỉnh `SecurityStampValidatorOptions.ValidationInterval` lên `1–2 phút` (hoặc cache ngắn hạn trạng thái `DangHoatDong`) thay vì `TimeSpan.Zero`. | Thấp |
| **P2** | `P2-04`, `P2-05` | Chặn hạ `SucChua` nhỏ hơn tồn đàn hiện tại trong `ChuongController.Edit`; bỏ gọi `GetCurrentStocksAsync` dư thừa trong `ChuongController.Index`. | Thấp |
| **P3** | `P3-01`..`P3-03` | Gộp 2 email sender dùng chung MailKit; dọn 7 view dư trong `Views/Placeholder/`; đọc `OpenAiOptions.Model` từ DI trong `AdminController`. | Thấp |

