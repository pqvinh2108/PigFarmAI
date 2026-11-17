# BÁO CÁO PHÂN TÍCH QUY TRÌNH NGHIỆP VỤ & PHẢN BIỆN HỆ THỐNG CHĂN NUÔI THỰC TẾ
## (SYSTEM BUSINESS PROCESS FEEDBACK & GAP AUDIT REPORT)

> [!IMPORTANT]
> **Chế độ kiểm toán**: Phân tích thuần túy (Read-only Analysis & Feedback Audit) — **Không chỉnh sửa bất kỳ dòng mã nguồn ứng dụng hay cơ sở dữ liệu nào**.
> **Đối tượng đối chiếu**: Codebase `src/PigFarmAI.Web`, tài liệu [DAC_TA_HE_THONG.md](file:///c:/Users/nguye/PigFarmAI/docs/DAC_TA_HE_THONG.md), và Quy chuẩn vận hành trang trại chăn nuôi heo thịt công nghiệp thực tế tại Việt Nam (CP, Japfa, GreenFeed, Dabaco và các trang trại thương phẩm quy mô vừa và lớn).

---

## 1. TỔNG QUAN BỐI CẢNH & ĐẶC THÙ CHĂN NUÔI THỰC TẾ

Chăn nuôi heo thịt thương phẩm công nghiệp là một ngành kinh doanh có biên lợi nhuận phụ thuộc cực kỳ lớn vào kiểm soát chi phí và an toàn dịch tễ:
- **Cơ cấu chi phí**: Thức ăn chăn nuôi (cám) chiếm **65% – 75%** tổng chi phí nuôi một lứa heo; con giống chiếm **15% – 20%**; thuốc thú y & vắc-xin chiếm **3% – 5%**; điện nước, nhân công và hao mòn chuồng trại chiếm **7% – 10%**.
- **Chỉ số sinh tử**: 
  - **FCR (Feed Conversion Ratio)**: Hệ số chuyển hóa thức ăn (ví dụ $FCR = 2.4$ nghĩa là cần $2.4\text{ kg}$ cám để tạo ra $1\text{ kg}$ heo hơi). Chỉ cần thất thoát hoặc lãng phí cám khiến FCR tăng từ $2.4$ lên $2.6$ trên đàn $1,000$ con, trang trại sẽ mất trắng hàng trăm triệu đồng tiền cám.
  - **Tỷ lệ chết (Mortality Rate)**: Ngưỡng an toàn thường là $\le 2\% - 3\%$. Nếu dịch bệnh bùng phát (như Dịch tả heo châu Phi - ASF, Tai xanh - PRRS), tỷ lệ chết có thể vọt lên $20\% - 50\%$ hoặc xóa sổ toàn trại.
- **Đặc thù người dùng thực tế**:
  - **Nhân viên chăm sóc (Công nhân chuồng)**: Trực tiếp làm việc trong môi trường chuồng kín, độ ẩm cao, mang găng tay bảo hộ, thường thao tác trên điện thoại thông minh giá rẻ. Họ cần giao diện cực kỳ tối giản, nút to, nhập nhanh số liệu ca trực, lưu nháp được khi sóng Wi-Fi/4G trong chuồng yếu, và nộp phiếu trước khi hết ca.
  - **Quản lý trại (Trại trưởng / Kỹ thuật viên)**: Chịu trách nhiệm kiểm soát hiện trường, kiểm đếm máng cám, xác nhận heo chết để đưa vào hố tiêu hủy, đối chiếu số liệu ca trực và điều phối nhân sự.
  - **Chủ trang trại (Nhà đầu tư / Giám đốc)**: Là người bỏ vốn sở hữu toàn bộ tài sản (đàn heo, kho cám, cơ sở vật chất), thường không ở trực tiếp tại chuồng mà giám sát qua Dashboard từ xa. Họ yêu cầu kiểm soát chéo chặt chẽ chống thất thoát, minh bạch số liệu và phê duyệt các quyết định lớn (chi tiền, xuất bán, duyệt hạn mức).

---

## 2. MA TRẬN ĐỐI CHIẾU 6 QUY TRÌNH NGHIỆP VỤ CỐT LÕI (GAP ANALYSIS)

```mermaid
flowchart LR
    A["Giai Đoạn 0<br/>Nhập Giống & Mở Đàn"] --> B["Giai Đoạn 1<br/>Nuôi Dưỡng & Ca Trực Hàng Ngày"]
    B --> C["Giai Đoạn 2<br/>Cân Mẫu & Giám Sát Tăng Trọng"]
    C --> D["Giai Đoạn 3<br/>Kiểm Soát Thú Y & Dịch Bệnh"]
    D --> E["Giai Đoạn 4<br/>Xuất Bán & Nghiệm Thu"]
    E --> F["Giai Đoạn 5<br/>Đóng Lô & Quyết Toán Chu Kỳ"]
```

---

### Quy trình 1: Khởi Tạo & Mở Đàn (`MO_LO`)

| Tiêu chí | Thực tế trang trại | Hiện trạng hệ thống PigFarmAI | Đánh giá & Rủi ro (Gap) |
| :--- | :--- | :--- | :--- |
| **Quy trình vào đàn** | Áp dụng nguyên tắc **All-in All-out** (Cùng vào - Cùng ra). Chuồng phải được quét dọn, quét vôi, sát trùng và để trống (cách ly) tối thiểu 7–14 ngày trước khi nhập lứa mới. | Hệ thống kiểm tra chuồng có đang chứa lô khác hay không (`loNuoi.TrangThai == DANG_NUOI`), nếu chuồng trống là cho phép mở lô ngay. | **Thiếu kiểm tra an toàn sinh học**: Chưa lưu vết ngày kết thúc lô cũ của chuồng để cảnh báo nếu chuồng chưa đủ thời gian để trống cách ly tiêu độc sát trùng. |
| **Kiểm đếm & Trọng lượng giống** | Heo nhập về được cân xe hoặc cân lồng chia theo lô giống, xác định trọng lượng bình quân nhập đàn ($6.5 - 7.5\text{ kg}$ đối với heo cai sữa hoặc $18 - 22\text{ kg}$ đối với heo hậu bị/heo nhỡ). | Ghi nhận `SoLuongGiong`, `TrongLuongBinhQuanGiong`, `NhaCungCap`, `GiaConGiong`. | **Điểm mạnh**: Thu thập đầy đủ dữ liệu gốc cần thiết cho tính toán FCR và giá thành con giống. |
| **Thẩm quyền phê duyệt** | Chủ trang trại là người thanh toán tiền giống cho nhà cung ứng nên bắt buộc Chủ trại phải duyệt. | Phiếu `MO_LO` bắt buộc `isChuTrai` phê duyệt, nếu Quản lý/Nhân viên duyệt sẽ bị chặn `Forbid()`. | **Tốt**: Tuân thủ đúng nguyên tắc tài chính thực tế. |
| **Hao hụt nhập đàn (Early Mortality)** | Trong 3–7 ngày đầu nhập đàn, heo chịu stress vận chuyển, đổi môi trường nên có tỷ lệ hao hụt ban đầu ($0.5\% - 1\%$). Số chết này cần phân loại riêng với hao hụt nuôi dưỡng. | Chưa tách riêng tỷ lệ chết do stress nhập đàn ($3-7$ ngày đầu) với chết bệnh trong chu kỳ nuôi. | Khi tính hiệu quả của nhân viên chăm sóc, việc gộp heo chết do vận chuyển vào lỗi của công nhân chuồng là chưa công bằng. |

---

### Quy trình 2: Quản Lý Cám & Cấp Cám Hàng Ngày (`CHAM_SOC`) — "Tử Huyệt" Thất Thoát

> [!CAUTION]
> Đây là quy trình có độ vênh lớn nhất giữa phần mềm và thực tế trang trại, tiềm ẩn nguy cơ thất thoát tài sản cao nhất.

```mermaid
sequenceDiagram
    autonumber
    actor CT as Chủ Trang Trại
    actor HT as Hệ Thống PigFarmAI
    actor NV as Nhân Viên Ca Trực
    actor QL as Quản Lý Trại

    Note over CT,HT: ĐẦU THÁNG / ĐẦU GIAI ĐOẠN
    CT->>HT: Phê duyệt Hạn mức & Định mức cám theo tuần tuổi (Feeding Table)
    
    Note over NV,HT: CA TRỰC HÀNG NGÀY
    HT-->>NV: Gợi ý định mức hôm nay: X kg/con × N con sống = M kg
    NV->>HT: Ghi nhận thực tế: Cám đã cấp + Ghi nhận heo chết (nếu có)
    alt Có heo chết
        HT->>HT: Tự động tính cắt giảm lượng cám bữa sau (Heo chết không ăn)
        HT-->>NV: Cảnh báo: Giảm Y kg cám bữa chiều để tránh thiu máng
    end
    NV->>HT: Lưu nháp hoặc Gửi duyệt ca trực
    
    Note over QL,CT: KIỂM SOÁT CHÉO & PHÊ DUYỆT
    QL->>HT: Quản lý đối chiếu máng ăn thực tế & Duyệt phiếu ca trực
    HT-->>CT: Báo cáo tuần: Cám định mức vs Cám thực tế (Độ lệch %)
```

| Tiêu chí | Thực tế trang trại | Hiện trạng hệ thống PigFarmAI | Đánh giá & Rủi ro (Gap) |
| :--- | :--- | :--- | :--- |
| **Cơ chế cấp cám** | Chủ trại/Kỹ sư dinh dưỡng ban hành **Bảng định mức chuẩn theo tuần tuổi** (Ví dụ: Tuần 1: $0.4\text{ kg/con/ngày}$; Tuần 8: $1.8\text{ kg/con/ngày}$; Tuần 15: $3.2\text{ kg/con/ngày}$). Cám được nhập theo tấn về silo hoặc kho bao. | Nhân viên hoặc Quản lý tự gõ thủ công một con số `TongKhoiLuongCam` tùy ý vào form lập phiếu chăm sóc. | **Rủi ro cực lớn**: Không có chặn trần (Upper Limit), không có định mức chuẩn để so sánh. Nhân viên có thể gõ nhầm $1,000\text{ kg}$ thành $10,000\text{ kg}$ hoặc khai khống cám để tuồn ra ngoài bán mà hệ thống không cảnh báo. |
| **Xử lý cám khi heo chết** | Khi phát hiện heo chết trong ca sáng (ví dụ chết 2 con ở ô số 3), nhân viên **bắt buộc phải giảm lượng cám cấp ca chiều** tương ứng với 2 con chết. Nếu vẫn đổ nguyên lượng cám, cám tồn trong máng sẽ bị ẩm mốc, ôi thiu, gây ngộ độc và tiêu chảy hàng loạt cho các con còn lại. | Khi nhân viên ghi nhận chết $n$ con và nhập số lượng cám, hệ thống chỉ cộng dồn `SoLuongChet` và `TongKhoiLuongCam` độc lập, **hoàn toàn không có liên kết tính toán trừ cám**. | **Đứt gãy nghiệp vụ**: Hệ thống chưa phát huy được tính năng thông minh để nhắc việc công nhân chuồng "Đã chết 2 con $\rightarrow$ Cần bớt 3.5 kg cám máng số 3". |
| **Bản nháp ca trực (`NHAP`)** | Công nhân vào chuồng từ 6h30 sáng, thường ghi chép nhanh hoặc lưu nháp trên điện thoại. Đến cuối ca (11h trưa) mới tổng hợp gửi Quản lý. | Từng tồn tại lỗi lọc trạng thái Nháp trên danh sách phiếu, nút lưu nháp chưa thông suốt giữa mobile và web khiến nhân viên bối rối không biết phiếu nháp lưu ở đâu. | Đã được xử lý trong các đợt cập nhật gần đây nhưng cần kiểm thử thực địa thường xuyên trên thiết bị di động. |

---

### Quy trình 3: Theo Dõi Ca Trực, Giám Sát Dịch Tễ & Chốt Sổ Ngày (`NhatKyNgay`)

| Tiêu chí | Thực tế trang trại | Hiện trạng hệ thống PigFarmAI | Đánh giá & Rủi ro (Gap) |
| :--- | :--- | :--- | :--- |
| **Ghi nhận triệu chứng lâm sàng** | Nhân viên đi dọc hành lang quan sát: Heo ho, thở dốc (viêm phổi PRRS), tiêu chảy phân vàng/trắng (E.coli), đi xiêu vẹo/sốt đỏ da (Dịch tả). Phải ghi rõ số con có triệu chứng và vị trí ô chuồng. | Form ghi nhận có trường `TrieuChung` dạng chuỗi tự do (Text) trong `ChiTietGhiNhan`. | **Chưa có chuẩn hóa danh mục**: Để ô text tự do khiến công nhân gõ tùy tiện ("heo mệt", "ốm", "bình thường"), Trợ lý AI khó trích xuất dữ liệu có cấu trúc để đưa ra cảnh báo dịch bệnh chính xác. |
| **Cảnh báo dịch tễ khẩn cấp** | Trang trại đặc biệt sợ **Đột biến tử vong trong ngày (Spike Mortality)**. Ví dụ: Đàn 100 con bình thường không chết, hôm nay đột ngột chết 4 con trong 1 ca $\rightarrow$ Đây là báo động đỏ về an toàn sinh học (nghi nhiễm dịch cấp tính), phải phong tỏa chuồng ngay. | Hệ thống hiện tại chỉ cảnh báo khi **Tỷ lệ chết lũy kế toàn kỳ** vượt quá $3\%$ (`tyLeHaoHut > 3.0`). | **Thiếu nhạy cảm dịch tễ**: Nếu đàn chết rải rác 4 con trong 4 tháng thì bình thường ($4\%$), nhưng nếu chết 4 con chỉ trong 1 buổi sáng thì là thảm họa. Hệ thống chưa có bộ lọc phát hiện tỷ lệ chết đột biến trong ngày. |
| **Khóa sổ nhật ký ngày (`ChotNgay`)** | Cuối ngày Quản lý chốt sổ để khóa dữ liệu. Tuy nhiên trong thực tế chăn nuôi, có những đêm phát sinh sự cố (quạt hỏng ngạt khí, heo đè chết lúc 23h). Cần cơ chế mở khóa chốt hoặc lập phiếu phát sinh bổ sung có kiểm soát. | `NhatKyNgay` có cờ `DaChotSo` và `ChotLuc`. Trước đây từng chặn cứng không cho lập phiếu hoặc duyệt nếu ngày đã chốt. | Cần đảm bảo quy trình: Khi ngày đã chốt, nếu muốn bổ sung số liệu thì phải có quyền Quản lý/Chủ trại mở chốt (`BoChotNgay`) kèm lý do giải trình. |

---

### Quy trình 4: Cân Mẫu Định Kỳ & Giám Sát Tăng Trọng (`CAN_MAU`)

| Tiêu chí | Thực tế trang trại | Hiện trạng hệ thống PigFarmAI | Đánh giá & Rủi ro (Gap) |
| :--- | :--- | :--- | :--- |
| **Quy chuẩn lấy mẫu** | Trang trại thương phẩm không thể lùa hàng trăm con heo lên bàn cân mỗi tháng vì gây stress làm heo sụt cân. Kỹ thuật viên áp dụng **lấy mẫu ngẫu nhiên đại diện $10\% – 15\%$ tổng đàn** tại các ô đầu, giữa và cuối chuồng. | Form phiếu `CAN_MAU` cho phép người dùng nhập `SoLuongCan` và `TongKhoiLuongCan` bất kỳ. | **Thiếu ràng buộc tính đại diện thống kê**: Nếu đàn 500 con mà nhân viên chỉ bắt đúng 2 con to nhất đem cân $\rightarrow$ Trọng lượng bình quân sẽ vọt lên, tính sai toàn bộ tăng trọng ADG và FCR của cả đàn mà hệ thống không cảnh báo "Mẫu cân $< 5\%$ không đủ độ tin cậy". |
| **Mốc tuổi cân mẫu chuẩn** | Cân định kỳ theo các cột mốc sinh lý: 30 ngày (kết thúc tập ăn), 60 ngày (chuyển cám giai đoạn 2), 90 ngày (vỗ béo), 110–120 ngày (trước xuất bán). | Các nhắc nhở cân mẫu xuất hiện ở Dashboard và Chi tiết lô. | **Đã phát hiện không nhất quán**: Mốc ngày nhắc cân mẫu bị lệch nhau giữa `HomeController` (`42–48`, `57–63`, `87–93`, `107–113`) và `LoNuoiController` (`40–50`, `58–65`, `88–95`, `105–115`). |
| **Công thức ADG & FCR** | $ADG = \frac{\Delta\text{ Trọng lượng}}{\Delta\text{ Số ngày}}$ ($g/\text{con/ngày}$). $FCR = \frac{\text{Tổng kg cám đã ăn}}{\text{Tổng kg tăng trọng}}$. Khi tính tổng kg tăng trọng bắt buộc phải cộng dồn cả khối lượng heo đã xuất bán trước đó ($+ kgXuat$). | Đã từng có lỗi tại `TroLyAIController` bỏ sót $+ kgXuat$ khiến khi bán tỉa đàn thì AI báo FCR âm. | Cần đồng bộ hóa một thư viện tính toán chuẩn (`LivestockMetricCalculator`) dùng chung cho toàn bộ Controller. |

---

### Quy trình 5: Phân Quyền & Kiểm Soát Chéo (Segregation of Duties - SoD)

```mermaid
classDiagram
    class ChuTrai {
        +Duyệt Mở Lô
        +Duyệt Xuất Bán
        +Duyệt Phiếu Quản Lý Lập
        +Duyệt Phiếu Điều Chỉnh
        +Tự Xác Nhận Phiếu Của Mình
    }
    class QuanLy {
        +Lập Phiếu Chăm Sóc / Cân Mẫu
        +Duyệt Phiếu Nhân Viên Lập
        +Chốt Nhật Ký Ngày
        -KHÔNG ĐƯỢC Tự Duyệt Phiếu Mình Lập
    }
    class NhanVien {
        +Lập Phiếu Ca Trực (Cám, Chết)
        +Lưu Bản Nháp Ca Trực
        +Gửi Duyệt Ca Trực
        -KHÔNG ĐƯỢC Duyệt Phiếu
        -KHÔNG ĐƯỢC Trả Lại Phiếu
    }
    ChuTrai <|-- QuanLy : Giám sát chéo
    QuanLy <|-- NhanVien : Kiểm tra thực địa
```

| Tiêu chí | Thực tế trang trại | Hiện trạng hệ thống PigFarmAI | Đánh giá & Rủi ro (Gap) |
| :--- | :--- | :--- | :--- |
| **Nguyên tắc 4 mắt (Four-Eyes Principle)** | Người lập phiếu kê khai số liệu (cám, heo chết) tuyệt đối **không được tự phê duyệt chính thức** số liệu của mình. Quản lý lập thì Chủ trại duyệt; Nhân viên lập thì Quản lý duyệt. | Trong code `PhieuNghiepVuController.Approve`, hệ thống chỉ kiểm tra `isQuanLy || isChuTrai` mà không chặn `phieu.NguoiLapId == user.Id`. Quản lý có thể tự bấm "Duyệt chính thức ngay" phiếu của chính mình. | **Lỗ hổng kiểm soát nội bộ nghiêm trọng**: Quản lý có thể tự hợp thức hóa việc thiếu hụt cám hoặc khai khống số heo chết mà Chủ trại không thể can thiệp trước khi số liệu vào sổ cái. |
| **Nhân viên trả lại phiếu (`Reject`)** | Nhân viên cấp dưới không có thẩm quyền bác bỏ phiếu của cấp trên hay đồng nghiệp. Quyền từ chối/yêu cầu sửa thuộc về cấp xét duyệt (Quản lý/Chủ trại). | Đã phát hiện và ghi nhận lỗi `P0-HIST-01` khi action `Reject` từng cho phép `isNhanVien`. | Đã được vá trong code nhưng cần bảo vệ bằng Unit Test để tránh hồi quy (regression). |
| **Bàn giao ca trực & Thu hồi phân công** | Khi một Quản lý hoặc Nhân viên chuyển trại hoặc kết thúc hợp đồng, họ phải bị thu hồi ngay quyền ghi/duyệt trên lô đó. | Từng tồn tại lỗi `P0-HIST-02` khi `CanAccessLoAsync` cấp quyền vô thời hạn cho Quản lý cũ dù `DenLuc` phân công đã hết hạn. | Đã khắc phục bằng `CanManageLoAsync` lọc `TuLuc <= now && (DenLuc == null || DenLuc > now)`. |

---

### Quy trình 6: Xuất Bán, Đóng Lô & Quyết Toán Chu Kỳ (`XUAT_BAN`)

| Tiêu chí | Thực tế trang trại | Hiện trạng hệ thống PigFarmAI | Đánh giá & Rủi ro (Gap) |
| :--- | :--- | :--- | :--- |
| **Phương thức xuất bán** | Có 2 hình thức: **Bán tỉa** (chọn heo đạt trọng lượng xuất chuồng $> 110\text{ kg}$ bán trước, giữ heo bé nuôi tiếp $2-3$ tuần) và **Bán vét** (xuất hết toàn bộ số còn lại trong chuồng để đóng lô). | Hệ thống hỗ trợ lập nhiều phiếu xuất bán liên tiếp cho đến khi tồn đàn về 0. | **Điểm mạnh**: Rất sát với thực tế chăn nuôi heo thịt. |
| **Khóa giao dịch đồng thời (Concurrency)** | Khi xuất bán, xe tải chờ ở cổng cân, nếu 2 người cùng thao tác trên hệ thống có thể gây xuất âm đàn (ví dụ chuồng còn 30 con mà 2 người cùng lập phiếu xuất 20 con). | `SoPhatSinhService` và `PhieuNghiepVuController` có cơ chế kiểm tra `tonHienTai` và kiểm tra dòng thời gian `ValidateStockTimelineAsync` với `RowVersion` lạc quan (Optimistic Concurrency). | **Tốt**: Đảm bảo toàn vẹn dữ liệu sổ cái phát sinh, không thể xuất âm đàn. |
| **Quy trình Phiếu Điều Chỉnh (`DIEU_CHINH`)** | Khi cân xe xuất bán xong phát hiện tài xế khai nhầm số con hoặc cân nhầm tổng kg, phiếu đã duyệt chính thức không được xóa lén mà phải có **Phiếu Điều Chỉnh** sinh bút toán đảo (`DaoButToanId`). | Hệ thống định nghĩa `LoaiPhieuConstants.DieuChinh` và có cột `DaoButToanId` trong DB, nhưng **chưa xây dựng màn hình lập phiếu điều chỉnh** (`CreateDieuChinh`). | **Bế tắc vận hành (P1)**: Khi người dùng gõ sai một con số trên phiếu đã duyệt chính thức, hiện tại không có cách nào sửa lại ngoài việc can thiệp thủ công vào Database. |
| **Quyết toán lô & Nghiệm thu FCR** | Khi lô đóng (Tồn $= 0$), Chủ trại cần một trang **Nghiệm thu chu kỳ nuôi**: Tổng chi phí cám, FCR thực tế vs FCR kế hoạch, Tỷ lệ sống toàn chu kỳ, Doanh thu xuất bán, Lợi nhuận gộp ước tính, Đánh giá thưởng/phạt nhân công. | Màn hình `LoNuoi/Details` hiển thị các chỉ số tổng hợp, nhưng chưa có tính năng "Xuất biên bản nghiệm thu lô chăn nuôi" đóng dấu lưu trữ. | Cần bổ sung báo cáo tổng kết chu kỳ để phục vụ công tác thanh quyết toán của Chủ trại. |

---

## 3. MÔ HÌNH HÓA QUY TRÌNH CHUẨN ĐỀ XUẤT (TARGET WORKFLOWS)

### 3.1. Luồng Quản Lý Cám 3 Cấp (Chuẩn Chăn Nuôi Thực Tế)

```mermaid
flowchart TD
    subgraph Level1["CẤP 1: CHỦ TRANG TRẠI (KẾ HOẠCH & HẠN MỨC)"]
        A1["Ban hành bảng định mức cám<br/>theo tuần tuổi (Feeding Curve)"] --> A2["Cấp Hạn Mức Cám Tháng<br/>(Quota: X tấn/tháng cho lô L1)"]
    end

    subgraph Level2["CẤP 2: HỆ THỐNG PIGFARMAI (TỰ ĐỘNG CHIA & CẮT GIẢM)"]
        A2 --> B1["Tính định mức ngày hôm nay:<br/>Định mức (kg/con) × Số heo sống"]
        B1 --> B2{"Phát hiện heo chết<br/>trong ca trực?"}
        B2 -- "Có" --> B3["Tự động trừ khẩu phần cám<br/>của số heo chết cho bữa sau"]
        B2 -- "Không" --> B4["Giữ nguyên định mức ca"]
        B3 --> B5["Cảnh báo nếu lượng cám nhập<br/>vượt quá ±10% định mức"]
        B4 --> B5
    end

    subgraph Level3["CẤP 3: BÁO CÁO & ĐỐI SOÁT HÀNG TUẦN"]
        B5 --> C1["Quản lý xác nhận thực cấp"]
        C1 --> C2["Báo cáo Tuần gửi Chủ trại:<br/>So sánh Cám Thực Cấp vs Cám Chuẩn vs FCR Lũy Kế"]
    end
```

---

### 3.2. Ma Trận Phân Quyền Phê Duyệt 4 Mắt (Segregation of Duties Matrix)

```mermaid
flowchart TD
    Start(["Bắt đầu tạo phiếu"]) --> Creator{"Người lập phiếu là ai?"}
    
    Creator -- "Nhân viên (NHANVIEN)" --> P1["Phiếu ở trạng thái NHÁP<br/>(Lưu trên máy nhân viên)"]
    P1 --> Send1["Nhân viên bấm Gửi duyệt<br/>(Trạng thái: CHỜ XÁC NHẬN)"]
    Send1 --> Approver1{"Ai có quyền duyệt?"}
    Approver1 --> App1["Quản lý (QUANLY)<br/>hoặc Chủ trại (CHUTRAI)"]
    App1 --> Done1["Thành CHÍNH THỨC<br/>Ghi vào Sổ phát sinh"]

    Creator -- "Quản lý (QUANLY)" --> P2["Quản lý lập phiếu<br/>(Chăm sóc / Cân mẫu)"]
    P2 --> BlockSelf{"Quản lý tự duyệt?"}
    BlockSelf -- "KHÔNG CHO PHÉP" --> Deny["Từ chối & Cảnh báo:<br/>Vi phạm nguyên tắc kiểm soát chéo"]
    BlockSelf -- "Gửi Chủ trại" --> Send2["Phiếu chuyển sang CHỜ XÁC NHẬN<br/>trên Dashboard Chủ Trại"]
    Send2 --> App2["Chủ trại (CHUTRAI) phê duyệt"]
    App2 --> Done2["Thành CHÍNH THỨC<br/>Ghi vào Sổ phát sinh"]

    Creator -- "Chủ trại (CHUTRAI)" --> P3["Chủ trại lập phiếu<br/>(Mở lô, Xuất bán, Điều chỉnh)"]
    P3 --> SelfConfirm["Chủ trại có quyền Xác nhận ngay<br/>(Chủ sở hữu tài sản cao nhất)"]
    SelfConfirm --> Done3["Thành CHÍNH THỨC<br/>Ghi vào Sổ phát sinh"]
```

---

## 4. BẢNG TỔNG HỢP PHẢN BIỆN & ĐIỂM NGHẼN NGHIỆP VỤ HỆ THỐNG

Dưới đây là 8 phản biện trọng tâm về luồng nghiệp vụ hiện tại bám sát thực tế chuồng trại:

| STT | Vấn đề / Điểm nghẽn | Nguyên nhân gốc rễ trong kiến trúc | Tác động thực tế tại trang trại | Giải pháp nghiệp vụ đề xuất |
| :---: | :--- | :--- | :--- | :--- |
| **01** | **Quản lý có thể tự duyệt phiếu của mình** | Code `Approve` chỉ kiểm tra Role mà không kiểm tra $NguoiLapId \ne NguoiDuyetId$. | Quản lý có thể vừa khai báo cám/heo chết vừa tự duyệt hợp thức hóa, triệt tiêu sự giám sát của Chủ trại. | Cấm tuyệt đối tự phê duyệt đối với Quản lý. Phiếu do Quản lý lập bắt buộc chuyển sang Chủ trại duyệt. |
| **02** | **Cấp cám tự do, không có hạn mức chuẩn** | Form chăm sóc nhận số kg tự do, không liên kết với bảng chuẩn tăng trưởng theo tuần tuổi. | Dễ gian lận thức ăn, khó phát hiện công nhân cho ăn thừa gây thiu máng hoặc cho ăn thiếu làm heo còi. | Thiết lập tính năng "Hạn mức cám tháng do Chủ trại cấp" + "Gợi ý định mức ngày tự động theo đầu heo". |
| **03** | **Không tự động cắt giảm cám khi heo chết** | Hai nghiệp vụ ghi nhận chết và ghi nhận cám nằm chung 1 phiếu nhưng không có công thức ràng buộc nhân quả. | Heo chết buổi sáng nhưng buổi chiều công nhân vẫn đổ nguyên lượng cám $\rightarrow$ Lãng phí cám và ô nhiễm máng ăn. | Hệ thống tự động tính: $\text{Cám đề xuất ca chiều} = \text{Định mức} \times (\text{Heo sống} - \text{Heo mới chết})$. |
| **04** | **Thiếu phát hiện đột biến chết trong ngày (Spike Mortality)** | Cảnh báo chết hiện tại chỉ dựa vào tỷ lệ lũy kế toàn kỳ $> 3\%$. | Không phát hiện được ổ dịch bùng phát nhanh (ví dụ chết 5 con/ngày) khi tỷ lệ lũy kế vẫn đang ở mức thấp ($1-2\%$). | Bổ sung cảnh báo dịch tễ đỏ: Nếu số heo chết trong 24h vượt quá $1.5\%$ tổng đàn chuồng $\rightarrow$ Gửi báo động khẩn cấp cho Chủ trại. |
| **05** | **Thiếu quy trình Phiếu Điều Chỉnh (`DIEU_CHINH`)** | Đã khóa cứng không cho hủy phiếu chính thức nhưng chưa có màn hình và service xử lý phiếu thay thế/bút toán đảo. | Nhập nhầm số liệu sau khi đã duyệt thì hệ thống bế tắc, buộc phải sửa trực tiếp trong database. | Triển khai màn hình `CreateDieuChinh` cho phép chọn phiếu sai, nhập số đúng và tự sinh `DaoButToanId`. |
| **06** | **Chưa kiểm soát tính đại diện của phiếu cân mẫu** | Phiếu cân mẫu chấp nhận bất kỳ số lượng heo nào mà không so sánh với tổng đàn. | Số liệu cân mẫu 2–3 con bị ngoại lai (quá to hoặc quá bé) làm sai lệch toàn bộ tính toán ADG và FCR của cả đàn. | Cảnh báo nếu số con cân $< 10\%$ tổng đàn. Khuyến nghị số con tối thiểu cần cân theo công thức thống kê. |
| **07** | **Khóa sổ nhật ký ngày thiếu cơ chế mở linh hoạt** | Chốt ngày cứng nhắc khiến việc ghi nhận các sự cố ca đêm hoặc nhập bù chứng từ bị chặn hoàn toàn. | Gây ức chế cho công nhân ca đêm và quản lý khi có phát sinh ngoài giờ làm việc hành chính. | Cho phép Quản lý/Chủ trại mở khóa chốt sổ ngày (`BoChotNgay`) nhưng bắt buộc nhập lý do mở khóa vào lịch sử nhật ký. |
| **08** | **Bất nhất công thức trọng lượng & FCR giữa các màn hình** | Bốn module (`Home`, `LoNuoi`, `BaoCao`, `TroLyAI`) viết riêng 4 đoạn mã tính FCR và trọng lượng ước tính. | Cùng một ngày, Chủ trại xem Dashboard thấy 1 số, vào Chi tiết lô thấy 1 số khác, hỏi Trợ lý AI lại ra số thứ 3. | Gom toàn bộ công thức tăng trọng, FCR, ADG về một Service duy nhất (`ILivestockMetricService`). |

---

## 5. LỘ TRÌNH ĐỀ XUẤT NÂNG CẤP HỆ THỐNG THEO 3 GIAI ĐOẠN

```mermaid
gantt
    title Lộ Trình Nâng Cấp Nghiệp Vụ PigFarmAI
    dateFormat  YYYY-MM-DD
    section Giai đoạn 1: Chuẩn hóa & An toàn
    Kiểm soát chéo 4 mắt (Cấm Quản lý tự duyệt)    :active, p1_1, 2026-11-18, 5d
    Hoàn thiện luồng Phiếu Điều Chỉnh (DIEU_CHINH) :p1_2, after p1_1, 7d
    Đồng bộ công thức FCR/ADG toàn hệ thống        :p1_3, after p1_2, 4d
    section Giai đoạn 2: Quản lý Cám Thông Minh
    Mô hình Chủ trại cấp hạn mức cám tháng         :p2_1, after p1_3, 7d
    Hệ thống tự chia định mức & trừ cám heo chết   :p2_2, after p2_1, 7d
    Báo cáo tuần hiệu quả sử dụng cám              :p2_3, after p2_2, 5d
    section Giai đoạn 3: Giám sát Dịch tễ & AI
    Cảnh báo đột biến tử vong trong ngày (Spike)   :p3_1, after p2_3, 5d
    Quy chuẩn lấy mẫu cân & Kiểm soát sai số       :p3_2, after p3_1, 5d
    Trang Nghiệm thu & Quyết toán lô chăn nuôi     :p3_3, after p3_2, 7d
```

### Chi tiết các giai đoạn:

1. **Giai đoạn 1: Chuẩn hóa Kiểm soát Phân quyền & Tính Nhất Quán (Nền móng an toàn)**
   - Khóa chặt quyền tự duyệt của Quản lý: Phiếu do Quản lý lập bắt buộc chuyển sang Chủ trại.
   - Hoàn thiện chức năng Phiếu Điều Chỉnh (`DIEU_CHINH`) để xử lý sai sót nhập liệu hợp lệ.
   - Thống nhất một công thức chuẩn tính FCR, ADG và số ngày nuôi dùng chung cho toàn bộ hệ thống.

2. **Giai đoạn 2: Triển khai Mô hình Quản lý Cám Thông Minh (Tối ưu 70% chi phí)**
   - Thiết lập bảng định mức cám chuẩn theo giống và tuần tuổi (Feeding Curve).
   - Chủ trại phân bổ quota cám theo tháng $\rightarrow$ Hệ thống tự chia định mức ngày theo đầu heo sống.
   - Tự động cắt giảm lượng cám bữa sau khi ghi nhận heo chết trong ca trực.
   - Xuất Báo cáo đối soát cám hàng tuần cho Chủ trại (Thực tế vs Định mức).

3. **Giai đoạn 3: Giám sát Dịch tễ & Nghiệm Thu Lô Nuôi (Nâng cao & Thông minh)**
   - Bổ sung thuật toán phát hiện đột biến tử vong trong 24h để cảnh báo dịch bệnh khẩn cấp (ASF, PRRS).
   - Ràng buộc tỷ lệ lấy mẫu khi cân ($10\% - 15\%$) để đảm bảo số liệu tăng trọng phản ánh đúng thực tế.
   - Xây dựng màn hình "Biên bản nghiệm thu & Quyết toán chu kỳ lô nuôi" phục vụ đánh giá năng suất và tính toán thưởng/phạt nhân công.

---

## 6. KẾT LUẬN & KIẾN NGHỊ ĐIỀU HÀNH

Hệ thống **PigFarmAI** hiện tại sở hữu nền tảng kiến trúc kỹ thuật rất vững chắc: mô hình Sổ phát sinh số đàn (`SoPhatSinh`) chống xuất âm, phân tách 4 vai trò rõ ràng và tích hợp AI hỏi đáp hỗ trợ kỹ thuật chăn nuôi.

Tuy nhiên, để phần mềm thực sự đi vào đời sống sản xuất tại các trang trại chăn nuôi công nghiệp mà không tạo ra xung đột hay lỗ hổng thất thoát, hệ thống cần được **nâng cấp tư duy nghiệp vụ từ "Ghi chép thụ động" sang "Kiểm soát chủ động"**:
1. Thay vì để nhân viên và quản lý tự điền số cám tùy thích, hệ thống phải đóng vai trò là **người gác cổng định mức** theo kế hoạch của Chủ trại.
2. Thay vì chỉ kiểm tra chức vụ Role, hệ thống phải tuân thủ nghiêm ngặt **nguyên tắc 4 mắt (kiểm soát chéo)** để bảo vệ tài sản cho nhà đầu tư.
3. Thay vì xử lý từng con số riêng lẻ, hệ thống phải liên kết được tính nhân quả thực tế: **Heo chết $\rightarrow$ Cắt giảm cám $\rightarrow$ Đánh giá rủi ro dịch tễ $\rightarrow$ Cảnh báo Chủ trại**.

Báo cáo này được lập để làm cơ sở định hướng chuẩn hóa quy trình nghiệp vụ cho Ban dự án trước khi bước vào các giai đoạn phát triển và nghiệm thu thực tế tiếp theo.
