# Kế Hoạch Xác Minh & Khắc Phục Các Vấn Đề P0 (PigFarmAI)

- **Ngày lập:** 14/11/2026
- **Tài liệu căn cứ:** [FEATURE_AUDIT.md](file:///c:/Users/nguye/PigFarmAI/docs/ai-management/audits/FEATURE_AUDIT.md)
- **Mục tiêu:** Xác minh tính xác thực của 3 vấn đề mức P0 dựa trên mã nguồn thực tế, phân tích tác động chéo giữa các chức năng, đề xuất giải pháp kỹ thuật an toàn, thiết kế bộ ca kiểm thử (test cases) và xác lập thứ tự khắc phục tối ưu.
- **Quy tắc tuân thủ:** **Chỉ phân tích và lập kế hoạch, chưa chỉnh sửa mã nguồn ứng dụng hay cấu trúc cơ sở dữ liệu.**

---

## 1. Bảng Tổng Hợp Kết Quả Xác Minh Thực Tế

| Mã lỗi | Tên vấn đề | Trạng thái xác minh | Vị trí mã nguồn thực tế | Mức độ rủi ro |
| :--- | :--- | :---: | :--- | :---: |
| **P0-01** | Lỗ hổng phân quyền: Nhân viên (`NHANVIEN`) có thể trả lại (`Reject`) phiếu nghiệp vụ | **XÁC THỰC 100% (TỒN TẠI)** | `src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs` (Dòng 1070–1081) | Rất cao (Broken Access Control) |
| **P0-02** | Lỗ hổng kiểm soát truy cập: Quản lý (`QUANLY`) sau khi hết hạn phân công vẫn giữ toàn quyền ghi/duyệt | **XÁC THỰC 100% (TỒN TẠI)** | `src/PigFarmAI.Web/Services/LivestockAuthorizationService.cs` (Dòng 66–70) | Rất cao (Stale Assignment Privilege) |
| **P0-03** | Sai lệch dữ liệu Sổ phát sinh & tính sai chỉ số FCR trong Trợ lý AI khi lô đã xuất bán | **XÁC THỰC 100% (TỒN TẠI)** | `src/PigFarmAI.Web/Controllers/TroLyAIController.cs` (Dòng 85–101, 139–142, 176–205) | Cao (Data Corruption in AI Prompt) |

---

## 2. Đánh Giá Rủi Ro Tác Động & Cơ Chế Chống Lỗi Mới (Regression Prevention)

Trước khi tiến hành sửa mã nguồn, việc rà soát kỹ lưỡng các tác động phụ (side effects) là bắt buộc nhằm đảm bảo:
1. **Không làm hỏng quyền Xem / Tra cứu lịch sử của Quản lý:** Quản lý cũ khi chuyển trại vẫn phải xem được báo cáo, sổ sách của các lứa nuôi quá khứ mà họ từng phụ trách.
2. **Không gây chuyển trạng thái phiếu bất hợp lệ:** Action `Reject` chỉ được phép kích hoạt khi phiếu đang thực sự ở trạng thái `CHO_XAC_NHAN`.
3. **Không phá vỡ công thức tính FCR chuẩn:** Công thức tăng trọng trong `TroLyAIController` phải đồng nhất 100% với `BaoCaoController` (`+ kgXuat`).
4. **Không làm gãy bất kỳ bài kiểm tra nào trong `PigFarmAI.Checks`:** Bộ kiểm tra hiện hữu chạy hoàn toàn độc lập, các logic bổ sung sẽ được bao bọc an toàn.

---

## 2. Chi Tiết Xác Minh & Phân Tích Từng Vấn Đề

---

### VẤN ĐỀ P0-01: Lỗ hổng phân quyền tại action Reject phiếu nghiệp vụ

#### 2.1.1. Bằng chứng mã nguồn xác thực lỗi
Tại `src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs`:
- Trong action `Approve` (Dòng 944–948, 971–994), hệ thống kiểm soát quyền duyệt cực kỳ nghiêm ngặt:
  ```csharp
  // Nhân viên không được quyền duyệt phiếu
  if (isNhanVien && !isQuanLy && !isChuTrai)
  {
      return Forbid();
  }
  ...
  // MoLo & XuatBan: chỉ isChuTrai
  // ChamSoc & CanMau: isChuTrai || isQuanLy
  ```
- Trong khi đó, tại action `Reject` (Dòng 1070–1081), logic lại viết:
  ```csharp
  var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
  var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
  var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

  if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid(); // <-- Cho phép cả Nhân viên đi qua!

  var phieu = await _context.PhieuNghiepVus.FindAsync(id);
  if (phieu == null) return NotFound();
  if (!await _authService.CanAccessLoAsync(User, phieu.LoId)) return Forbid();

  // Chỉ chặn MoLo và XuatBan nếu không phải ChuTrai:
  if ((phieu.LoaiPhieu == LoaiPhieuConstants.MoLo || phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan) && !isChuTrai) return Forbid();
  ```
- **Mâu thuẫn với thiết kế giao diện:** Tại `Views/PhieuNghiepVu/Details.cshtml` (Dòng 24), biến `canReject` được định nghĩa:
  ```razor
  bool canReject = (isChuTrai || (isQuanLy && (Model.LoaiPhieu == "CHAM_SOC" || Model.LoaiPhieu == "CAN_MAU"))) && (Model.TrangThai == "CHO_XAC_NHAN");
  ```
  Nghĩa là giao diện **chỉ hiển thị nút Trả lại cho Chủ trại và Quản lý**. Tuy nhiên, do Backend không chặn `NHANVIEN`, một tài khoản nhân viên bất kỳ khi gửi `POST /PhieuNghiepVu/Reject/{id}` sẽ qua mặt UI và trả lại thành công bất kỳ phiếu Chăm sóc / Cân mẫu nào trong lô họ phụ trách.

#### 2.1.2. Phân tích tác động đến các chức năng liên quan
1. **Phân tách nhiệm vụ (Separation of Duties):** Nhân viên cấp dưới có thể từ chối/trả lại phiếu do Quản lý hoặc nhân viên khác lập, làm đảo lộn quy trình phê duyệt cấp bậc.
2. **Quy trình Chốt ca hằng ngày (`NhatKyNgayController.ChotNgay`):** Khi một phiếu bị chuyển sang trạng thái `TRA_LAI`, nó không còn là `CHO_XAC_NHAN`, nhưng lại làm gián đoạn điều kiện nghiệm thu cấp cám (`DaKiemTraCam` tại dòng 261 yêu cầu phiếu `CHINH_THUC`).
3. **Tính toàn vẹn của Nhật ký kiểm toán (`LichSuXuLy`):** Nhật ký sẽ ghi nhận hành động `TRA_LAI` bởi một người dùng không có thẩm quyền duyệt/trả phiếu.

#### 2.1.3. Đề xuất phương án sửa an toàn
Cập nhật phân quyền và kiểm soát trạng thái trong `PhieuNghiepVuController.Reject` để đồng bộ 100% với quy tắc của `Approve` và điều kiện `canReject` trên giao diện:
```csharp
// 1. Chặn tuyệt đối Nhân viên (chỉ Quản lý hoặc Chủ trại mới có thẩm quyền trả lại phiếu)
if (isNhanVien && !isQuanLy && !isChuTrai)
{
    return Forbid();
}

// 2. Chặn chuyển trạng thái sai: Chỉ cho phép trả lại phiếu đang ở trạng thái Chờ xác nhận
if (phieu.TrangThai != TrangThaiPhieuConstants.ChoXacNhan)
{
    TempData["ErrorMessage"] = "Chỉ có thể trả lại phiếu đang ở trạng thái 'Chờ xác nhận'.";
    return RedirectToAction(nameof(Details), new { id });
}

// 3. Phân định thẩm quyền theo loại phiếu
if (phieu.LoaiPhieu == LoaiPhieuConstants.MoLo || phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan)
{
    if (!isChuTrai)
    {
        TempData["ErrorMessage"] = "Chỉ Chủ trang trại mới có quyền trả lại phiếu Mở đàn / Xuất bán.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
else if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc || phieu.LoaiPhieu == LoaiPhieuConstants.CanMau)
{
    if (!isChuTrai && !isQuanLy)
    {
        TempData["ErrorMessage"] = "Chỉ Quản lý hoặc Chủ trang trại mới có quyền trả lại phiếu Chăm sóc / Cân mẫu.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
```

#### 2.1.4. Bộ kiểm thử cần thực hiện (Test Cases)
- **TC-P0-01-A:** Tài khoản `nhanvien@pigfarm.vn` gọi `POST /PhieuNghiepVu/Reject/{id}` đối với phiếu `CHAM_SOC` (trạng thái `CHO_XAC_NHAN`) thuộc lô mình đang phụ trách -> **Kỳ vọng:** Trả về `403 Forbidden`.
- **TC-P0-01-B:** Tài khoản `quanly@pigfarm.vn` gọi `POST /PhieuNghiepVu/Reject/{id}` đối với phiếu `CHAM_SOC` thuộc lô mình phụ trách -> **Kỳ vọng:** Trả phiếu thành công, trạng thái chuyển thành `TRA_LAI`.
- **TC-P0-01-C:** Tài khoản `quanly@pigfarm.vn` gọi `POST /PhieuNghiepVu/Reject/{id}` đối với phiếu `XUAT_BAN` hoặc `MO_LO` -> **Kỳ vọng:** Bị từ chối (`ErrorMessage` cảnh báo chỉ Chủ trại có quyền).
- **TC-P0-01-D:** Tài khoản `chutrai@pigfarm.vn` gọi `POST /PhieuNghiepVu/Reject/{id}` đối với bất kỳ phiếu nào -> **Kỳ vọng:** Thành công.

---

### VẤN ĐỀ P0-02: Lỗ hổng kiểm soát truy cập của Quản lý đã hết hạn phân công

#### 2.2.1. Bằng chứng mã nguồn xác thực lỗi
Tại `src/PigFarmAI.Web/Services/LivestockAuthorizationService.cs`:
```csharp
public async Task<bool> CanAccessLoAsync(ClaimsPrincipal user, long loId)
{
    ...
    if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
    {
        // Quản lý: Có quyền xem và quản lý các lô mình đang phụ trách hoặc đã từng phụ trách (kể cả lô đã đóng)
        return await _context.PhanCongs.AnyAsync(p => p.LoId == loId && p.NguoiDungId == appUser.Id);
    }

    // Nhân viên: Quyền thao tác trên lô chỉ có hiệu lực trong khoảng phân công hiện tại
    return await _context.PhanCongs.AnyAsync(p => p.LoId == loId && p.NguoiDungId == appUser.Id 
        && p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now));
}
```
- **Hệ quả thực tế:**
  1. Giả sử Quản lý A được phân công quản lý Lô 01 từ `01/01/2026` đến `30/06/2026`. Sau ngày `30/06/2026`, Chủ trại bàn giao Lô 01 cho Quản lý B quản lý (`DenLuc` của Quản lý A đã được chốt).
  2. Bất kỳ lúc nào sau đó, Quản lý A đăng nhập vẫn vượt qua kiểm tra `CanAccessLoAsync(User, loId)` vì bản ghi cũ vẫn tồn tại trong bảng `PhanCongs`.
  3. Quản lý A vẫn có thể gọi trực tiếp:
     - `POST /PhieuNghiepVu/Approve/{id}`: Phê duyệt phiếu xuất cám, phiếu cân mẫu của Lô 01!
     - `POST /PhieuNghiepVu/Reject/{id}`: Trả lại phiếu của Lô 01!
     - `POST /NhatKyNgay/ChotNgay/{id}` & `BoChotNgay/{id}`: Chốt ca hoặc mở khóa sổ của Lô 01!
     - `POST /PhanCong/Create`: Gán thêm nhân viên mới vào Lô 01!

#### 2.2.2. Phân tích tác động đến các chức năng liên quan
- **Cần giữ nguyên quyền Đọc (Read-only):** Quản lý cũ **vẫn cần xem** thông tin lô, lịch sử phiếu, sổ phát sinh, nhật ký và báo cáo kỹ thuật của các đợt nuôi trước đó do mình từng phụ trách.
- **Phải chặn quyền Ghi/Duyệt (Write/Approve/Close):** Mọi hành động làm thay đổi dữ liệu đàn (duyệt phiếu, từ chối phiếu, chốt ca, phân công nhân sự) **chỉ được phép** thực hiện khi phân công đang có hiệu lực (`TuLuc <= now && (DenLuc == null || DenLuc > now)`).
- **Nếu sửa sai `CanAccessLoAsync`:** Nếu ta sửa trực tiếp `CanAccessLoAsync` thêm điều kiện thời gian cho Quản lý, Quản lý sẽ bị chặn xem báo cáo lịch sử của các lô cũ (lỗi gián đoạn chức năng xem lại lịch sử).

#### 2.2.3. Đề xuất phương án sửa an toàn
Tách biệt thẩm quyền **ĐỌC (Read)** và thẩm quyền **GHI/DUYỆT (Write/Execute)** trong `LivestockAuthorizationService`:

1. **Bổ sung phương thức mới vào `ILivestockAuthorizationService`:**
   ```csharp
   Task<bool> CanManageLoAsync(ClaimsPrincipal user, long loId);
   ```
2. **Cài đặt logic trong `LivestockAuthorizationService`:**
   ```csharp
   public async Task<bool> CanManageLoAsync(ClaimsPrincipal user, long loId)
   {
       var appUser = await _userManager.GetUserAsync(user);
       if (appUser == null || !appUser.DangHoatDong) return false;

       if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin)) return false;
       if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai)) return true; // Chủ trại toàn quyền

       var now = DateTime.Now;
       if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
       {
           // Quản lý: CHỈ được quyền thao tác/ghi/duyệt trên lô khi phân công ĐANG CÒN HIỆU LỰC
           return await _context.PhanCongs.AnyAsync(p => p.LoId == loId 
               && p.NguoiDungId == appUser.Id 
               && p.TuLuc <= now 
               && (p.DenLuc == null || p.DenLuc > now));
       }

       // Nhân viên: Quyền thao tác cũng bắt buộc phân công đang hiệu lực
       return await _context.PhanCongs.AnyAsync(p => p.LoId == loId 
           && p.NguoiDungId == appUser.Id 
           && p.TuLuc <= now 
           && (p.DenLuc == null || p.DenLuc > now));
   }
   ```
3. **Giữ nguyên `CanAccessLoAsync`** cho các màn hình Xem/Đọc dữ liệu (`Details`, `SoPhatSinh`, `BaoCao`).
4. **Thay thế `CanAccessLoAsync` bằng `CanManageLoAsync`** tại các điểm kiểm tra hành động Ghi:
   - `PhieuNghiepVuController`: `Approve`, `Reject`, `Cancel`, `CreateChamSoc`, `CreateCanMau`, `CreateXuatBan`.
   - `NhatKyNgayController`: `XacNhanKiemTra`, `ChotNgay`, `BoChotNgay`.
   - `PhanCongController`: `Create` (khi gán nhân viên vào lô).

#### 2.2.4. Bộ kiểm thử cần thực hiện (Test Cases)
- **TC-P0-02-A:** Quản lý có phân công đã kết thúc (`DenLuc < DateTime.Now`) truy cập `LoNuoi/Details/{id}`, `SoPhatSinh/Index?loId={id}`, `NhatKyNgay/Index?loId={id}` -> **Kỳ vọng:** Thành công (xem được lịch sử).
- **TC-P0-02-B:** Quản lý có phân công đã kết thúc cố ý gọi `POST /PhieuNghiepVu/Approve/{id}` hoặc `POST /PhieuNghiepVu/Reject/{id}` -> **Kỳ vọng:** Trả về `403 Forbidden`.
- **TC-P0-02-C:** Quản lý có phân công đã kết thúc cố ý gọi `POST /NhatKyNgay/ChotNgay/{id}` hoặc `POST /NhatKyNgay/BoChotNgay/{id}` -> **Kỳ vọng:** Trả về `403 Forbidden`.
- **TC-P0-02-D:** Quản lý có phân công đang hoạt động (`DenLuc == null || DenLuc > DateTime.Now`) -> **Kỳ vọng:** Thực hiện các quyền duyệt và chốt số bình thường.

---

### VẤN ĐỀ P0-03: Sai lệch dữ liệu Sổ phát sinh & sai FCR trong TroLyAIController

#### 2.3.1. Bằng chứng mã nguồn xác thực lỗi
Tại `src/PigFarmAI.Web/Controllers/TroLyAIController.cs`:
1. **Bỏ qua bút toán đảo (`DaoButToan`) ở phạm vi `MOT_LO` (Dòng 87, 92–101):**
   ```csharp
   var entries = await context.SoPhatSinhs.AsNoTracking()
       .Include(s => s.ChiTietNguon)
       .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon) // <-- Đã Include
       .Where(s => s.PhieuCanCu != null && s.PhieuCanCu.LoId == batch.LoId)
       .ToListAsync(ct);

   int moDan = 0, chet = 0, xuat = 0, ton = 0;
   foreach (var s in entries)
   {
       if (s.ChiTietNguon != null) // <-- Chỉ xét ChiTietNguon
       {
           int c = s.ChiTietNguon.SoCon ?? 0;
           if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan) { moDan += c; ton += c; }
           else if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet) { chet += c; ton -= c; }
           else if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan) { xuat += c; ton -= c; }
       }
       // THIẾU HOÀN TOÀN NHÁNH: else if (s.DaoButToan?.ChiTietNguon != null) !
   }
   ```
2. **Bỏ qua bút toán đảo ở phạm vi `TOAN_TRAI` (Dòng 176–205):**
   Thậm chí không `.Include(s => s.DaoButToan)` và chỉ cộng dồn `s.ChiTietNguon?.SoCon`.
3. **Công thức FCR sai nghiêm trọng khi lô đã xuất bán một phần (Dòng 141–142):**
   ```csharp
   decimal baseWeight = trongLuongGiongBinhQuan ?? 20m;
   decimal kgTangTrong = (ton * trongLuongHienTai.Value) - (moDan * baseWeight); // <-- SAI CÔNG THỨC!
   decimal? fcr = (kgTangTrong > 0 && totalCamKg > 0) ? Math.Round(totalCamKg / kgTangTrong, 2) : null;
   ```
   - **Ví dụ cụ thể:** Lô mở 100 con x 20kg = 2,000kg giống. Đã xuất bán 80 con (trọng lượng xuất 110kg = 8,800kg). Hiện còn 20 con trong chuồng (trọng lượng 110kg = 2,200kg). Tổng cám ăn = 25,000kg.
   - `TroLyAIController` tính: `kgTangTrong = (20 * 110) - (100 * 20) = 2,200 - 2,000 = 200 kg`.
   - Kết quả FCR do AI tính: `25,000 / 200 = 125.0` (Sai số gấp ~45 lần so với FCR thực tế ~2.78).
   - Nếu lô đã xuất bán 90 con: `kgTangTrong = (10 * 110) - (100 * 20) = -900 kg` (Âm) -> AI báo FCR = `null` ("Đang tích lũy").
4. **Không giới hạn trần trọng lượng nội suy (Dòng 139):**
   `trongLuongGiongBinhQuan.Value + (soNgayNuoi * 0.7m)` không có `Math.Min(115m, ...)`, và nếu thiếu trọng lượng giống thì gán cứng `100m` ngay từ ngày nuôi đầu tiên.

#### 2.3.2. Phân tích tác động đến các chức năng liên quan
- **Chất lượng tư vấn của Trợ lý AI:** Khi Chủ trại hoặc Quản lý đặt câu hỏi về FCR, tăng trọng hay hao hụt của lô heo, AI nhận ngữ cảnh sai lệch và đưa ra chẩn đoán sai (báo động nhầm FCR quá cao hoặc không tính được FCR).
- **Mâu thuẫn số liệu giữa các màn hình:** Người dùng xem trên Báo cáo (`BaoCao/Index`) thấy FCR = 2.75, nhưng khi chat với AI thì AI lại báo FCR bất thường hoặc đang tích lũy.

#### 2.3.3. Đề xuất phương án sửa an toàn
1. **Đồng bộ thuật toán tính sổ phát sinh (xử lý đầy đủ `DaoButToan`):**
   Đưa logic đọc sổ phát sinh ở cả `MOT_LO` và `TOAN_TRAI` về chuẩn chung giống `HomeController` và `BaoCaoController`:
   - Ghi nhận `kgXuat`: Cộng dồn `s.ChiTietNguon.SoKg` khi xuất bán, và trừ đi nếu là bút toán đảo của xuất bán.
   - Khi `s.DaoButToan?.ChiTietNguon != null`:
     - `MoDan`: trừ `moDan`, trừ `ton`.
     - `Chet`: trừ `chet`, cộng lại `ton`.
     - `XuatDan`: trừ `xuat`, cộng lại `ton`, trừ `kgXuat`.
2. **Sửa công thức tăng trọng chuẩn cho FCR:**
   ```csharp
   decimal baseWeight = trongLuongGiongBinhQuan ?? 20m;
   decimal kgTangTrong = (ton * trongLuongHienTai.Value) + kgXuat - (moDan * baseWeight);
   decimal? fcr = (kgTangTrong > 0 && totalCamKg > 0) ? Math.Round(totalCamKg / kgTangTrong, 2) : null;
   ```
3. **Chuẩn hóa công thức nội suy trọng lượng:**
   ```csharp
   decimal baseWeight = trongLuongGiongBinhQuan ?? 20m;
   decimal? trongLuongHienTai = kgCanMau 
       ?? Math.Round(Math.Min(115m, baseWeight + (soNgayNuoi * 0.70m)), 1);
   ```

#### 2.3.4. Bộ kiểm thử cần thực hiện (Test Cases)
- **TC-P0-03-A:** Lô có bút toán đảo giảm chết (do điều chỉnh hủy phiếu chết sai trước đó) -> **Kỳ vọng:** `BuildSystemContextAsync` tính đúng số tồn đàn và số chết thực tế đã trừ bút toán đảo.
- **TC-P0-03-B:** Lô đã xuất bán một phần (mở 100 con, đã xuất 80 con x 110kg, còn 20 con x 110kg, ăn 25,000kg cám) -> **Kỳ vọng:** AI nhận ngữ cảnh FCR = 2.78 (không bị ra 125.0 hay null).
- **TC-P0-03-C:** Ngữ cảnh `TOAN_TRAI` tính tổng đàn trên toàn bộ các lô có chứa bút toán đảo -> **Kỳ vọng:** Tổng tồn đàn và tỷ lệ sống toàn trại khớp 100% với Dashboard.

---

## 3. Thứ Tự Sửa Lỗi Tối Ưu (Remediation Order)

Thứ tự được sắp xếp theo nguyên tắc: **Phạm vi độc lập, rủi ro thấp xử lý trước -> Thay đổi cấu trúc dịch vụ dùng chung xử lý sau:**

```mermaid
flowchart TD
    Step1["Bước 1: Sửa P0-01 (PhieuNghiepVuController.Reject)<br>• Phạm vi: Cục bộ trong 1 action controller<br>• Rủi ro: Rất thấp (không đổi interface/schema)<br>• Thời gian: ~15 phút"]
    Step2["Bước 2: Sửa P0-03 (TroLyAIController BuildSystemContextAsync)<br>• Phạm vi: Cục bộ trong service xây dựng prompt AI<br>• Rủi ro: Thấp (không đổi DB, chỉ chuẩn hóa công thức)<br>• Thời gian: ~30 phút"]
    Step3["Bước 3: Sửa P0-02 (ILivestockAuthorizationService & CanManageLoAsync)<br>• Phạm vi: Mở rộng interface và cập nhật các controller gọi ghi<br>• Rủi ro: Trung bình (cần kiểm tra chéo các action ghi)<br>• Thời gian: ~45 phút"]
    Step4["Bước 4: Chạy hồi quy toàn bộ test suite PigFarmAI.Checks<br>• Bổ sung 12 test cases mới vào bộ checks<br>• Đảm bảo 100% pass"]

    Step1 --> Step2 --> Step3 --> Step4
```

### Chi tiết các bước:
1. **Bước 1 (Xử lý P0-01):**
   - Chỉnh sửa `PhieuNghiepVuController.Reject`: Thêm kiểm tra chặn `isNhanVien` và phân định loại phiếu.
   - Thử nghiệm ngay với vai trò Nhân viên và Quản lý.
2. **Bước 2 (Xử lý P0-03):**
   - Chỉnh sửa `TroLyAIController.cs`: Bổ sung xử lý `DaoButToan`, tích lũy `kgXuat`, chuẩn hóa công thức `kgTangTrong` và chặn trần trọng lượng nội suy.
   - Kiểm thử đơn vị tính toán FCR với kịch bản lô đã xuất bán 1 phần.
3. **Bước 3 (Xử lý P0-02):**
   - Cập nhật `ILivestockAuthorizationService` và `LivestockAuthorizationService`: Thêm `CanManageLoAsync` kiểm tra hiệu lực thời gian phân công cho Quản lý.
   - Cập nhật các action Ghi/Duyệt trong `PhieuNghiepVuController`, `NhatKyNgayController`, `PhanCongController`.
   - Giữ nguyên `CanAccessLoAsync` cho các action Xem/Đọc.
4. **Bước 4 (Hồi quy & Chứng nhận):**
   - Thêm các kiểm tra tự động cho cả 3 vấn đề vào `tests/PigFarmAI.Checks/Program.cs`.
   - Chạy `dotnet test` / `dotnet run --project tests/PigFarmAI.Checks` để xác nhận toàn bộ lỗi đã được triệt tiêu và không phát sinh lỗi hồi quy (regression).

---

## 4. Cam Kết Tuân Thủ

- Kế hoạch này được lập độc lập nhằm chuẩn bị phương án kỹ thuật đầy đủ trước khi can thiệp.
- **Hiện tại chưa có bất kỳ dòng mã nguồn hay cấu trúc cơ sở dữ liệu nào bị thay đổi.**

