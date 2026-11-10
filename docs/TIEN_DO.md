# BÁO CÁO TIẾN ĐỘ DỰ ÁN PIGFARMAI

## Đề tài: Xây dựng website quản lý trang trại heo tích hợp trợ lý AI với ASP.NET Core MVC và SQL Server
- **Sinh viên thực hiện**: Nguyễn Tấn An (2380600016), Phạm Quang Vinh (2380602562)
- **Giảng viên hướng dẫn**: ThS. Phan Đức Trí
- **Workspace**: `D:\PigFarmAI`
- **Cơ sở dữ liệu**: SQL Server Express `localhost\SQLEXPRESS` - Database `PigFarmAI`
- **Môi trường**: .NET 10.0.402, Entity Framework Core 10.0.14, ASP.NET Core Identity

---

## 1. TỔNG HỢP HIỆN TRẠNG HỆ THỐNG VÀ CÁC MODULE

| STT | Module | Trạng thái | Ghi chú kỹ thuật |
| :---: | :--- | :---: | :--- |
| **0** | **Khởi tạo Framework & Database Connection** | **HOÀN THÀNH** | ASP.NET Core MVC 10.0, EF Core SQL Server, User Secrets connection string, Tool `dotnet-ef` v10.0.14, Endpoint `/Health/Database` hoạt động tốt. Đã vá 0 cảnh báo bảo mật NuGet (Pkcs/SqlClient 6.1.8). |
| **1** | **Bốn vai trò, Chuồng, Lô nuôi & Phân công** | **HOÀN THÀNH** | 4 vai trò Identity (`ADMIN`, `CHUTRAI`, `QUANLY`, `NHANVIEN`). Quản lý chuồng, hồ sơ lô (chưa tăng đàn), phân công nhân sự theo khoảng thời gian `[TuLuc, DenLuc)` và bàn giao công việc nguyên tử trong Transaction. Tách biệt hoàn toàn quyền Admin khỏi dữ liệu chăn nuôi. |
| **2** | **Mở đàn, Nhật ký chăm sóc & Sổ phát sinh số đàn** | **HOÀN THÀNH** | Vòng đời phiếu: Nháp &rarr; Chờ xác nhận &rarr; Chính thức / Trả lại / Hủy. Mở đàn 1 lần duy nhất, kiểm tra sức chứa chuồng; Nhật ký cám cấp (kg), heo chết (con), quan sát lâm sàng; Sổ phát sinh append-only tính số đàn lũy kế theo thời gian thực; Khóa hàng SQL Server `WITH (UPDLOCK, ROWLOCK)` chống tranh chấp đồng thời; Kiểm soát không âm đàn tại mọi mốc; Tích hợp nhật ký kiểm toán `LichSuXuLy` trong cùng Transaction. |
| **3** | **Cân mẫu, Kiểm đếm, Xuất bán chống âm đàn** | *Chờ triển khai* | Kế hoạch tiếp theo: Phiếu Cân mẫu (tính trung bình toàn đợt cân), Phiếu Kiểm đếm (đối chiếu chênh lệch), Phiếu Xuất bán (Transaction locking chống âm đàn). |
| **4** | **Điều chỉnh số liệu, Khóa kỳ, Dashboard & Trợ lý AI** | *Chờ triển khai* | Kế hoạch Tuần 7 - 8: Bút toán đảo, Phiếu thay thế, Khóa kỳ chăn nuôi theo tháng, Báo cáo & Trợ lý AI (Gemini API). Không tự ý mở rộng khi chưa đến lượt. |

---

## 2. CHI TIẾT NGHIỆP VỤ ĐÃ TRIỂN KHAI TRONG MODULE 2

### 2.1. Quản lý Vòng đời Phiếu Nghiệp Vụ (`PhieuNghiepVu`)
- **Trạng thái phiếu**:
  - `NHAP` (Nháp) &rarr; `CHO_XAC_NHAN` (Gửi chờ phê duyệt) &rarr; `CHINH_THUC` (Đã phê duyệt chính thức).
  - Có cơ chế `TRA_LAI` (Trả lại phiếu) để người lập chỉnh sửa và bấm gửi lại (`SendForApproval`).
  - Quy tắc bảo vệ toàn vẹn: **Chỉ được hủy (`HUY`) phiếu chưa chính thức**. Phiếu đã `CHINH_THUC` **tuyệt đối không được sửa hoặc xóa trực tiếp**; nếu sai sót phải xử lý qua quy trình Điều chỉnh số liệu (Bút toán đảo).
- **Cơ chế chống gửi lặp & Kiểm soát tương tranh**:
  - Mỗi phiếu mang một `RequestKey` kiểu Guid duy nhất (`UNIQUE INDEX`).
  - Thuộc tính `RowVersion` (`timestamp` trên SQL Server) kiểm soát Optimistic Concurrency, ngăn ngừa việc 2 người cùng thao tác duyệt đè lên nhau.
  - Phân định trách nhiệm (Separation of Duties): Người lập phiếu không được tự duyệt phiếu của chính mình (ngoại trừ Chủ trang trại). Nhân viên chăm sóc không bao giờ có quyền phê duyệt phiếu.

### 2.2. Nghiệp vụ Mở Đàn (`MO_LO`)
- Quản lý lập phiếu trình Chủ trại duyệt; Chủ trại có thể trực tiếp lập và chọn xác nhận chính thức ngay (`XacNhanNgay = true`).
- Một lô chỉ được mở đàn **một lần duy nhất**. Hệ thống chặn tạo thêm nếu lô đã có phiếu mở đàn.
- Số lượng heo mở đàn bắt buộc phải là số dương ($> 0$) và **không vượt quá sức chứa thiết kế của chuồng** (`SucChuaTaiMo <= Chuong.SucChua`).
- Kiểm tra chuồng tại thời điểm đó không có lô nào khác đang hoạt động mở đàn trùng lặp.
- **Bảo vệ số đàn**: Hồ sơ lô đơn thuần không làm tăng đàn; chỉ khi phiếu `MO_LO` được xác nhận `CHINH_THUC`, nguồn tăng đàn mới được ghi vào `SoPhatSinh`.

### 2.3. Nhật Ký Chăm Sóc Hằng Ngày (`CHAM_SOC`) & Nhật Ký Ngày (`NhatKyNgay`)
- **Ghi nhận thực tế**:
  - Thời điểm phát sinh (`PhatSinhLuc`) là ngày giờ thực tế tại chuồng.
  - Cám đã cấp tính theo `kg` (số thực).
  - Heo chết tính theo `số con nguyên` ($> 0$), bắt buộc ghi nhận nguyên nhân.
  - Quan sát sức khỏe lâm sàng: Ghi nhận biểu hiện bất thường; **hệ thống hiển thị cảnh báo rõ ràng rằng quan sát lâm sàng của người chăm sóc không được coi là chẩn đoán bệnh**.
- **Cấp duyệt linh hoạt**:
  - Nhân viên chăm sóc lập phiếu &rarr; gửi Quản lý phê duyệt.
  - Quản lý / Chủ trại được quyền lập và xác nhận chính thức ngay cho việc chăm sóc thường ngày trong phạm vi phụ trách.
- **Kiểm soát tính đầy đủ & Tránh ngụy tạo dữ liệu**:
  - Bảng `NhatKyNgay` theo dõi 3 cờ: `DaKiemTraCam`, `DaKiemTraChet`, `DaKiemTraQuanSat`.
  - Phân biệt rõ ràng giữa **"Chưa ghi nhận"** (dữ liệu thiếu) và **"Đã kiểm tra nhưng không phát sinh chết"**. Hệ thống không tự động biến dữ liệu thiếu thành 0 con chết / 0 kg cám.
  - Cung cấp thao tác xác nhận nhanh "Đã kiểm tra không phát sinh" để đánh dấu cờ cho ngày mà không ghi sai lệch vào Sổ phát sinh.
  - Quản lý / Chủ trại chỉ được **Chốt ngày** khi cả 3 cờ kiểm tra đều đã hoàn tất.

### 2.4. Sổ Phát Sinh Biến Động Số Đàn (`SoPhatSinh`)
- **Cơ chế Append-only Ledger**:
  - Mở đàn: Ghi tăng ($+$).
  - Heo chết: Ghi giảm ($-$).
  - Cám cấp và quan sát lâm sàng: **Không làm thay đổi số đàn** (không tạo bút toán vào `SoPhatSinh`).
  - **Không lưu trường số dư tĩnh** trong bảng `LoNuoi` để chống nhập đè. Số dư tại mọi thời điểm được tính toán lũy kế theo thời gian thực từ sổ phát sinh.
- **Bảo vệ giao dịch an toàn (Transaction & Concurrency Locking)**:
  - Ghi phiếu, ghi sổ phát sinh và ghi nhật ký kiểm toán (`LichSuXuLy`) diễn ra trong **cùng một Transaction** trên SQL Server.
  - Sử dụng khóa hàng SQL Server: `SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = @loId` để tuần tự hóa các thao tác cập nhật đồng thời trên cùng một lô.
  - **Kiểm tra không âm đàn**: Kiểm tra số dư lũy kế tại thời điểm phát sinh và toàn bộ các mốc thời gian sau đó; nếu làm âm đàn tại bất kỳ mốc nào sẽ lập tức từ chối và Rollback toàn bộ Transaction.
  - **Chống ghi trùng (Idempotency)**: Gửi hoặc xác nhận lại một phiếu đã chính thức sẽ không tạo thêm bút toán trùng lặp.
  - Cấu trúc `ISoPhatSinhService` được thiết kế dùng chung, sẵn sàng mở rộng cho nghiệp vụ Xuất bán và Điều chỉnh số liệu ở giai đoạn tiếp theo.

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ (TEST SUITE MODULE 2)

Kịch bản kiểm thử tự động `test_module2.ps1` đã chạy thực tế trên SQL Server và ứng dụng web tại `http://localhost:5148`, xác nhận 100% các tiêu chí đạt:

```text
==========================================
PIGFARMAI MODULE 2 VERIFICATION TEST SUITE
==========================================

>>> PREPARATION: Setup test barn & batch for Module 2 <<<
Created Barn CH-M2-129 (ID: 7)
Created Batch LO-M2-1639 (ID: 4)
Initial stock of Batch LO-M2-1639 before opening: PASS (0 con - Hồ sơ lô đơn thuần không làm tăng đàn)

>>> TEST 1: MỞ ĐÀN 120 CON & DUYỆT CHÍNH THỨC <<<
Created MO_LO ticket ML-72468 (ID: 4) by QUANLY
MO_LO ticket status before approval: PASS (CHO_XAC_NHAN)
Stock before approval: PASS (Vẫn 0 con khi chưa chính thức)
NHANVIEN attempting to approve MO_LO: PASS (Blocked with 403 Forbidden)
CHUTRAI approves MO_LO ticket: PASS (Approved)
Stock in SoPhatSinh after MO_LO: PASS (Chính xác 120 con)

>>> TEST 2: IDEMPOTENCY (XÁC NHẬN LẠI VẪN 120 CON) <<<
Idempotency check (Re-approval): PASS (Vẫn đúng 120 con, không ghi trùng sổ)

>>> TEST 3: GHI CHẾT 2 CHÍNH THỨC -> CÒN 118 CON <<<
Created Care ticket with 2 deaths: CS-D-31654 (ID: 5)
QUANLY approves care ticket: PASS
Stock after 2 deaths approved: PASS (Chính xác còn 118 con)

>>> TEST 4: GHI CÁM 50KG -> VẪN 118 CON (CÁM KHÔNG ĐỔI SỐ ĐÀN) <<<
QUANLY directly recorded routine 50kg feed ticket: CS-F-42914 (ID: 6)
Stock after 50kg feed: PASS (Vẫn chính xác 118 con - Cám không đổi số đàn)

>>> TEST 5: KIỂM SOÁT PHÂN CÔNG & URL TRỰC TIẾP <<<
ADMIN separation of duties on Module 2: PASS (All 3 screens blocked with AccessDeniedLivestock)
QUANLY accessing unassigned batch URL: PASS (Blocked with 403 Forbidden)

>>> TEST 6: PHÒNG CHỐNG ÂM ĐÀN & TRANSACTION ROLLBACK <<<
Attempt to record 200 dead pigs (when stock is 118): PASS (Rejected with clear validation error)
Stock stability after rejected operation: PASS (Vẫn nguyên vẹn 118 con)

>>> TEST 7: NHẬT KÝ NGÀY (3 CỜ & CHỐT NGÀY) <<<
Daily diary check flags: PASS (Flags updated from care logs)

==========================================
ALL MODULE 2 TESTS COMPLETED SUCCESSFULLY - 100% PASS
==========================================
```

---

## 4. DANH SÁCH MÀN HÌNH VÀ URL SỬ DỤNG (MODULE 2)

| Màn hình | URL | Quyền hạn | Chức năng chính |
| :--- | :--- | :--- | :--- |
| **Danh sách Phiếu nghiệp vụ** | `/PhieuNghiepVu` | `CHUTRAI`, `QUANLY`, `NHANVIEN` | Danh sách phiếu, bộ lọc theo loại phiếu và trạng thái. Nhân viên chỉ xem phiếu của mình hoặc lô phụ trách. |
| **Danh sách Phiếu chờ duyệt** | `/PhieuNghiepVu/PendingApproval` | `CHUTRAI`, `QUANLY` | Màn hình dành riêng cho người duyệt xử lý nhanh các phiếu chờ xác nhận. |
| **Chi tiết Phiếu nghiệp vụ** | `/PhieuNghiepVu/Details/{id}` | Theo quyền trên lô | Xem thông tin phiếu, danh sách chi tiết, nhật ký kiểm toán (Audit Trail), nút Phê duyệt / Trả lại / Hủy phiếu. |
| **Lập Phiếu Mở đàn** | `/PhieuNghiepVu/CreateMoLo` | `CHUTRAI`, `QUANLY` | Mở đàn gắn với lô, kiểm tra sức chứa chuồng, tùy chọn duyệt ngay của Chủ trại. |
| **Ghi Nhật ký Chăm sóc** | `/PhieuNghiepVu/CreateChamSoc` | `CHUTRAI`, `QUANLY`, `NHANVIEN` | Ghi nhận cám cấp (kg), heo chết (con), quan sát lâm sàng, tùy chọn duyệt ngay cho Quản lý / Chủ trại. |
| **Bảng Theo dõi Nhật ký ngày** | `/NhatKyNgay` | `CHUTRAI`, `QUANLY`, `NHANVIEN` | Kiểm tra 3 cờ (Cám, Chết, Quan sát), xác nhận kiểm tra không phát sinh, chốt ngày / mở chốt ngày. |
| **Sổ Phát Sinh số đàn** | `/SoPhatSinh` | `CHUTRAI`, `QUANLY`, `NHANVIEN` | Hiển thị thẻ số đàn hiện có theo sổ, chi tiết từng bút toán biến động, căn cứ ghi sổ và số lũy kế. |

---

## 5. HƯỚNG DẪN THAO TÁC DEMO TỪNG BƯỚC

Để kiểm tra và giải trình đầy đủ luồng nghiệp vụ Module 2:

### Bước 1: Mở đàn cho lô nuôi mới
1. Đăng nhập tài khoản Quản lý: `quanly@pigfarm.vn`.
2. Mở menu **Phiếu nghiệp vụ** &rarr; bấm **+ Mở Đàn Mới** (`/PhieuNghiepVu/CreateMoLo`).
3. Chọn một lô đang nuôi (ví dụ: `LO-M2-...`), nhập số lượng: `120` con, nhập ghi chú &rarr; bấm **Gửi Phiếu Chờ Duyệt**.
4. Phiếu được tạo với trạng thái `CHO_XAC_NHAN`. Truy cập **Sổ phát sinh** (`/SoPhatSinh`) để thấy: **Số đàn vẫn bằng 0** (chưa duyệt chưa tăng đàn).
5. Đăng xuất và đăng nhập tài khoản Chủ trại: `chutrai@pigfarm.vn`.
6. Mở chi tiết phiếu vừa lập &rarr; bấm nút **Phê Duyệt Chính Thức**.
7. Phiếu chuyển thành `CHINH_THUC`. Mở **Sổ phát sinh**: Số đàn nhảy lên đúng **120 con** với 1 bút toán `MO_DAN` (+120).

### Bước 2: Thử nghiệm tính Idempotent (Xác nhận lại)
1. Trên trang chi tiết phiếu mở đàn vừa duyệt, thử gửi yêu cầu phê duyệt lần nữa.
2. Hệ thống phát hiện phiếu đã chính thức, giữ nguyên trạng thái và **số đàn vẫn chính xác là 120 con**, không bị cộng dồn thành 240.

### Bước 3: Ghi nhận heo chết (Giảm đàn)
1. Đăng nhập tài khoản Nhân viên: `nhanvien@pigfarm.vn`.
2. Bấm **+ Ghi Nhật Ký Chăm Sóc** (`/PhieuNghiepVu/CreateChamSoc`).
3. Chọn lô nuôi, nhập mục **Heo chết**: `2` con, nhập lý do: "Tiêu chảy cấp", để trống cám &rarr; bấm **Gửi Phiếu Cho Quản Lý**.
4. Thử đăng nhập lại bằng nhân viên và cố bấm duyệt: Hệ thống chặn hoàn toàn với lỗi `403 Forbidden` (Nhân viên không được tự duyệt).
5. Đăng nhập tài khoản Quản lý: `quanly@pigfarm.vn` &rarr; vào xem chi tiết phiếu &rarr; bấm **Phê Duyệt Chính Thức**.
6. Mở **Sổ phát sinh**: Số đàn giảm từ 120 xuống còn đúng **118 con** với bút toán `CHET` (-2).

### Bước 4: Ghi nhận cám cấp (Không đổi số đàn)
1. Quản lý vào **+ Ghi Nhật Ký Chăm Sóc**.
2. Nhập **Lượng cám đã cấp**: `50` kg, tích chọn "Đã kiểm tra chuồng, không phát sinh heo chết", tích chọn **"Xác nhận chính thức ngay"** &rarr; bấm Lưu.
3. Phiếu chuyển thẳng thành `CHINH_THUC`.
4. Mở **Sổ phát sinh**: Số đàn **vẫn giữ nguyên 118 con** (cám cấp không tạo bút toán thay đổi số đàn, chỉ lưu trong chi tiết ghi nhận).

### Bước 5: Kiểm tra Nhật ký ngày và Chốt ngày
1. Mở menu **Nhật ký ngày** (`/NhatKyNgay`).
2. Quan sát ngày hôm nay đã có: Cờ Cám (&check; Đã kiểm tra) và Cờ Chết (&check; Đã kiểm tra).
3. Tại cột Cờ Quan Sát, bấm nút **Bình thường** để xác nhận kiểm tra lâm sàng đàn heo không có dấu hiệu bệnh.
4. Khi cả 3 cờ đều chuyển sang màu xanh, nút **Chốt Ngày** sẽ sáng lên.
5. Quản lý bấm **Chốt Ngày** &rarr; ngày chuyển sang trạng thái "Đã chốt ngày" kèm tên người chốt và thời điểm chốt.
