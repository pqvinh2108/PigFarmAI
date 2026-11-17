# BÁO CÁO KIỂM TOÁN CHẤT LƯỢNG (QA) & TỐI ƯU NGHIỆP VỤ (BA) HỆ THỐNG PIGFARMAI
## Phân tích Lỗi Hiện Hữu, Chuẩn Hóa Số Liệu, Ma Trận Phân Quyền & Tối Ưu Tiện Ích Vận Hành Trang Trại Thực Tế

> [!IMPORTANT]
> **Góc độ thực hiện**: Business Analyst (BA) & Quality Assurance (QA) chuyên sâu mô hình chăn nuôi heo thịt công nghiệp.
> **Phạm vi**: Đọc và phân tích trực tiếp codebase hiện hành (`src/PigFarmAI.Web`) — **Không chỉnh sửa bất kỳ dòng mã nguồn hay cơ sở dữ liệu nào**.
> **Mục tiêu**: Chỉ rõ toàn bộ lỗi logic/số liệu đang tồn tại, thiết lập công thức chuẩn hóa số liệu tuyệt đối chính xác, tái thiết kế ma trận phân quyền 4 mắt (Segregation of Duties), và đề xuất các cải tiến chức năng giúp thao tác tại chuồng trại nhanh gọn, tiện ích nhất.

---

## PHẦN I: KIỂM TOÁN LỖI HIỆN HỮU & RỦI RO SAI LỆCH SỐ LIỆU (QA DEFECT AUDIT)

Qua kiểm tra trực tiếp mã nguồn hiện tại của `PigFarmAI.Web`, các lỗ hổng và sai lệch số liệu được chia làm 3 nhóm trọng yếu:

### 1. Nhóm Lỗi Sai Lệch Số Liệu & Nghiệp Vụ (Data Integrity Defects)

| Mã | Vị trí mã nguồn | Hiện tượng & Nguyên nhân gốc | Tác động thực tế tại trang trại |
| :--- | :--- | :--- | :--- |
| **DATA-01** | [HomeController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L469-L470) | **Tính sai "Tỷ lệ sống trung bình" trên Dashboard**: Code hiện tại viết:<br>`TyLeSongTrungBinh = Math.Round(100d * model.TongSoHeoHienTai / initialTotal, 1)`<br>Công thức này lấy **Số con tồn hiện tại** chia cho **Số con mở đàn ban đầu**, tức là đã tính nhầm cả số heo **đã xuất bán (`XUAT_DAN`)** thành heo chết! | Khi trang trại bán tỉa 60/100 con, Dashboard báo **Tỷ lệ sống tụt xuống 40%**, khiến Chủ trại hoảng loạn tưởng đàn chết hàng loạt dù thực tế không chết con nào. |
| **DATA-02** | [HomeController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/HomeController.cs#L313-L325), [LoNuoiController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI/src/PigFarmAI.Web/Controllers/LoNuoiController.cs), `BaoCaoController.cs`, `TroLyAIController.cs` | **Bất nhất 4 bộ công thức giữa 4 màn hình**:<br>1. **Mốc 4 giai đoạn**: `Home/Index.cshtml` chia `<=20`, `21–60`, `61–100`, `>100` ngày; còn `LoNuoiController` chia `1–30`, `31–75`, `76–120`, `>120` ngày.<br>2. **Trần nội suy trọng lượng**: `HomeController` và `TroLyAIController` chặn trần `115m` kg; `BaoCaoController` chặn `120m` kg; `LoNuoiController` không nội suy nếu chưa cân.<br>3. **Mốc nhắc cân mẫu**: Lệch khoảng ngày giữa `HomeController` (`42–48`, `57–63`, `87–93`, `107–113`) và `LoNuoiController` (`40–50`, `58–65`, `88–95`, `105–115`). | Cùng một lô heo trong cùng một ngày, Chủ trại xem Dashboard thấy đang ở **Giai đoạn 2**, vào Chi tiết lô lại thấy **Giai đoạn 1**, xem Báo cáo thấy trọng lượng ước tính khác với Trợ lý AI $\rightarrow$ Mất hoàn toàn niềm tin vào số liệu phần mềm. |
| **DATA-03** | [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs) & [SoPhatSinhService.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Services/SoPhatSinhService.cs) | **Đứt gãy quy trình Phiếu Điều Chỉnh (`DIEU_CHINH`)**: Hệ thống khóa cứng không cho hủy phiếu đã `CHINH_THUC` và báo *"Phải lập yêu cầu Điều chỉnh số liệu"*. Tuy nhiên, hệ thống chưa có màn hình `CreateDieuChinh` và `PostApprovedPhieuAsync` chưa có luồng tự sinh bút toán đảo `DaoButToanId`. | Khi nhân viên hoặc quản lý gõ nhầm `500 kg` cám thành `5000 kg` hoặc nhầm số con xuất bán và đã lỡ bấm duyệt $\rightarrow$ **Hệ thống bế tắc hoàn toàn**, không thể sửa sai số liệu qua giao diện, phải can thiệp tay vào SQL Server. |
| **DATA-04** | `PhieuNghiepVuController.CreateCanMau` | **Thiếu kiểm soát tính đại diện của mẫu cân**: Cho phép lập và duyệt phiếu cân mẫu với bất kỳ số lượng con nào (kể cả cân 1–2 con trên đàn 500 con). | Công nhân bắt 2 con to nhất đem cân $\rightarrow$ Trọng lượng bình quân toàn đàn bị đội lên ảo $\rightarrow$ Sai lệch toàn bộ chỉ số tăng trọng ADG, hệ số FCR và dự báo ngày xuất chuồng. |
| **DATA-05** | `PhieuNghiepVuController.CreateChamSoc` | **Cấp cám tự do không liên kết heo chết & định mức**: Nhân viên nhập `SoKgCam` tùy ý, không có trần định mức theo tuần tuổi và không tự động cắt giảm lượng cám khi vừa ghi nhận `SoConChet > 0`. | Gây 2 rủi ro: (1) Dễ gian lận khai khống cám; (2) Heo chết buổi sáng nhưng buổi chiều vẫn đổ nguyên cám $\rightarrow$ Cám thiu trong máng gây tiêu chảy hàng loạt cho đàn còn lại. |

---

### 2. Nhóm Lỗi Phân Quyền, Kiểm Soát Chéo & Bảo Mật (RBAC & SoD Defects)

| Mã | Vị trí mã nguồn | Hiện tượng & Nguyên nhân gốc | Tác động thực tế tại trang trại |
| :--- | :--- | :--- | :--- |
| **AUTH-01** | [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L619), [Approve](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L1033-L1040), [Details.cshtml](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Views/PhieuNghiepVu/Details.cshtml#L11-L22) | **Quản lý (`QUANLY`) tự lập phiếu và tự phê duyệt chính thức**:<br>- Tại `CreateChamSoc` dòng 619 và `CreateCanMau`: `QUANLY` có nút "Duyệt chính thức ngay".<br>- Tại `Approve`: chỉ kiểm tra `isQuanLy \|\| isChuTrai`, không kiểm tra `phieu.NguoiLapId != user.Id`. | **Vi phạm nguyên tắc 4 mắt (Four-Eyes Principle)**: Quản lý vừa là người kê khai xuất cám/heo chết vừa là người đóng dấu hợp thức hóa $\rightarrow$ Chủ trang trại mất hoàn toàn quyền kiểm soát chéo. |
| **AUTH-02** | [PhieuNghiepVuController.cs](file:///c:/Users/nguye/PigFarmAI/src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs#L1004-L1008) | **Cho phép duyệt thẳng từ trạng thái Nháp (`NHAP`)**: Code chỉ chặn nếu `TrangThai == NHAP && NguoiLapId != user.Id`. Nếu người lập là Quản lý (hoặc Chủ trại) tự vào phiếu Nháp của mình bấm Duyệt, hệ thống cho phép nhảy cóc từ `NHAP` $\rightarrow$ `CHINH_THUC` bỏ qua trạng thái `CHO_XAC_NHAN`. | Làm sai lệch vòng đời trạng thái chuẩn của chứng từ và bỏ qua bước kiểm tra, thông báo chờ duyệt trên hệ thống. |
| **AUTH-03** | `OtpService.cs`, `AdminController.CreateUser` | **Lỗ hổng xác thực & Tạo tài khoản**:<br>- `OtpService` chưa giới hạn số lần nhập sai OTP (rủi ro brute-force mã 6 số).<br>- Tài khoản do Admin tạo nếu nhập `Username` khác `Email` có thể gặp trục trặc khi đăng nhập bằng form Identity mặc định dùng Email. | Rủi ro bảo mật tài khoản Chủ trại/Quản lý; gây gián đoạn đăng nhập khi cấp tài khoản mới cho công nhân chuồng. |

---

### 3. Nhóm Lỗi Vận Hành Thực Địa & Cảnh Báo Dịch Tễ (Operational & QA Gaps)

1. **Thiếu cảnh báo "Đột biến tử vong trong ngày" (Spike Mortality Alert)**: Hiện hệ thống chỉ cảnh báo khi tỷ lệ chết **lũy kế** vượt `3%` (`tyLeHaoHut > 3.0m`). Thực tế nếu một đàn 200 con bình thường chưa chết con nào, hôm nay đột ngột chết 4 con trong 1 ca ($2\%$ trong 24h), đây là dấu hiệu dịch tả cấp tính (ASF/PRRS) cực kỳ nguy hiểm nhưng hệ thống vẫn báo "An toàn" vì lũy kế $< 3\%$.
2. **Thiếu kiểm tra thời gian trống chuồng an toàn sinh học (All-in All-out)**: Khi kết thúc lô cũ, hệ thống cho phép mở lô mới ngay trong ngày mà không cảnh báo thời gian tối thiểu khử trùng, để trống chuồng ($7 - 14$ ngày).
3. **Rủi ro lỗi SQL Constraint `CK_PhanCong_ThoiGian` & Concurrency**: Khi tự động đóng phân công nhân sự cũ lúc có phân công tương lai, hoặc nhiều ca cùng tạo `NhatKyNgay` đồng thời dễ phát sinh lỗi trùng khóa `IX_NhatKyNgays_LoId_Ngay`.

---

## PHẦN II: LÀM SAO ĐỂ ĐÚNG SỐ LIỆU? (KIẾN TRÚC CHUẨN HÓA SỐ LIỆU)

Để toàn bộ số liệu trên Dashboard, Chi tiết lô, Báo cáo và Trợ lý AI **khớp nhau 100%** và phản ánh trung thực tình hình trang trại, hệ thống bắt buộc phải tuân thủ **5 nguyên tắc vàng** sau:

### 1. Hợp nhất toàn bộ công thức vào 1 Service duy nhất (`ILivestockMetricService`)
Tuyệt đối không để mỗi Controller viết một công thức riêng. Toàn hệ thống chỉ gọi duy nhất một nguồn tính toán chuẩn:

| Chỉ số | Công thức chuẩn thực tế | Giải thích nghiệp vụ |
| :--- | :--- | :--- |
| **Số tồn đàn hiện tại** | $\text{Tồn} = \sum \text{Mở đàn} - \sum \text{Chết} - \sum \text{Xuất bán} \pm \sum \text{Điều chỉnh}$ | Chỉ tính trên các bút toán trong `SoPhatSinhs` (bao gồm cả `DaoButToan`). |
| **Tỷ lệ sống (%)** | $\text{Tỷ lệ sống} = \frac{\text{Tổng mở đàn} - \text{Tổng chết}}{\text{Tổng mở đàn}} \times 100\%$ | Phản ánh đúng tỷ lệ sống sót sinh học của đàn. **Heo xuất bán là thành phẩm thu hồi vốn, KHÔNG phải heo chết.** |
| **Tỷ lệ hao hụt (%)** | $\text{Hao hụt} = \frac{\text{Tổng chết}}{\text{Tổng mở đàn}} \times 100\%$ | Là phần bù của tỷ lệ sống ($\text{Sống} + \text{Hao hụt} = 100\%$). |
| **Tổng tăng trọng (kg)** | $\Delta W = (\text{Tồn} \times \overline{W}_{\text{hiện tại}}) + \sum \text{Kg đã xuất} - (\text{Mở đàn} \times \overline{W}_{\text{giống}})$ | Phải cộng $\sum \text{Kg đã xuất}$ để khi bán tỉa giữa kỳ thì FCR không bị âm hoặc nhảy vọt vô lý. |
| **FCR chuẩn** | $FCR = \frac{\text{Tổng kg cám thực cấp (Chính thức)}}{\Delta W}$ | Chỉ tính khi $\Delta W > 0$. Tách bạch giữa **FCR Thực tế** (dựa trên lần cân mẫu gần nhất) và **FCR Ước tính** (dựa trên nội suy). |
| **ADG (g/con/ngày)** | $ADG = \frac{\overline{W}_{\text{cân sau}} - \overline{W}_{\text{cân trước}}}{\text{Số ngày giữa 2 lần cân}} \times 1000$ | Đánh giá chính xác tốc độ lớn theo từng giai đoạn (choai vs vỗ béo) thay vì nội suy tuyến tính $0.7\text{ kg/ngày}$ cứng nhắc. |

### 2. Thống nhất 1 bộ Mốc 4 Giai Đoạn & Mốc Cân Mẫu duy nhất
Đưa về hằng số dùng chung trong `AppConstants.cs`:
- **GĐ 1 (Úm & Tập ăn)**: $1 - 30$ ngày nuôi $\rightarrow$ Cân mẫu mốc **ngày 30** ($\pm 3$ ngày).
- **GĐ 2 (Tăng trưởng / Choai)**: $31 - 70$ ngày nuôi $\rightarrow$ Cân mẫu mốc **ngày 60** ($\pm 3$ ngày).
- **GĐ 3 (Vỗ béo)**: $71 - 110$ ngày nuôi $\rightarrow$ Cân mẫu mốc **ngày 90** ($\pm 3$ ngày).
- **GĐ 4 (Chờ xuất chuồng)**: $> 110$ ngày nuôi $\rightarrow$ Cân mẫu chốt xuất mốc **ngày 110–115**.

### 3. Khép kín vòng đời sai sót bằng Phiếu Điều Chỉnh (`DIEU_CHINH`)
- **Nguyên tắc kế toán kho/đàn**: Phiếu đã `CHINH_THUC` là chứng từ gốc, tuyệt đối không cho sửa trực tiếp hay xóa.
- **Cách làm đúng**: Xây dựng màn hình `CreateDieuChinh`:
  1. Người dùng chọn phiếu gốc bị nhập sai $\rightarrow$ Nhập số liệu đúng thực tế và lý do sai sót (kèm ảnh chụp chứng từ/phiếu cân).
  2. Gửi **Chủ trang trại** phê duyệt.
  3. Khi duyệt, `SoPhatSinhService` tự động tạo 1 bút toán đảo (`DaoButToanId` trỏ về bút toán sai) để triệt tiêu số sai về `0`, đồng thời ghi 1 bút toán mới mang số đúng. Toàn bộ lịch sử vết kiểm toán (Audit Trail) được giữ nguyên vẹn 100%.

### 4. Chuẩn hóa dữ liệu Cám bằng Mô hình "Hạn mức + Tự động cắt giảm"
- **Chủ trại** thiết lập bảng định mức ăn chuẩn theo tuần tuổi (VD: Tuần 5 ăn $1.1\text{ kg/con/ngày}$, Tuần 10 ăn $2.2\text{ kg/con/ngày}$) và hạn mức cám tháng của lô.
- **Hệ thống** tự động nhân với số con đang sống thực tế trong ngày để ra **Khẩu phần gợi ý**.
- Khi ghi nhận **Heo chết**, hệ thống tự động trừ phần cám của số heo chết ra khỏi khẩu phần bữa kế tiếp, đảm bảo số cám trên sổ luôn khớp với nhu cầu sinh lý thực tế của đàn.

---

## PHẦN III: TÁI THIẾT KẾ PHÂN QUYỀN & TỐI ƯU CHỨC NĂNG TIỆN ÍCH NHẤT

### 1. Ma Trận Phân Quyền Chuẩn Hóa (RBAC + Kiểm Soát Chéo 4 Mắt)

Nguyên tắc thiết kế phân quyền tối ưu: **Tách bạch Người Thực Thi — Người Kiểm Tra — Người Sở Hữu Tài Sản**.

| Chức năng / Nghiệp vụ | Nhân viên (`NHANVIEN`) | Quản lý (`QUANLY`) | Chủ trại (`CHUTRAI`) | Admin (`ADMIN`) | Ghi chú kiểm soát chéo |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **Quản lý Tài khoản / Cấu hình AI** | ❌ | ❌ | ❌ | ✅ | Tách biệt hoàn toàn khỏi dữ liệu chăn nuôi. |
| **Tạo Lô / Chuồng / Cấp Hạn mức cám** | ❌ | Đề xuất | ✅ Toàn quyền | ❌ | Chỉ Chủ trại quyết định đầu tư & quota cám. |
| **Lập Phiếu Mở Lô (`MO_LO`) & Xuất Bán (`XUAT_BAN`)** | ❌ | ✅ Lập hộ | ✅ Lập & **Duyệt** | ❌ | Liên quan dòng tiền: Bắt buộc Chủ trại duyệt. |
| **Lập Phiếu Ca Trực (`CHAM_SOC`) & Cân Mẫu (`CAN_MAU`)** | ✅ Lập | ✅ Lập (thay ca) | ✅ Lập | ❌ | Ai trực tiếp làm ở chuồng người đó lập. |
| **Lưu Bản Nháp (`NHAP`) & Sửa phiếu bị Trả lại** | ✅ Phiếu mình | ✅ Phiếu mình | ✅ Phiếu mình | ❌ | Hỗ trợ ghi dở dang trong chuồng không mất dữ liệu. |
| **Phê Duyệt Phiếu Ca Trực / Cân Mẫu** | ❌ | ✅ **CHỈ duyệt phiếu của Nhân viên** | ✅ **Duyệt phiếu Quản lý & mọi phiếu** | ❌ | **CẤM Quản lý tự duyệt phiếu của mình.** Chủ trại là cấp cao nhất được tự xác nhận. |
| **Trả lại phiếu (`TRA_LAI`)** | ❌ | ✅ Phiếu Nhân viên | ✅ Mọi phiếu | ❌ | Bắt buộc nhập lý do trả lại để nhân viên biết sửa. |
| **Lập Phiếu Điều Chỉnh (`DIEU_CHINH`)** | ❌ | ✅ Lập yêu cầu | ✅ Lập & **Duyệt** | ❌ | Chủ trại duyệt để sinh bút toán đảo `DaoButToan`. |
| **Chốt / Mở Chốt Nhật Ký Ngày** | ❌ | ✅ Thực hiện | ✅ Giám sát | ❌ | Mở lại chốt ngày đã khóa bắt buộc ghi lý do. |

---

### 2. Tối Ưu Chức Năng & Trải Nghiệm Thực Địa (UX Optimization) Cho Từng Vai Trò

Để hệ thống không bị nhân viên chuồng trại né tránh vì "rườm rà, khó bấm", dưới đây là các cải tiến UX thực chiến nhất:

#### A. Dành cho Nhân Viên Chăm Sóc (Ưu tiên: Thao tác 1 tay trên điện thoại, dưới 15 giây/phiếu)
1. **Nút "Điền nhanh theo Định mức Hôm nay" (1-Tap Smart Fill)**:
   - Thực tế 85% số ngày nuôi là bình thường (không có heo chết, ăn đúng định mức).
   - Hiện tại công nhân phải tự gõ từng ô: mã phiếu, ngày giờ, số kg cám, tích chọn không chết, tích chọn không bệnh.
   - **Tối ưu**: Khi mở form `CreateChamSoc`, hệ thống tự động điền sẵn số kg cám gợi ý theo định mức tuần tuổi $\times$ số con sống hiện tại, mặc định trạng thái *"Không phát sinh bất thường"*. Nếu ca trực ổn định, công nhân chỉ cần kiểm tra lại số kg trên màn hình và bấm **1 nút "Xác nhận & Gửi duyệt"** là xong trong **5 giây**.
2. **Chọn nhanh Triệu chứng Lâm sàng bằng Nút thẻ (Tag Chips)**:
   - Thay vì bắt công nhân gõ bàn phím điện thoại dễ sai chính tả (*"ho khe", "tieu chay"*), hãy cung cấp sẵn các nút bấm chạm nhanh: `[Ho khan]` `[Thở dốc]` `[Tiêu chảy]` `[Bỏ ăn]` `[Sốt đỏ da]` `[Đi khập khiễng]`. Khi chạm vào thẻ nào, hệ thống tự điền chuẩn hóa vào mô tả $\rightarrow$ Giúp AI tổng hợp dịch tễ chính xác tuyệt đối.
3. **Khu vực "Phiếu Nháp Cần Hoàn Thành" cố định trên đầu Mobile Dashboard**:
   - Đưa thẳng danh sách bản nháp và phiếu bị trả lại lên **thẻ đầu tiên** ngay khi nhân viên đăng nhập, có nút to `"Tiếp tục nhập"` và `"Gửi duyệt ngay"`, giúp công nhân không bao giờ bị lạc mất phiếu nháp.

#### B. Dành cho Quản Lý Trại (Ưu tiên: Đối chiếu nhanh, Duyệt theo lô, Chốt sổ cuối ngày)
1. **Tính năng "Duyệt nhanh hàng loạt" (Batch Approve cho phiếu chuẩn)**:
   - Nếu trại có 20 chuồng, mỗi ngày có 20–40 phiếu chăm sóc. Bấm vào từng phiếu để xem rồi bấm duyệt cực kỳ mất thời gian.
   - **Tối ưu**: Trên danh sách chờ duyệt, đánh dấu **Nhãn Xanh (`Hợp lệ chuẩn`)** cho các phiếu nằm trong $\pm 5\%$ định mức cám và không có heo chết. Quản lý có thể chọn nhiều phiếu Xanh và bấm **"Duyệt nhanh các phiếu đã chọn"**. Ngược lại, các phiếu có heo chết hoặc cám lệch $> 10\%$ sẽ gắn **Nhãn Đỏ/Vàng (`Cần kiểm tra kỹ`)** và bắt buộc mở chi tiết đối chiếu ảnh/máng cám mới được duyệt.
2. **Màn hình "Chốt Ca Cuối Ngày" dạng Bảng Trạng Thái Chuồng (Checklist Matrix)**:
   - Hiển thị 1 bảng duy nhất tất cả chuồng được phân công với 3 cột đèn tín hiệu: `[Đã cấp cám]` - `[Đã kiểm tra chết]` - `[Đã gửi duyệt]`. Quản lý nhìn lướt qua 3 giây biết ngay chuồng nào chưa nộp phiếu để gọi điện nhắc nhân viên trước khi bấm "Chốt toàn bộ các chuồng đủ điều kiện".
3. **Gửi phiếu của mình lên Chủ trại mượt mà**:
   - Khi Quản lý lập phiếu thay ca hoặc cân mẫu, nút bấm trên form hiển thị rõ ràng: **`Gửi Chủ Trại Phê Duyệt`** (thay vì nút "Duyệt chính thức ngay"), đi kèm thông báo chuông tức thời sang tài khoản Chủ trại.

#### C. Dành cho Chủ Trang Trại (Ưu tiên: Giám sát từ xa, Chống thất thoát, Quyết định nhanh)
1. **Bản đồ Nhiệt Sức Khỏe Chuồng Trại (Farm Health Heatmap)**:
   - Thay vì đọc bảng chữ dài, Dashboard Chủ trại hiển thị các ô chuồng theo màu sắc trực quan:
     - 🟢 **Xanh**: Tăng trọng tốt, cám khớp định mức, tỷ lệ chết $< 2\%$.
     - 🟡 **Vàng**: Chưa chốt ca hôm qua, cám lệch định mức $> 10\%$, hoặc sắp đến hạn cân mẫu/xuất bán.
     - 🔴 **Đỏ**: Có heo chết đột biến trong 24h ($> 1.5\%$), hoặc tỷ lệ chết lũy kế $> 3\%$.
2. **Hộp Thư Phê Duyệt Cấp Cao (Executive Approval Queue)**:
   - Tập trung 4 loại phiếu quan trọng nhất của Chủ trại vào 1 widget ưu tiên: (1) Xuất bán, (2) Mở lô, (3) Phiếu Điều chỉnh số liệu, và (4) Phiếu do Quản lý tự lập. Mỗi dòng hiển thị tóm tắt trực diện con số tác động (VD: *Xuất 50 con - 5,800 kg - Đạt 116 kg/con*) để Chủ trại duyệt từ xa qua điện thoại chỉ với 1 chạm.
3. **Báo cáo Đối Soát Cám Tuần & Biên Bản Quyết Toán Lô**:
   - Cuối tuần tự động xuất tóm tắt: *Lô A1 tuần qua ăn thực tế $1,420\text{ kg}$ so với định mức chuẩn $1,350\text{ kg}$ (Dư $+5.2\%$), FCR lũy kế hiện tại $2.35$*.
   - Khi đóng lô, cung cấp nút **Xuất Biên Bản Nghiệm Thu Chu Kỳ** (PDF/Excel) chốt toàn bộ chi phí cám, giống, tỷ lệ sống và hiệu suất FCR để làm căn cứ thưởng/phạt KPI cho Quản lý và Nhân viên.

---

## PHẦN IV: BẢNG TỔNG HỢP LỘ TRÌNH HÀNH ĐỘNG ĐỀ XUẤT

| Giai đoạn | Hạng mục ưu tiên | Mục tiêu đạt được | Mức độ tác động |
| :---: | :--- | :--- | :---: |
| **Bước 1**<br>*(Làm ngay - P0)* | 1. Fix công thức `TyLeSongTrungBinh` trên `HomeController`.<br>2. Chặn `QUANLY` tự duyệt & bỏ nút "Duyệt ngay" khi Quản lý lập phiếu.<br>3. Chặn duyệt thẳng từ trạng thái `NHAP`.<br>4. Tạo `ILivestockMetricService` đồng nhất 4 giai đoạn, mốc cân mẫu, FCR, ADG toàn hệ thống. | **Đúng 100% số liệu** trên mọi màn hình & **Bịt kín lỗ hổng kiểm soát chéo 4 mắt**. | 🔴 Rất Cao |
| **Bước 2**<br>*(Ngắn hạn - P1)* | 1. Hoàn thiện màn hình & logic **Phiếu Điều Chỉnh (`DIEU_CHINH`)** sinh bút toán đảo.<br>2. Bổ sung cảnh báo **Chết đột biến 24h (Spike Mortality)** và ràng buộc mẫu cân tối thiểu $10\%$.<br>3. Bổ sung **Tag chọn nhanh triệu chứng** & **Smart Fill định mức** cho Nhân viên. | **Không bế tắc khi nhập sai**, phát hiện sớm ổ dịch và **giảm 70% thời gian bấm máy** của công nhân. | 🟠 Cao |
| **Bước 3**<br>*(Trung hạn - P2)* | 1. Triển khai mô hình **Chủ trại cấp hạn mức cám tháng + Hệ thống tự chia ngày & trừ cám heo chết**.<br>2. Tính năng **Duyệt nhanh hàng loạt** cho Quản lý & **Báo cáo đối soát cám tuần / Quyết toán lô** cho Chủ trại. | **Kiểm soát chặt 70% chi phí thức ăn**, biến phần mềm thành công cụ quản trị tài sản thực thụ. | 🟢 Chiến lược |
