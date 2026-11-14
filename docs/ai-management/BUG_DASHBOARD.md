# Báo Cáo Điều Phối & Kiểm Toán Lỗi Hệ Thống PigFarmAI (BUG DASHBOARD)

> [!IMPORTANT]
> **Phạm vi & Ràng buộc Kiểm toán**: Tài liệu này là báo cáo **chỉ phân tích (read-only audit)** — không sửa đổi bất kỳ dòng mã nguồn (`.cs`, `.cshtml`, `.json`) hay cấu trúc/dữ liệu cơ sở dữ liệu nào. Toàn bộ bằng chứng (`file:line` và đoạn mã trích dẫn) được đối chiếu trực tiếp trên codebase hiện hành của nhánh làm việc tại thời điểm kiểm toán.

---

## 1. Tổng Quan Kiểm Toán & Phương Pháp Luận

- **Dự án kiểm toán**: `PigFarmAI.Web` (ASP.NET Core 8 MVC + Razor Pages, Entity Framework Core 8, SQL Server, ASP.NET Core Identity) & `PigFarmAI.Checks`
- **Tài liệu chuẩn đối chiếu**: [DAC_TA_HE_THONG.md](file:///c:/Users/nguye/PigFarmAI/docs/DAC_TA_HE_THONG.md)
- **Bộ kỹ năng (Skills) áp dụng từ `.agents/skills/`**:
  1. [dotnet-backend/SKILL.md](file:///c:/Users/nguye/PigFarmAI/.agents/skills/dotnet-backend/SKILL.md): Kiểm toán kiến trúc Controller/Service, ép kiểu dữ liệu C#/Razor, vòng đời `DbContext`/Transaction, xử lý bất đồng bộ và cấu hình Dependency Injection.
  2. [api-security-best-practices/SKILL.md](file:///c:/Users/nguye/PigFarmAI/.agents/skills/api-security-best-practices/SKILL.md): Kiểm toán xác thực Identity/OTP, phân quyền RBAC kết hợp phân công theo thời gian (ABAC) qua `ILivestockAuthorizationService`, nguyên tắc bất kiêm nhiệm (Separation of Duties - SoD), chống leo thang đặc quyền và OWASP API Top 10.
  3. [database-optimizer/SKILL.md](file:///c:/Users/nguye/PigFarmAI/.agents/skills/database-optimizer/SKILL.md): Kiểm toán truy vấn EF Core (N+1 query, unbounded query, duplicate user lookup), Race Condition, ràng buộc toàn vẹn SQL Server (`CHECK`, `UNIQUE` filtered index) và chiến lược Composite Index.

### 1.1. Quy Ước Mức Độ Ưu Tiên

| Mức độ | Ý nghĩa | Tiêu chí phân loại | SLA khuyến nghị |
| :---: | :--- | :--- | :--- |
| **P0** | Critical (Khẩn cấp) | Crash runtime/SQL `DbUpdateException`, tê liệt đăng nhập, lỗ hổng bỏ qua xác thực OTP, sai lệch nghiêm trọng cảnh báo tử vong, vi phạm SoD/RBAC. | Sửa ngay (Hotfix / Phase 1) |
| **P1** | High (Cao) | Đứt gãy quy trình nghiệp vụ cốt lõi (`DIEU_CHINH`), sai lệch KPI sống/hao hụt trên Dashboard, mâu thuẫn công thức giữa 4 module, thiếu chốt chặn dòng thời gian/khóa sổ. | Phase 2 (trước Go-Live / nghiệm thu) |
| **P2** | Medium (Trung bình) | N+1 query, unbounded query, Race Condition gây lỗi 500 ngẫu nhiên, thiếu Filtered Unique Index bảo vệ `BR-01` ở tầng DB, thiếu Composite Index. | Phase 3 |
| **P3** | Low (Thấp) | Nợ kỹ thuật, trùng lặp triển khai SMTP Email, gán cứng cấu hình, file View không còn sử dụng. | Phase 4 |

### 1.2. Xác Nhận Trạng Thái Các Lỗi P0 Lịch Sử (Đã Được Vá — Verified Fixed)

Đối chiếu với codebase hiện hành, 3 lỗi nghiêm trọng từng được ghi nhận trước đây **đã được khắc phục trong mã nguồn**:

1. **`P0-HIST-01` (Quyền từ chối phiếu của `NHANVIEN`)**: Đã vá tại [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L1075-L1100) — chặn `NHANVIEN` không được gọi `Reject` và đồng bộ kiểm tra thẩm quyền theo loại phiếu (`MO_LO`/`XUAT_BAN` chỉ `CHUTRAI`; `CHAM_SOC`/`CAN_MAU` chỉ `CHUTRAI` hoặc `QUANLY`).
2. **`P0-HIST-02` (Phân tách quyền Đọc lịch sử vs Thao tác/Quản lý lô)**: Đã bổ sung `CanManageLoAsync` tại [LivestockAuthorizationService.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/LivestockAuthorizationService.cs#L77-L106) yêu cầu cả `QUANLY` và `NHANVIEN` phải có phân công đang hiệu lực (`TuLuc <= now && (DenLuc == null || DenLuc > now)`), tách biệt với `CanAccessLoAsync` (cho phép `QUANLY` xem lịch sử lô từng phụ trách).
3. **`P0-HIST-03` (Công thức FCR & Đảo bút toán tại Trợ lý AI)**: Đã vá tại [TroLyAIController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/TroLyAIController.cs#L129-L133) và [TroLyAIController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/TroLyAIController.cs#L224-L251) — hàm `AggregateStockEntries` đã xử lý nhánh `DaoButToan`, công thức tăng trọng đã cộng `+ kgXuat` và chặn trần nội suy `115m`.

---

## 2. Bảng Tổng Hợp Danh Mục Lỗi Hiện Hành (`BUG-001` → `BUG-014`)

| BUG-ID | Mức độ | Phân loại | Tiêu đề lỗi | Module chính | Module liên đới | Trạng thái |
| :--- | :---: | :--- | :--- | :--- | :--- | :---: |
| **`BUG-001`** | **P0** | Runtime / Razor Unboxing | Màn hình `LoNuoi/Details` luôn hiển thị `0%` tỷ lệ hao hụt dù đàn có heo chết | `LoNuoi` | `Home`, `BaoCao` | Mở |
| **`BUG-002`** | **P0** | Runtime / SQL Constraint | Đóng phân công tự động vi phạm `CK_PhanCong_ThoiGian` khi tồn tại ca phân công tương lai | `Admin`, `LoNuoi` | `PhanCong`, `Auth` | Mở |
| **`BUG-003`** | **P0** | Auth / Identity | Tài khoản do Admin tạo qua `AdminController.CreateUser` (Username khác Email) không thể đăng nhập | `Identity` | `Admin`, Toàn hệ thống | Mở |
| **`BUG-004`** | **P0** | Security / Auth Bypass | Bỏ qua OTP khi POST trực tiếp `RegisterModel.OnPostAsync`; `OtpService` thiếu chống brute-force; `Manage/VerifyOtp` chưa hoàn thiện | `Identity`, `OtpService` | `Admin`, `EmailSender` | Mở |
| **`BUG-005`** | **P0** | RBAC & Separation of Duties | Cho phép tự phê duyệt phiếu của chính mình, duyệt thẳng phiếu `NHAP`, `NHANVIEN` tạo được `MO_LO`, và dead-code chặn người lập xem `Details` | `PhieuNghiepVu` | `SoPhatSinh`, `Auth` | Mở |
| **`BUG-006`** | **P1** | Business Logic / Missing Flow | Đứt gãy quy trình Phiếu Điều Chỉnh (`DIEU_CHINH`) và sinh bút toán đảo (`DaoButToanId`) | `PhieuNghiepVu`, `SoPhatSinh` | `Placeholder`, `NhatKyNgay`, `BaoCao` | Mở |
| **`BUG-007`** | **P1** | Business Logic / KPI Sai lệch | Dashboard (`Home`) tính số heo đã xuất bán (`XUAT_DAN`) vào tỷ lệ hao hụt/giảm tỷ lệ sống | `Home` | `DashboardViewModel` | Mở |
| **`BUG-008`** | **P1** | Business Logic / Bất nhất | Bất nhất mốc 4 giai đoạn nuôi, số ngày nuôi, trần nội suy trọng lượng và công thức FCR giữa 4 module | `Home`, `LoNuoi`, `BaoCao`, `TroLyAI` | `SoPhatSinh` | Mở |
| **`BUG-009`** | **P1** | Business Logic / Validation | `CreateChamSoc` thiếu `ValidateStockTimelineAsync`; `Create/EditMoLo` & `CanMau` thiếu check khóa sổ ngày; `Chuong/Edit` giảm sức chứa nhỏ hơn tồn đàn | `PhieuNghiepVu`, `Chuong` | `NhatKyNgay`, `SoPhatSinh` | Mở |
| **`BUG-010`** | **P2** | EF Core & Concurrency | N+1 Query (`GetCurrentStockAsync`), truy vấn toàn bảng không lọc `loIds`/30 ngày và Race Condition trên `IX_NhatKyNgays_LoId_Ngay` | `NhatKyNgay` | `PhieuNghiepVu`, `SoPhatSinh` | Mở |
| **`BUG-011`** | **P2** | SQL Server / Schema & Index | Thiếu Filtered Unique Index bảo vệ `BR-01` ở tầng DB và thiếu các Composite Index cho truy vấn nóng | `ApplicationDbContext` | `LoNuoi`, `PhanCong`, `PhieuNghiepVu` | Mở |
| **`BUG-012`** | **P2** | Performance & Transaction | Truy vấn `AspNetUsers` lặp lại mỗi request (`ValidationInterval = Zero`), gọi đúp `GetPermittedLoIdsAsync`, tính tồn thừa tại `Chuong/Index`, giữ transaction khi trả View lỗi ở `LoNuoi/Edit` | `Program`, `Chuong`, `LoNuoi` | `LivestockAuthorizationService` | Mở |
| **`BUG-013`** | **P3** | Architecture / Config Debt | Tồn tại song song 2 SMTP sender dùng `SmtpClient` và gán cứng `OpenAiModel = "gpt-4.1-mini"` trong `AdminController` | `Program`, `EmailService`, `Admin` | `Identity`, `TroLyAI` | Mở |
| **`BUG-014`** | **P3** | Tech Debt / Dead Code | 7 file Razor View dư thừa trong `Views/Placeholder/` không còn được render | `Placeholder` | — | Mở |

---

## 3. Phân Tích Chi Tiết & Truy Vết Nguyên Nhân Gốc (Root Cause Analysis)

### `BUG-001` [P0 | Runtime / Razor Type Unboxing] — `LoNuoi/Details` luôn hiển thị Tỷ lệ hao hụt = `0%`

- **Vị trí phát hiện**:
  - [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L216-L220)
  - [Views/LoNuoi/Details.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/LoNuoi/Details.cshtml#L23) và [Details.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/LoNuoi/Details.cshtml#L117-L119)
- **Hiện tượng**: Trên trang Chi tiết lô nuôi (`LoNuoi/Details/{id}`), thẻ KPI **"Heo chết (Hao hụt)"** hiển thị đúng số con chết (`@tongChet`), nhưng dòng **"Tỷ lệ hao hụt"** luôn hiển thị **`0%`** và không bao giờ đổi màu cảnh báo đỏ khi tỷ lệ chết vượt `3%`.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Trong `LoNuoiController.Details` ([LoNuoiController.cs#L219-L220](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L219-L220)), `tyLeHaoHut` được tính bằng kiểu `double` và gán vào `ViewBag`:
    ```csharp
    double tyLeHaoHut = tongMoDan > 0 ? Math.Round((double)tongChet / tongMoDan * 100, 2) : 0;
    ViewBag.TyLeHaoHut = tyLeHaoHut;
    ```
  - Tại View [Details.cshtml#L23](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/LoNuoi/Details.cshtml#L23), mã Razor thực hiện ép kiểu từ `ViewBag` (`object`/`dynamic`) bằng toán tử `as` sang `decimal?`:
    ```csharp
    decimal? tyLeHaoHut = ViewBag.TyLeHaoHut as decimal?;
    ```
  - Trong C#/.NET CLR, một giá trị `double` được boxing thành `System.Double` không phải là `decimal` hay `Nullable<decimal>`. Toán tử `as` **không thực hiện chuyển đổi kiểu số học** nên `boxedDouble as decimal?` **luôn trả về `null`**.
  - Kết quả tại [Details.cshtml#L117](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/LoNuoi/Details.cshtml#L117): điều kiện `tyLeHaoHut > 3m` luôn `false` và biểu thức `@(tyLeHaoHut.HasValue ? $"{tyLeHaoHut.Value:N1}%" : "0%")` luôn rơi vào nhánh `"0%"`.
- **Ảnh hưởng liên module**: Làm sai lệch hoàn toàn nhận thức rủi ro dịch bệnh tại màn hình hồ sơ chi tiết lô nuôi so với Dashboard (`HomeController`) và Báo cáo (`BaoCaoController`).
- **Kế hoạch khắc phục**:
  1. Đổi kiểu tính toán trong `LoNuoiController.Details` sang `decimal` (`Math.Round((decimal)tongChet / tongMoDan * 100m, 2)`), hoặc sử dụng ViewModel định kiểu mạnh (`LoNuoiDetailsViewModel`).
  2. Tại View `Details.cshtml`, ép kiểu an toàn hoặc đọc trực tiếp từ thuộc tính `decimal` của ViewModel.
- **Test Case**: `TC-BUG-001`.

---

### `BUG-002` [P0 | Runtime / SQL Server Check Constraint Crash] — Crash `DbUpdateException` vi phạm `CK_PhanCong_ThoiGian`

- **Vị trí phát hiện**:
  - Ràng buộc SQL: [ApplicationDbContext.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Data/ApplicationDbContext.cs#L57)
  - Điểm gây crash 1: [AdminController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/AdminController.cs#L394-L405) (`AssignRole`)
  - Điểm gây crash 2: [AdminController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/AdminController.cs#L461-L472) (`ToggleUserStatus`)
  - Điểm gây crash 3: [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L536-L539) (`CloseBatch`)
- **Hiện tượng**: Khi Admin khóa tài khoản (`ToggleUserStatus`), chuyển vai trò nhân sự sang `ADMIN` (`AssignRole`), hoặc Chủ trại kết thúc lô nuôi (`CloseBatch`), hệ thống ném ngoại lệ SQL `The UPDATE statement conflicted with the CHECK constraint "CK_PhanCong_ThoiGian"` nếu nhân sự/lô đó có bản ghi phân công bắt đầu trong tương lai.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Bảng `PhanCongs` có ràng buộc kiểm tra mức SQL Server tại [ApplicationDbContext.cs#L57](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Data/ApplicationDbContext.cs#L57):
    ```csharp
    entity.ToTable(t => t.HasCheckConstraint("CK_PhanCong_ThoiGian", "[DenLuc] IS NULL OR [DenLuc] > [TuLuc]"));
    ```
  - Cả 3 action `AssignRole`, `ToggleUserStatus`, và `CloseBatch` đều truy vấn/lọc các phân công theo điều kiện `p.DenLuc == null || p.DenLuc > now` (bỏ qua việc kiểm tra `p.TuLuc`), rồi gán thẳng `p.DenLuc = now`:
    ```csharp
    // LoNuoiController.cs:536-539 (tương tự tại AdminController.cs:394-401 và 461-468)
    foreach (var pc in loNuoi.PhanCongs.Where(p => p.DenLuc == null || p.DenLuc > now))
    {
        pc.DenLuc = now;
    }
    ```
  - Nếu có ca phân công được lên lịch cho tương lai (`p.TuLuc >= now`, hoàn toàn hợp lệ qua màn hình `PhanCong/Create`), phép gán `pc.DenLuc = now` tạo ra `DenLuc <= TuLuc`, vi phạm `CK_PhanCong_ThoiGian` và làm thất bại toàn bộ `SaveChangesAsync()`.
- **Ảnh hưởng liên module**: Tác động dây chuyền giữa `PhanCong` → `Admin` & `LoNuoi`: Admin không thể khóa khẩn cấp tài khoản có lịch trực tương lai; Chủ trại bị chặn không đóng được lô nuôi đã xuất bán hết đàn.
- **Kế hoạch khắc phục**:
  - Tách làm 2 trường hợp khi đóng phân công tại thời điểm `now`:
    - Nếu `p.TuLuc < now`: gán `p.DenLuc = now` (thỏa `DenLuc > TuLuc`).
    - Nếu `p.TuLuc >= now`: xóa bản ghi phân công tương lai chưa diễn ra (`_context.PhanCongs.Remove(p)`) và ghi lý do vào `LichSuXuLy`.
  - Đồng thời xử lý nhất quán `var now = DateTime.Now;` thay vì gọi `DateTime.Now` hai lần giữa `.Where(...)` và phép gán bên trong `AdminController`.
- **Test Case**: `TC-BUG-002`.

---

### `BUG-003` [P0 | Auth / ASP.NET Core Identity] — Tài khoản do Admin tạo qua `AdminController.CreateUser` không thể đăng nhập

- **Vị trí phát hiện**:
  - [AdminController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/AdminController.cs#L257-L264) (`CreateUser`)
  - [Login.cshtml.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Login.cshtml.cs#L64-L69) (`OnPostAsync`)
  - So sánh với [DbInitializer.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Data/DbInitializer.cs#L44-L51)
- **Hiện tượng**: Tài khoản được Admin tạo mới từ giao diện `Admin/Users` (với `UserName` khác `Email`, ví dụ `UserName = "nhanvien02"`, `Email = "nhanvien02@pigfarm.vn"`) luôn báo lỗi *"Tài khoản hoặc mật khẩu không chính xác"* khi đăng nhập bằng Email.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Trong `AdminController.CreateUser` ([AdminController.cs#L257-L260](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/AdminController.cs#L257-L260)):
    ```csharp
    var newUser = new ApplicationUser
    {
        UserName = model.UserName.Trim(),
        Email = model.Email.Trim(),
        ...
    ```
  - Tại màn hình đăng nhập [Login.cshtml.cs#L64-L69](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Login.cshtml.cs#L64-L69):
    ```csharp
    var account = await _signInManager.UserManager.FindByEmailAsync(Input.Email);
    if (account != null && !account.DangHoatDong)
    {
        ModelState.AddModelError(string.Empty, "Tài khoản đã tạm khóa. Vui lòng liên hệ quản trị viên.");
        return Page();
    }
    var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: true);
    ```
  - Hàm `_signInManager.PasswordSignInAsync(string userName, ...)` tra cứu người dùng theo **`NormalizedUserName`**, không tra cứu theo `NormalizedEmail`. Các tài khoản seed trong `DbInitializer.cs:46` chạy được chỉ vì đặt `UserName = u.Email`, còn các tài khoản có `UserName != Email` do Admin tạo sẽ luôn thất bại khi truyền `Input.Email` vào `PasswordSignInAsync`.
- **Ảnh hưởng liên module**: Làm vô hiệu hóa quy trình cấp tài khoản nhân sự mới từ `Admin` trên toàn bộ các vai trò (`CHUTRAI`, `QUANLY`, `NHANVIEN`).
- **Kế hoạch khắc phục**:
  - Trong `LoginModel.OnPostAsync`, sử dụng `account` đã tìm được qua `FindByEmailAsync(Input.Email)` (hoặc fallback `FindByNameAsync(Input.Email)` nếu mở rộng form hỗ trợ cả Username):
    ```csharp
    var loginName = account?.UserName ?? Input.Email;
    var result = await _signInManager.PasswordSignInAsync(loginName, Input.Password, Input.RememberMe, lockoutOnFailure: true);
    ```
  - Khuyến nghị thêm validation kiểm tra nếu chưa tìm thấy `account` thì vẫn trả thông báo lỗi chung để chống user enumeration.
- **Test Case**: `TC-BUG-003`.

---

### `BUG-004` [P0 | Security / Broken Authentication] — Lỗ hổng bỏ qua xác thực OTP khi đăng ký (`Register.cshtml.cs`), thiếu chống Brute-Force ở `OtpService.cs` và lỗi cấu trúc tại `Manage/VerifyOtp`

- **Vị trí phát hiện**:
  - [Register.cshtml.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Register.cshtml.cs#L86-L117)
  - [OtpService.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/OtpService.cs#L31-L68)
  - [Manage/VerifyOtp.cshtml.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Manage/VerifyOtp.cshtml.cs#L1-L36) & [Manage/VerifyOtp.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Manage/VerifyOtp.cshtml#L1-L36)
- **Hiện tượng & Nguy cơ bảo mật**:
  1. Bất kỳ người dùng ẩn danh nào gửi HTTP POST trực tiếp tới endpoint `/Identity/Account/Register` (không đi qua flow JS `RequestOtp`/`VerifyOtp`) đều có thể tạo tài khoản với `EmailConfirmed = true` và được đăng nhập tự động ngay lập tức mà **không cần kiểm tra mã OTP**.
  2. `OtpService` cho phép thử sai OTP không giới hạn lần, phân biệt hoa/thường trong key cache, và có modulo bias khi sinh mã.
  3. Trang Razor Page `Areas/Identity/Pages/Account/Manage/VerifyOtp.cshtml` không có handler `OnGet` và `OnPostAsync` trong code-behind `VerifyOtp.cshtml.cs`.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Tại [Register.cshtml.cs#L87-L110](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Register.cshtml.cs#L87-L110), lớp `[AllowAnonymous]` `RegisterModel` giữ lại handler `OnPostAsync` làm fallback không JS:
    ```csharp
    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ...
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            HoTen = Input.HoTen.Trim(),
            EmailConfirmed = true,
            DangHoatDong = true
        };
        var result = await _userManager.CreateAsync(user, Input.Password);
        if (result.Succeeded)
        {
            await _signInManager.SignInAsync(user, isPersistent: false);
    ```
    Handler này hoàn toàn bỏ qua `PendingOtpChallenge` mà `OnPostRequestOtpAsync` / `OnPostVerifyOtpAsync` sử dụng.
  - Tại [OtpService.cs#L37-L67](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/OtpService.cs#L37-L67):
    - `CachePrefix + email` không gọi `.Trim().ToLowerInvariant()`.
    - Hàm `Validate(string email, string otp)` không đếm số lần thử sai để vô hiệu hóa OTP khi nhập sai liên tiếp (trong khi `RegisterModel` tự cài đặt `MaxOtpAttempts = 5` riêng rẽ nhưng `OtpService` không có).
    - `GenerateNumericOtp` dùng `b % 10` trên byte `0..255` (số 0–5 có xác suất $26/256$, số 6–9 là $25/256$, gây lệch phân bố xác suất).
  - Tại [Manage/VerifyOtp.cshtml.cs#L7-L35](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Manage/VerifyOtp.cshtml.cs#L7-L35): file nằm trong thư mục `Manage/`, nhưng khai báo `namespace PigFarmAI.Web.Areas.Identity.Pages.Account` và chỉ có mỗi `OnPostResendAsync()`, thiếu hoàn toàn `OnGet()` và `OnPostAsync()` dù View [Manage/VerifyOtp.cshtml#L10-L17](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Areas/Identity/Pages/Account/Manage/VerifyOtp.cshtml#L10-L17) có form `<form method="post">` và nút submit `Xác thực`.
- **Ảnh hưởng liên module**: Vi phạm nghiêm trọng **OWASP API2:2023 (Broken Authentication)**. Hệ thống trang trại nội bộ có thể bị người lạ tạo tài khoản xác thực giả mạo email (dù chưa có role, vẫn truy cập được các endpoint chỉ yêu cầu `[Authorize]` như Trợ lý AI hỏi đáp kiến thức, tạo rác bảng `AspNetUsers`).
- **Kế hoạch khắc phục**:
  1. Xóa bỏ hoàn toàn nhánh tạo user không qua OTP trong `RegisterModel.OnPostAsync` (chặn `Forbid()` hoặc trả lỗi yêu cầu xác thực OTP; hoặc cân nhắc đóng hẳn endpoint tự đăng ký công khai nếu hệ thống chỉ cấp tài khoản qua `Admin`).
  2. Trong `OtpService.cs`: chuẩn hóa `email = email.Trim().ToLowerInvariant()`, bổ sung bộ đếm `Attempts` giới hạn tối đa 5 lần thử sai trước khi xóa key cache, và dùng `RandomNumberGenerator.GetInt32(0, 10)` thay vì `b % 10`.
  3. Hoàn thiện hoặc gỡ bỏ `Manage/VerifyOtp.cshtml(.cs)` nếu không dùng tới.
- **Test Case**: `TC-BUG-004`.

---

### `BUG-005` [P0 | Authorization / SoD & RBAC Matrix Violation] — Tự phê duyệt phiếu, duyệt thẳng phiếu `NHAP`, `NHANVIEN` tạo được `MO_LO`, và dead-code tại `Details`

- **Vị trí phát hiện**:
  - Tự duyệt & duyệt phiếu nháp: [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L933-L995) (`Approve`) & [Views/PhieuNghiepVu/Details.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/PhieuNghiepVu/Details.cshtml#L11-L22)
  - `NHANVIEN` tạo `MO_LO`: [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L259) (GET `CreateMoLo`) & [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L322) (POST `CreateMoLo`)
  - Dead-code kiểm tra `NguoiLapId`: [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L148-L157) (`Details`)
- **Hiện tượng**:
  1. Quản lý hoặc Chủ trại tự lập phiếu ở trạng thái `NHAP` hoặc `CHO_XAC_NHAN` rồi tự bấm phê duyệt (`Approve`) thành công.
  2. `NHANVIEN` được phân công vào lô có thể truy cập và gửi phiếu `MO_LO` (Mở lô), trái với ma trận phân quyền.
  3. `NHANVIEN` đã hết hạn phân công không thể mở xem chi tiết các phiếu do chính mình lập dù danh sách `PhieuNghiepVu/Index` vẫn hiển thị các phiếu đó.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  1. **Vi phạm nguyên tắc bất kiêm nhiệm (SoD — `TC-06` trong [DAC_TA_HE_THONG.md](file:///c:/Users/nguye/PigFarmAI/docs/DAC_TA_HE_THONG.md#L216))**: Trong `PhieuNghiepVuController.Approve` ([lines 933-995](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L933-L995)), không có bất kỳ kiểm tra `phieu.NguoiLapId == user.Id` nào để ngăn người lập tự duyệt phiếu (đặc biệt với `QUANLY` tự lập phiếu `CHAM_SOC`/`CAN_MAU` và tự phê duyệt). Ngoài ra, dòng 964:
     ```csharp
     if (phieu.TrangThai != TrangThaiPhieuConstants.ChoXacNhan && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
     ```
     cho phép duyệt thẳng phiếu ở trạng thái `NHAP`, bỏ qua bước `SendForApproval` (`NHAP -> CHO_XAC_NHAN`) được quy định ở [DAC_TA_HE_THONG.md#L204-L206](file:///c:/Users/nguye/PigFarmAI/docs/DAC_TA_HE_THONG.md#L204-L206), và View `Details.cshtml:12` cũng hiển thị nút Duyệt cho phiếu `NHAP`.
  2. **Sai RBAC `CreateMoLo`**: Theo [DAC_TA_HE_THONG.md#L88](file:///c:/Users/nguye/PigFarmAI/docs/DAC_TA_HE_THONG.md#L88), chức năng **Mở lô nuôi mới (`MO_LO`)** chỉ dành cho `CHUTRAI` và `QUANLY` (`NHANVIEN` là `-`). Nhưng tại `CreateMoLo` GET (dòng 259) và POST (dòng 322):
     ```csharp
     if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid();
     ```
     đã cho phép cả `NHANVIEN` tạo phiếu `MO_LO`.
  3. **Dead-code tại `Details` (dòng 149-157)**:
     ```csharp
     if (!await _authService.CanAccessLoAsync(User, phieu.LoId)) return Forbid();

     // Kiểm tra quyền xem lô
     var canAccess = await _authService.CanAccessLoAsync(User, phieu.LoId);
     var user = await _userManager.GetUserAsync(User);
     if (!canAccess && phieu.NguoiLapId != user?.Id)
     {
         return Forbid();
     }
     ```
     Dòng 149 chặn `Forbid()` và thoát hàm ngay lập tức khi `!CanAccessLoAsync`, khiến toàn bộ khối kiểm tra `phieu.NguoiLapId != user?.Id` ở dòng 152–157 trở thành **mã chết (unreachable)** — mâu thuẫn với `Index` dòng 65 (`permittedLoIds.Contains(p.LoId) || p.NguoiLapId == user.Id`).
- **Ảnh hưởng liên module**: Phá vỡ kiểm soát chéo giữa người ghi nhận và người phê duyệt trên `PhieuNghiepVu` và `SoPhatSinh`, đồng thời gây lỗi `403 Forbidden` không nhất quán giữa danh sách phiếu và chi tiết phiếu đối với `NHANVIEN`.
- **Kế hoạch khắc phục**:
  1. Tại `Approve`: Chặn trạng thái `NHAP` (chỉ duyệt `TrangThai == ChoXacNhan`). Áp dụng quy tắc SoD: chặn `phieu.NguoiLapId == user.Id` đối với `QUANLY` (và với cả `CHUTRAI` trừ khi chọn tùy chọn "Xác nhận ngay" khi lập phiếu nếu thiết kế cho phép Chủ trại ghi nhận trực tiếp — hoặc chặn tuyệt đối trong `Approve` để đúng `TC-06`). Cập nhật đồng bộ điều kiện `canApprove` trên `Views/PhieuNghiepVu/Details.cshtml:12`.
  2. Tại `CreateMoLo` (GET và POST): Đổi điều kiện thành `if (!isChuTrai && !isQuanLy) return Forbid();`.
  3. Tại `Details`: Xóa dòng 149 (`if (!await _authService.CanAccessLoAsync(User, phieu.LoId)) return Forbid();`) để khối logic ở dòng 152–157 hoạt động đúng thiết kế.
- **Test Case**: `TC-BUG-005`.

---

### `BUG-006` [P1 | Business Logic / Missing Core Workflow] — Đứt gãy hoàn toàn quy trình Phiếu Điều Chỉnh (`DIEU_CHINH`) và Đảo Bút Toán (`DaoButToanId`)

- **Vị trí phát hiện**:
  - [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L1148-L1152) (`Cancel`)
  - [PlaceholderController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PlaceholderController.cs#L33-L37) (`DieuChinh`)
  - [SoPhatSinhService.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/SoPhatSinhService.cs#L222-L295) (`PostApprovedPhieuAsync`)
- **Hiện tượng**: Khi một phiếu (`MO_LO`, `CHAM_SOC`, `XUAT_BAN`) đã được phê duyệt `CHINH_THUC` nhưng có sai sót số liệu (ví dụ nhập thừa heo chết hoặc nhầm kg cám), người dùng bị chặn không cho hủy (`Cancel`), được thông báo *"Phải lập yêu cầu Điều chỉnh số liệu"*, nhưng toàn bộ hệ thống không có màn hình hay action nào để tạo hoặc duyệt phiếu `DIEU_CHINH`.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - `PlaceholderController.DieuChinh` ([line 36](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PlaceholderController.cs#L36)) chỉ chuyển hướng sang `PhieuNghiepVu/Index?loaiPhieu=DIEU_CHINH`.
  - `PhieuNghiepVuController` không có `CreateDieuChinh`, `EditDieuChinh`, và `Approve` ([lines 971-994](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L971-L994)) không có nhánh thẩm quyền cho `LoaiPhieuConstants.DieuChinh`.
  - `SoPhatSinhService.PostApprovedPhieuAsync` ([lines 278-287](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/SoPhatSinhService.cs#L278-L287)) chỉ biết sinh bản ghi `SoPhatSinh` gắn với `ChiTietNguonId = ct.ChiTietId`, không có cơ chế gán `DaoButToanId` để đảo ngược bút toán gốc bị sai (dù bảng `SoPhatSinhs` và ràng buộc `CK_SoPhatSinh_Nguon` ở [ApplicationDbContext.cs#L117-L118](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Data/ApplicationDbContext.cs#L117-L118) đã thiết kế sẵn cột `DaoButToanId`).
- **Ảnh hưởng liên module**: Làm bế tắc hoàn toàn nghiệp vụ sửa sai dữ liệu sau khi ghi sổ trên `PhieuNghiepVu` ↔ `SoPhatSinh` ↔ `BaoCao`. Quản lý trại buộc phải can thiệp DB thủ công nếu nhập sai phiếu đã duyệt.
- **Kế hoạch khắc phục**:
  1. Thiết kế ViewModel + Action `CreateDieuChinh` (cho phép `QUANLY`/`CHUTRAI` chọn phiếu `CHINH_THUC` bị sai, nhập lý do và giá trị thay thế đúng).
  2. Bổ sung nhánh duyệt `DIEU_CHINH` (chỉ `CHUTRAI` theo [DAC_TA_HE_THONG.md#L95](file:///c:/Users/nguye/PigFarmAI/docs/DAC_TA_HE_THONG.md#L95)) và mở rộng `PostApprovedPhieuAsync` để vừa sinh bản ghi `SoPhatSinh { DaoButToanId = oldEntry.ButToanId, PhieuCanCuId = adjustmentPhieu.PhieuId }` vừa sinh bút toán mới (nếu điều chỉnh giá trị), nằm trong cùng transaction có kiểm tra `StockTimeline.IsNonNegative`.
- **Test Case**: `TC-BUG-006`.

---

### `BUG-007` [P1 | Business Logic / KPI Distortion] — Dashboard (`Home`) tính số heo đã xuất bán (`XUAT_DAN`) vào tỷ lệ hao hụt

- **Vị trí phát hiện**:
  - [DashboardViewModel.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Models/ViewModels/DashboardViewModel.cs#L70-L71) (`ActiveBatchItemViewModel`)
  - [HomeController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L281-L301) & [HomeController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L407-L408)
- **Hiện tượng**: Khi một lô nuôi thực hiện xuất bán tỉa (bán một phần đàn trước khi kết thúc lô, ví dụ nhập 100 con, chết 0 con, đã bán 80 con, còn lại trong chuồng 20 con), màn hình Dashboard (`Home/Index`) hiển thị **Tỷ lệ sống = 20%** và **Tỷ lệ hao hụt = 80%** cho lô đó, đồng thời kéo tụt **Tỷ lệ sống trung bình toàn trại** trên thẻ KPI.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Trong `ActiveBatchItemViewModel` ([DashboardViewModel.cs#L70-L71](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Models/ViewModels/DashboardViewModel.cs#L70-L71)):
    ```csharp
    public double TyLeSong => SoConBanDau > 0 ? Math.Round((double)SoConHienTai / SoConBanDau * 100, 1) : 0;
    public decimal TyLeHaoHut => SoConBanDau > 0 ? Math.Round((decimal)(SoConBanDau - SoConHienTai) / SoConBanDau * 100, 1) : 0m;
    ```
    Công thức gán đồng nhất `SoConBanDau - SoConHienTai` (bao gồm cả `xuatDan + chet`) là heo hao hụt, trong khi `HomeController.cs:200` đã tính biến `chet` và `xuatDan` nhưng không truyền vào `ActiveBatchItemViewModel`.
  - Tương tự ở thẻ KPI tổng toàn trại ([HomeController.cs#L408](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L408)):
    ```csharp
    if (initialTotal > 0) model.TyLeSongTrungBinh = Math.Round(100d * model.TongSoHeoHienTai / initialTotal, 1);
    ```
    cũng bỏ sót tổng số heo đã xuất bán, trái ngược hoàn toàn với công thức chuẩn tại [BaoCaoViewModels.cs#L13](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Models/ViewModels/BaoCaoViewModels.cs#L13) (`(TongTonHienTai + TongXuatBan) / TongMoDan`) và [TroLyAIController.cs#L208](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/TroLyAIController.cs#L208) (`(tongTon + tongXuat) / tongMoDan`).
- **Ảnh hưởng liên module**: Mâu thuẫn số liệu trực diện giữa trang chủ `Home` với `BaoCao` và `TroLyAI`, khiến Chủ trại hiểu nhầm lô đang xuất bán thuận lợi thành lô bị dịch bệnh chết hàng loạt.
- **Kế hoạch khắc phục**:
  1. Bổ sung `SoConChet` và `SoConXuatBan` vào `ActiveBatchItemViewModel`.
  2. Sửa công thức: `TyLeSong = (SoConHienTai + SoConXuatBan) / SoConBanDau * 100` và `TyLeHaoHut = SoConChet / SoConBanDau * 100`.
  3. Tại `HomeController.cs:408`, tính `model.TyLeSongTrungBinh = Math.Round(100d * (model.TongSoHeoHienTai + totalActiveXuatDan) / initialTotal, 1);`.
- **Test Case**: `TC-BUG-007`.

---

### `BUG-008` [P1 | Business Logic / Cross-Module Formula Conflict] — Bất nhất công thức Giai đoạn nuôi, Tuổi đàn, Trọng lượng & FCR giữa 4 module

- **Vị trí phát hiện**:
  - Phân chia 4 giai đoạn: [Views/Home/Index.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/Home/Index.cshtml#L19-L22) vs [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L155,L239-L285) vs [Details.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/LoNuoi/Details.cshtml#L135)
  - Tuổi đàn (`soNgayNuoi`): [HomeController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L267) & [TroLyAIController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/TroLyAIController.cs#L121) vs [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L152-L153) & [BaoCaoController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/BaoCaoController.cs#L184-L185)
  - Trọng lượng & FCR: [HomeController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L272), [BaoCaoController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/BaoCaoController.cs#L214), [TroLyAIController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/TroLyAIController.cs#L130-L133), [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L103-L111,L201,L227)
- **Hiện tượng**: Cùng một lô nuôi tại cùng thời điểm, các màn hình `Home`, `LoNuoi/Details`, `BaoCao` và `TroLyAI` hiển thị số ngày tuổi, giai đoạn sinh trưởng, trọng lượng ước tính và chỉ số FCR khác nhau.
- **Truy vết nguyên nhân gốc (Root Cause — 4 điểm xung đột trực tiếp)**:
  1. **Mốc phân chia 4 giai đoạn sinh trưởng không đồng nhất**:
     - `Views/Home/Index.cshtml:19-22` chia theo mốc `<= 20`, `21–60`, `61–100`, `> 100` ngày.
     - `LoNuoiController.cs:239-285` chia theo mốc `1–30`, `31–75`, `76–120`, `> 120` ngày. Ngoài ra `LoNuoiController.cs:155` tính % tiến độ vòng đời bằng `(double)soNgayNuoi / 125 * 100`, nhưng nhãn hiển thị ở `Views/LoNuoi/Details.cshtml:135` lại ghi `(Ngày @soNgayNuoi / 120)`.
  2. **Mốc tính số ngày nuôi (`soNgayNuoi`)**:
     - `HomeController.cs:267` và `TroLyAIController.cs:121` lấy hiệu từ `batch.NgayTao.Date` (ngày tạo hồ sơ hành chính, thậm chí không gắn với ngày nhập đàn thực tế khi nhập Excel dữ liệu quá khứ).
     - `LoNuoiController.cs:152` và `BaoCaoController.cs:184` lấy hiệu từ `MoDan.PhatSinhLuc.Date` (`moLoDetail?.PhatSinhLuc` / `ngayMo ?? batch.NgayTao`).
  3. **Trần nội suy trọng lượng & FCR**:
     - `HomeController.cs:272` và `TroLyAIController.cs:131` chặn trần trọng lượng nội suy (khi chưa cân mẫu) ở **`115m` kg**.
     - `BaoCaoController.cs:214` chặn trần ở **`120m` kg**.
     - `LoNuoiController.cs:201` **không nội suy** theo ngày tuổi (nếu chưa có cân mẫu sẽ giữ nguyên `20m` hoặc trọng lượng giống ban đầu), và tại dòng 227 **gán cứng trọng lượng heo xuất bán bằng `105m` kg/con** (`tongXuat * Math.Max(0, 105m - initialPigWeight)`) thay vì dùng `SoKg` thực tế trên phiếu `XUAT_BAN`.
  4. **Nguồn dữ liệu tổng hợp ở `LoNuoi/Details`**:
     - `LoNuoiController.cs:103-111` đọc tổng `TongMoDan`, `TongChet`, `TongXuatBan` trực tiếp từ `ChiTietGhiNhans` của phiếu `CHINH_THUC` thay vì truy vấn từ `SoPhatSinhs` (bỏ qua mọi bút toán đảo `DaoButToanId`).
- **Ảnh hưởng liên module**: Làm giảm độ tin cậy của toàn bộ lớp báo cáo phân tích và Trợ lý AI khi số liệu giữa các màn hình không khớp nhau.
- **Kế hoạch khắc phục**:
  - Trích xuất toàn bộ logic tính chỉ số lô nuôi (Tuổi đàn chuẩn theo `MoDan.PhatSinhLuc`, Giai đoạn sinh trưởng thống nhất 1 bảng mốc, Trọng lượng ước tính/nội suy, Tăng trọng thực tế, FCR) vào một Domain Service dùng chung (ví dụ `IBatchMetricsService`) đọc thống nhất từ `SoPhatSinh`.
- **Test Case**: `TC-BUG-008`.

---

### `BUG-009` [P1 | Business Logic / Missing Validation Guards] — Thiếu kiểm tra dòng thời gian tồn đàn ở `CreateChamSoc`, thiếu kiểm tra khóa sổ ngày ở `MoLo`/`CanMau`, và sửa sức chứa chuồng nhỏ hơn tồn đàn

- **Vị trí phát hiện**:
  - [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L570-L578) (`CreateChamSoc`)
  - [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L381) (`CreateMoLo`), [L824](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L824) (`CreateCanMau`), [L1552](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L1552) (`EditMoLo`), [L1852](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L1852) (`EditCanMau`)
  - [ChuongController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/ChuongController.cs#L207-L220) (`Edit`)
- **Hiện tượng**:
  1. Nhân viên tạo được phiếu Chăm sóc báo heo chết với thời điểm phát sinh `PhatSinhLuc` trước thời điểm Mở đàn hoặc gây âm đàn trung gian, gửi chờ duyệt thành công, nhưng khi Quản lý bấm Duyệt mới bị `PostApprovedPhieuAsync` từ chối.
  2. Người dùng tạo/sửa được phiếu `MO_LO` hoặc `CAN_MAU` vào ngày đã khóa sổ (`NhatKyNgay.ChotLuc != null`), sau đó bị kẹt không duyệt được.
  3. Chủ trại sửa giảm `SucChua` của chuồng xuống nhỏ hơn số heo đang sống thực tế trong chuồng mà không bị cảnh báo.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  1. Tại `CreateChamSoc` ([PhieuNghiepVuController.cs#L575](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L575)), code chỉ kiểm tra `if (model.SoConChet.Value > currentStock)` (tồn cuối cùng), không gọi `_soPhatSinhService.ValidateStockTimelineAsync(model.LoId, model.PhatSinhLuc, -model.SoConChet.Value)` như đã áp dụng đúng ở `EditChamSoc` (dòng 1656) và `CreateXuatBan` (dòng 1302).
  2. Các action `CreateMoLo`, `EditMoLo`, `CreateCanMau`, `EditCanMau` thiếu bước kiểm tra `await _context.NhatKyNgays.AnyAsync(n => n.LoId == lo.LoId && n.Ngay == model.PhatSinhLuc.Date && n.ChotLuc != null)` (trong khi `Approve` dòng 1016, `CreateChamSoc` dòng 565, `CreateXuatBan` dòng 1292 đều chặn).
  3. Tại `ChuongController.Edit` ([lines 207-220](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/ChuongController.cs#L207-L220)), hệ thống chỉ chặn tắt chuồng khi có lô hoạt động (dòng 210), nhưng cho phép gán tự do `chuong.SucChua = model.SucChua;` (dòng 216) kể cả khi `model.SucChua < currentStock` của lô đang nuôi trong chuồng.
- **Ảnh hưởng liên module**: Sinh phiếu "treo" ở trạng thái `CHO_XAC_NHAN` trên `PhieuNghiepVu` và phá vỡ ràng buộc sức chứa `BR-02` giữa `Chuong` và `LoNuoi`/`Dashboard`.
- **Kế hoạch khắc phục**:
  1. Thay `model.SoConChet.Value > currentStock` ở `CreateChamSoc` bằng `_soPhatSinhService.ValidateStockTimelineAsync(...)`.
  2. Tạo phương thức private dùng chung kiểm tra `ChotLuc != null` cho cả `MoLo`, `CanMau`, `ChamSoc`, `XuatBan`.
  3. Trong `ChuongController.Edit`, nếu chuồng có lô đang hoạt động, kiểm tra `var currentStock = await _soPhatSinhService.GetCurrentStockAsync(activeLo.LoId);` và từ chối nếu `model.SucChua < currentStock`.
- **Test Case**: `TC-BUG-009`.

---

### `BUG-010` [P2 | EF Core & Concurrency] — N+1 Query, Unbounded Query và Race Condition tại `NhatKyNgayController`

- **Vị trí phát hiện**:
  - Auto-create không khóa/bắt trùng khóa: [NhatKyNgayController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L80-L106) & [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L2011-L2035)
  - Truy vấn không lọc `loIds`: [NhatKyNgayController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L109-L118)
  - N+1 Query trong vòng lặp: [NhatKyNgayController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L139-L143)
  - Unbounded Query toàn lịch sử phiếu: [NhatKyNgayController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L183-L186)
- **Hiện tượng**: Trang `NhatKyNgay/Index` chậm dần theo thời gian vận hành và có thể phát sinh lỗi HTTP 500 (`DbUpdateException: Cannot insert duplicate key row in object 'dbo.NhatKyNgays' with unique index 'IX_NhatKyNgays_LoId_Ngay'`) khi nhiều người mở trang cùng lúc vào đầu ngày mới.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  1. **Side-effect & Race Condition trên GET request ([lines 82-106](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L82-L106))**: Action `GET NhatKyNgay/Index` đọc `existingTodayLoIds` rồi `Add` các `NhatKyNgay` còn thiếu và `SaveChangesAsync()` mà không có khóa hay xử lý xung đột `IX_NhatKyNgays_LoId_Ngay`. Hai request đồng thời vào đầu ngày (hoặc 1 request GET trùng với `UpdateDailyCheckFlagsAsync` khi duyệt phiếu ở `PhieuNghiepVuController.cs:2013`) sẽ va chạm Unique Index.
  2. **Unfiltered Queries ([lines 109-118](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L109-L118))**: `todayNhatKys` và `todayTickets` truy vấn toàn bộ lô trong DB (không có `.Where(x => loIds.Contains(x.LoId))`), kéo thừa dữ liệu của các lô không thuộc quyền người dùng đang xem và tải tracking entities không cần thiết (`AsNoTracking` thiếu).
  3. **N+1 Query ([line 142](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L142))**: Bên trong `foreach (var l in loList)`, code gọi tuần tự `int currentStock = await _soPhatSinhService.GetCurrentStockAsync(l.LoId);` thay vì gọi 1 lần `GetCurrentStocksAsync(loIds)`.
  4. **Unbounded Query ([lines 183-186](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs#L183-L186))**: `ticketsInSelectedLo` tải **toàn bộ** phiếu `ChamSoc` trong suốt lịch sử 120+ ngày của lô về bộ nhớ chỉ để đối chiếu cho 30 bản ghi `rawNhatKys` (lấy từ `.Take(30)` ở dòng 179).
- **Ảnh hưởng liên module**: Gây nghẽn SQL Server và giảm độ ổn định cho thao tác tra cứu nhật ký hằng ngày (`NhatKyNgay`) và phê duyệt phiếu (`PhieuNghiepVu`).
- **Kế hoạch khắc phục**:
  1. Bọc bước khởi tạo `NhatKyNgay` với xử lý xung đột Unique Key (hoặc dùng SQL `IF NOT EXISTS` / `MERGE` theo lô).
  2. Thay vòng lặp `GetCurrentStockAsync` bằng `var stockDict = await _soPhatSinhService.GetCurrentStocksAsync(loIds);`.
  3. Bổ sung `.AsNoTracking()` và lọc `.Where(x => loIds.Contains(x.LoId))` cho `todayNhatKys`, `todayTickets`; giới hạn khoảng ngày `[minNgay, maxNgay + 1)` cho `ticketsInSelectedLo`.
- **Test Case**: `TC-BUG-010`.

---

### `BUG-011` [P2 | SQL Server / Missing Constraints & Composite Indexes] — Thiếu Filtered Unique Index cho `BR-01` và thiếu các Composite Index cho truy vấn nóng

- **Vị trí phát hiện**:
  - [ApplicationDbContext.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Data/ApplicationDbContext.cs#L37-L170)
  - Các điểm ghi `LoNuois`: [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L329-L364) (`Create`) & [LoNuoiExcelImportService.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/LoNuoiExcelImportService.cs#L211-L246) (`CommitAsync`)
- **Hiện tượng**: Quy tắc `BR-01` (*Mỗi chuồng tại một thời điểm chỉ có tối đa 1 lô đang hoạt động*) chỉ được bảo vệ bằng logic ứng dụng; đồng thời các bảng giao dịch lớn thiếu Composite Index khiến SQL Server phải thực hiện Index Scan / Key Lookup khi dữ liệu tăng.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Trong `ApplicationDbContext.OnModelCreating` ([lines 37-170](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Data/ApplicationDbContext.cs#L37-L170)):
    1. Bảng `LoNuois` chưa có Filtered Unique Index trên `(ChuongId)` với điều kiện `[DangHoatDong] = 1`. Nếu có thao tác từ nhiều nguồn hoặc đường dẫn code quên khóa `UPDLOCK, HOLDLOCK` trên `Chuongs`, database vẫn cho phép tồn tại 2 lô `DangHoatDong = 1` trong cùng 1 chuồng.
    2. Bảng `PhanCongs`: Chỉ có single-column FK index trên `LoId` và `NguoiDungId`. Trong khi `LivestockAuthorizationService` truy vấn mọi request theo mẫu `(NguoiDungId, TuLuc, DenLuc)` và Dashboard truy vấn theo `(LoId, TuLuc, DenLuc)`.
    3. Bảng `PhieuNghiepVus`: Chỉ có single-column FK index trên `LoId`, không có Composite Index `(LoId, LoaiPhieu, TrangThai)` hay `(TrangThai, TaoLuc)` dù toàn bộ `Home`, `LoNuoi`, `BaoCao`, `PhieuNghiepVu` đều lọc theo bộ cột này.
    4. Bảng `ChiTietGhiNhans`: Không có index trên `(LoaiGhiNhan, PhatSinhLuc)` phục vụ các truy vấn tổng hợp cân mẫu, cấp cám trong ngày.
    5. Bảng `LichSuXuLys`: Không có Composite Index `(PhieuId, ThoiDiem DESC)` hoặc `(ThoiDiem DESC)` cho bảng "Hoạt động gần đây" trên Dashboard.
- **Ảnh hưởng liên module**: Tác động hiệu năng toàn cục lên mọi module đọc dữ liệu (`Home`, `LoNuoi`, `PhieuNghiepVu`, `NhatKyNgay`, `BaoCao`, `TroLyAI`).
- **Kế hoạch khắc phục**:
  - Tạo EF Core Migration bổ sung:
    ```csharp
    // 1. Bảo vệ BR-01 ở tầng SQL Server
    entity.HasIndex(l => l.ChuongId)
        .IsUnique()
        .HasFilter("[DangHoatDong] = 1")
        .HasDatabaseName("UX_LoNuois_ChuongId_Active");

    // 2. Composite Indexes
    // PhanCongs: (NguoiDungId, TuLuc, DenLuc) và (LoId, TuLuc, DenLuc)
    // PhieuNghiepVus: (LoId, LoaiPhieu, TrangThai) và (TrangThai, TaoLuc)
    // ChiTietGhiNhans: (LoaiGhiNhan, PhatSinhLuc)
    // LichSuXuLys: (PhieuId, ThoiDiem) và (ThoiDiem)
    ```
- **Test Case**: `TC-BUG-011`.

---

### `BUG-012` [P2 | Performance & Transaction Hygiene] — Truy vấn `AspNetUsers` lặp lại trên mọi Request, gọi đúp `GetPermittedLoIdsAsync`, tính tồn thừa tại `Chuong/Index` và giữ Lock sớm tại `LoNuoi/Edit`

- **Vị trí phát hiện**:
  - Security Stamp Validation trên mọi request: [Program.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Program.cs#L101-L130)
  - Gọi đúp `GetPermittedLoIdsAsync`: [ChuongController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/ChuongController.cs#L107) & [L118](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/ChuongController.cs#L118)
  - Tính `GetCurrentStocksAsync` không sử dụng tại View: [ChuongController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/ChuongController.cs#L57-L81) vs [Views/Chuong/Index.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/Chuong/Index.cshtml#L41-L48)
  - Giữ Lock & không Rollback trước khi render View lỗi: [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs#L426-L460)
- **Hiện tượng**: Mỗi HTTP request tạo ra nhiều truy vấn lặp lại vào `AspNetUsers` và `AspNetUserRoles`; trang `Chuong/Details` gọi kiểm tra phân quyền 2 lần; trang `Chuong/Index` tính tổng tồn đàn nhưng không hiển thị; `LoNuoi/Edit` giữ transaction khóa chuồng khi báo lỗi chuyển chuồng.
- **Truy vết nguyên nhân gốc (Root Cause)**:
  1. `Program.cs:104` đặt `SecurityStampValidatorOptions.ValidationInterval = TimeSpan.Zero`, đồng thời `OnValidatePrincipal` ([lines 109-129](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Program.cs#L109-L129)) gọi `SecurityStampValidator.ValidatePrincipalAsync(cookie)` (1 query `AspNetUsers`) và tiếp tục gọi `await users.GetUserAsync(cookie.Principal)` (thêm 1 query `AspNetUsers`). Sau đó vào Controller và `LivestockAuthorizationService`, lại tiếp tục gọi `_userManager.GetUserAsync(User)` và `IsInRoleAsync(...)` thêm nhiều lần cho cùng 1 HTTP request.
  2. `ChuongController.Details`: Gọi `_authService.GetPermittedLoIdsAsync(User)` ở dòng 107 để kiểm tra `hasAccess`, rồi dòng 118 lại gọi thêm một lần nữa để lọc `chuong.LoNuois`.
  3. `ChuongController.Index`: Thực thi `GetCurrentStocksAsync(activeLoIds)` ở dòng 64 và gán `SoHeoHienTai` vào ViewModel (dòng 80), nhưng bảng trong `Views/Chuong/Index.cshtml` chỉ có 6 cột (Mã chuồng, Tên chuồng, Sức chứa, Lô đang nuôi, Trạng thái, Thao tác) và không dùng tới `SoHeoHienTai`.
  4. `LoNuoiController.Edit`: Mở transaction và chạy `SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK)` ở dòng 426–429; khi rơi vào nhánh lỗi ở dòng 455–460 (`hasPosted`), code thực hiện `await _context.Chuongs.ToListAsync()` và `return View(model);` mà không `RollbackAsync()` sớm (và truyền `"TenChuong"` thay vì `"TenHienThi"` như dòng 477).
- **Ảnh hưởng liên module**: Tăng tải DB không cần thiết trên toàn hệ thống và giữ lock `HOLDLOCK` lâu hơn mức cần thiết khi sửa lô.
- **Kế hoạch khắc phục**:
  1. Trong `OnValidatePrincipal`: kiểm tra `user` một lần hoặc tận dụng `HttpContext.Items` (cache per-request) để `LivestockAuthorizationService` không phải truy vấn lại `AspNetUsers` và `AspNetUserRoles` nhiều lần trong cùng request.
  2. Tái sử dụng biến `permittedLoIds` trong `ChuongController.Details`.
  3. Xóa truy vấn thừa ở `ChuongController.Index` hoặc bổ sung cột hiển thị tỷ lệ lấp đầy lên `Views/Chuong/Index.cshtml`.
  4. Tại `LoNuoiController.Edit`, gọi `await batchTransaction.RollbackAsync();` trước khi tải lại `SelectList` (`TenHienThi`) và trả về View khi lỗi.
- **Test Case**: `TC-BUG-012`.

---

### `BUG-013` [P3 | Architecture & Config Debt] — Trùng lặp SMTP Email Sender (`SmtpClient`) và gán cứng `OpenAiModel`

- **Vị trí phát hiện**:
  - [Program.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Program.cs#L74-L76,L292-L354) (`GmailIdentityEmailSender : IEmailSender`)
  - [EmailService.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/EmailService.cs#L15-L124) (`EmailSender : IAppEmailSender`)
  - [AdminController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/AdminController.cs#L45)
- **Truy vết nguyên nhân gốc (Root Cause)**:
  - Codebase tồn tại 2 lớp gửi SMTP email đều dùng `System.Net.Mail.SmtpClient` đọc cùng section `"Smtp"`: `GmailIdentityEmailSender` (trong `Program.cs`, phục vụ Identity `IEmailSender`) và `EmailSender` (trong `Services/EmailService.cs`, phục vụ `IAppEmailSender` cho OTP; lưu ý comment ở `Program.cs:93` ghi nhầm là *"MailKit email sender"* dù `EmailService.cs:4` dùng `System.Net.Mail`).
  - `AdminController.Index` gán cứng chuỗi `OpenAiModel = "gpt-4.1-mini"` ở dòng 45 thay vì đọc từ `IOptions<OpenAiOptions>` (dù `Program.cs:154` đã bind `OpenAiOptions` từ `"OpenAI"`).
- **Kế hoạch khắc phục**: Hợp nhất `GmailIdentityEmailSender` và `EmailSender` (cho một lớp triển khai cả `IEmailSender` và `IAppEmailSender`), và inject `IOptions<OpenAiOptions>` vào `AdminController`.
- **Test Case**: `TC-BUG-013`.

---

### `BUG-014` [P3 | Tech Debt / Dead Code] — 7 file Razor View dư thừa trong `Views/Placeholder/`

- **Vị trí phát hiện**:
  - [PlaceholderController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PlaceholderController.cs#L1-L67)
  - Thư mục `src/PigFarmAI.Web/Views/Placeholder/`: `BaoCao.cshtml`, `CanMauKiemDem.cshtml`, `DieuChinh.cshtml`, `KhoaKy.cshtml`, `NhapExcel.cshtml`, `TroLyAI.cshtml`, `XuatBan.cshtml`.
- **Truy vết nguyên nhân gốc (Root Cause)**: Tất cả 7 action trong `PlaceholderController` hiện đều thực hiện `RedirectToAction(...)` sang các Controller chính thức (`PhieuNghiepVu`, `NhatKyNgay`, `BaoCao`, `LoNuoi`, `TroLyAI`), khiến 7 file `.cshtml` tương ứng không bao giờ được render.
- **Kế hoạch khắc phục**: Rà soát các route tham chiếu menu và xóa 7 file `.cshtml` không còn sử dụng sau khi hoàn thiện trang điều chỉnh (`BUG-006`).
- **Test Case**: `TC-BUG-014`.

---

## 4. Ma Trận Ảnh Hưởng Liên Module & Sơ Đồ Truy Vết

### 4.1. Sơ Đồ Lan Truyền Ảnh Hưởng (Mermaid Flowchart)

```mermaid
flowchart TD
    Auth["Identity / OtpService / Admin (BUG-003, BUG-004, BUG-012)"] -->|"User bi khoa hoac doi vai tro"| PhanCong["PhanCong / CK_PhanCong_ThoiGian (BUG-002)"]
    PhanCong -->|"Ca phan cong tuong lai"| LoNuoi["LoNuoi / CloseBatch & Edit (BUG-002, BUG-011, BUG-012)"]
    LoNuoi -->|"LoId, Details & SucChua"| Chuong["Chuong / Edit (BUG-009, BUG-012)"]
    LoNuoi -->|"Thieu UX BR-01 & Unboxing"| Phieu["PhieuNghiepVu (BUG-005, BUG-006, BUG-009)"]
    Phieu -->|"Tu duyet, duyet NHAP, thieu DIEU_CHINH"| Ledger["SoPhatSinh & NhatKyNgay (BUG-006, BUG-010, BUG-011)"]
    Ledger -->|"So du, Hao hut, Can mau, Cam"| Metrics["Home / BaoCao / TroLyAI / LoNuoi Details (BUG-001, BUG-007, BUG-008)"]
```

### 4.2. Ma Trận Ảnh Hưởng Giữa Các Module

| Module nguồn lỗi | `Identity / Admin` | `Chuong` | `LoNuoi` | `PhanCong` | `PhieuNghiepVu` | `SoPhatSinh` | `NhatKyNgay` | `Home` | `BaoCao` | `TroLyAI` |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`LoNuoi` (`BUG-001, 011, 012`)** | - | X | **Gốc** | X | X | - | - | X | - | - |
| **`Admin & Identity` (`BUG-002, 003, 004, 012`)** | **Gốc** | - | X | X | X | - | - | X | X | X |
| **`PhieuNghiepVu` (`BUG-005, 006, 009`)** | - | - | X | - | **Gốc** | X | X | X | X | X |
| **`NhatKyNgay` (`BUG-010`)** | - | - | - | - | X | - | **Gốc** | X | - | - |
| **`Home & BaoCao & AI` (`BUG-007, 008`)** | - | - | X | - | - | - | - | **Gốc** | **Gốc** | **Gốc** |
| **`ApplicationDbContext` (`BUG-011`)** | - | X | X | X | X | X | X | X | X | X |

---

## 5. Kế Hoạch Sửa Lỗi Theo Giai Đoạn & Kế Hoạch Kiểm Thử

### 5.1. Lộ Trình Khắc Phục Đề Xuất (4 Phase)

| Phase | Mục tiêu | Danh sách BUG-ID | Công việc kỹ thuật chính |
| :---: | :--- | :--- | :--- |
| **Phase 1** | Vá khẩn cấp lỗ hổng bảo mật, SoD & lỗi crash runtime/đăng nhập | `BUG-001`, `BUG-002`, `BUG-003`, `BUG-004`, `BUG-005` | Đổi unboxing `TyLeHaoHut` sang `decimal`; xử lý ca tương lai khi đóng `PhanCong`; sửa `LoginModel` tìm Username theo Email; đóng bypass OTP ở `RegisterModel.OnPostAsync` & giới hạn thử sai trong `OtpService`; chặn tự phê duyệt & duyệt phiếu `NHAP`, khóa `NHANVIEN` khỏi `CreateMoLo`, bỏ guard trùng lặp chặn người lập xem `Details`. |
| **Phase 2** | Đồng bộ nghiệp vụ cốt lõi, công thức KPI & luồng Điều chỉnh | `BUG-006`, `BUG-007`, `BUG-008`, `BUG-009` | Tạo `IBatchMetricsService` thống nhất tuổi đàn, 4 giai đoạn, trọng lượng, FCR, tỷ lệ sống/hao hụt; sửa `DashboardViewModel`; bổ sung `ValidateStockTimelineAsync` cho `CreateChamSoc` & kiểm tra `ChotLuc` cho `MoLo`/`CanMau`; xây dựng luồng `DIEU_CHINH` & đảo `DaoButToanId`. |
| **Phase 3** | Tối ưu EF Core, xử lý Concurrency & bổ sung Index SQL Server | `BUG-010`, `BUG-011`, `BUG-012` | Tạo Migration thêm `UX_LoNuois_ChuongId_Active` + các Composite Index; khử N+1, lọc theo `loIds`/30 ngày và chống trùng khóa `NhatKyNgay`; tối ưu tra cứu User/Claims per-request và `RollbackAsync()` sớm ở `LoNuoi/Edit`. |
| **Phase 4** | Dọn dẹp kiến trúc & mã thừa | `BUG-013`, `BUG-014` | Hợp nhất 1 SMTP Sender, đọc `OpenAiOptions` qua `IOptions`, dọn các file View dư thừa trong `Views/Placeholder/`. |

### 5.2. Kế Hoạch Kiểm Thử (`tests/PigFarmAI.Checks/Program.cs` & Integration Tests)

| Test Case ID | Liên kết BUG | Điều kiện tiên quyết & Dữ liệu đầu vào | Thao tác thực hiện | Kết quả mong đợi (Expected Result) |
| :--- | :---: | :--- | :--- | :--- |
| `TC-BUG-001` | `BUG-001` | Lô mở 100 con, duyệt phiếu chết 5 con (`5.0%`). | Mở `GET /LoNuoi/Details/{loId}`. | Hiển thị tỷ lệ hao hụt `5.0%` và kích hoạt badge cảnh báo màu đỏ (`> 3%`). |
| `TC-BUG-002` | `BUG-002` | Lô A đang nuôi có phân công `TuLuc = Today.AddDays(2)`. | Gọi `Admin/ToggleUserStatus` hoặc `LoNuoi/CloseBatch`. | Transaction thành công, không ném `CK_PhanCong_ThoiGian`; phân công tương lai bị xóa hoặc log lại sạch sẽ. |
| `TC-BUG-003` | `BUG-003` | Admin tạo user với `UserName = "kythuat99"`, `Email = "kt99@pigfarm.vn"`. | Đăng nhập tại `/Identity/Account/Login` bằng Email `"kt99@pigfarm.vn"`. | Đăng nhập thành công và điều hướng vào Dashboard theo đúng Role. |
| `TC-BUG-004` | `BUG-004` | Client ẩn danh gửi POST trực tiếp tới `/Identity/Account/Register` không có Challenge OTP; thử sai OTP > 5 lần. | Gửi POST bypass OTP; gửi 6 lần mã sai tới `OtpService.Validate`. | Hệ thống từ chối tạo tài khoản nếu chưa xác thực OTP; lần thử thứ 6 trả về thất bại và xóa OTP khỏi cache. |
| `TC-BUG-005` | `BUG-005` | User A (`QUANLY`) lập phiếu `CHAM_SOC` ở trạng thái `NHAP` rồi `CHO_XAC_NHAN`; User B (`NHANVIEN`). | User A tự gọi `POST /PhieuNghiepVu/Approve/{id}`; User B gọi `GET /PhieuNghiepVu/CreateMoLo`; User B hết hạn phân công xem `Details` phiếu mình lập. | User A bị chặn tự duyệt & duyệt phiếu `NHAP`; User B bị `403` ở `CreateMoLo` nhưng xem được `Details` phiếu tự lập. |
| `TC-BUG-006` | `BUG-006` | Phiếu `CHAM_SOC` báo chết 10 con đã `CHINH_THUC`. | `QUANLY` lập phiếu `DIEU_CHINH` sửa thành 2 con; `CHUTRAI` duyệt phiếu. | Sinh bút toán đảo (`DaoButToanId` trỏ bút toán +10) và bút toán mới (`-2`), tồn đàn tăng lại chính xác `+8` con. |
| `TC-BUG-007` | `BUG-007` | Lô mở 100 con, chết 2 con, xuất bán tỉa 80 con, tồn 18 con. | Mở `GET /Home/Index`. | Lô hiển thị Tỷ lệ sống = `98.0%`, Tỷ lệ hao hụt = `2.0%` (không tính 80 con xuất bán vào hao hụt). |
| `TC-BUG-008` | `BUG-008` | Lô đã mở đàn 50 ngày trước (`MoDan.PhatSinhLuc`), xuất bán một phần (có `SoKg` thực tế), có phiếu cân mẫu. | Đối chiếu số liệu giữa `Home`, `LoNuoi/Details`, `BaoCao/Index` và `TroLyAI`. | Tuổi đàn, Giai đoạn sinh trưởng, Trọng lượng bình quân và FCR khớp hoàn toàn trên cả 4 màn hình. |
| `TC-BUG-009` | `BUG-009` | Lô có ngày `NhatKyNgay` đã chốt (`ChotLuc != null`); Lô tồn 50 con. | Lập `CreateChamSoc` lùi ngày trước `MO_DAN`; lập `CreateCanMau` vào ngày đã chốt; sửa `Chuong.SucChua = 30` (< 50). | Cả 3 thao tác bị chặn ngay bằng `ModelState` lỗi nghiệp vụ rõ ràng, không tạo phiếu treo. |
| `TC-BUG-010` | `BUG-010` | 50 lô đang nuôi, 10 request mở đồng thời `GET /NhatKyNgay/Index` vào ngày mới. | Bắn request song song & đếm số câu SQL qua EF Logging/Profiler. | Không phát sinh `DbUpdateException` trùng khóa `(LoId, Ngay)`; không có vòng lặp N+1 gọi `GetCurrentStockAsync`. |
| `TC-BUG-011` | `BUG-011` | 2 request đồng thời `Create` lô `DangHoatDong = true` cho cùng `ChuongId` (bỏ qua lock app khi test DB). | Thực thi 2 lệnh `INSERT LoNuois` song song ở mức SQL. | Filtered Unique Index `UX_LoNuois_ChuongId_Active` chặn cứng ở tầng SQL Server, đảm bảo `BR-01`. |
| `TC-BUG-012` | `BUG-012` | Bật EF Core SQL Logging khi gọi 1 request trang `Chuong/Details` và `LoNuoi/Edit` nhánh lỗi `hasPosted`. | Quan sát số query vào `AspNetUsers`, `PhanCongs`, `Chuongs`. | Không gọi đúp `GetPermittedLoIdsAsync`; Transaction tại `LoNuoi/Edit` được rollback trước khi render View. |
| `TC-BUG-013` | `BUG-013` | Kiểm tra cấu hình DI và `appsettings.json`. | Chạy test DI resolution & gửi OTP/Reset Password; thay đổi `OpenAI:Model`. | Cả Identity và OTP dùng chung 1 Email Sender; `Admin/Index` hiển thị đúng model cấu hình. |
| `TC-BUG-014` | `BUG-014` | Kiểm tra build & toàn bộ link điều hướng sau khi dọn View thừa. | Chạy `dotnet build` và kiểm tra điều hướng từ Sidebar. | Build sạch không lỗi; mọi route điều hướng hoạt động bình thường. |

