# ĐẶC TẢ HỆ THỐNG VÀ YÊU CẦU PHẦN MỀM
## ĐỀ TÀI: XÂY DỰNG WEBSITE QUẢN LÝ TRANG TRẠI HEO TÍCH HỢP TRỢ LÝ AI VỚI ASP.NET CORE MVC VÀ SQL SERVER

---

### THÔNG TIN DỰ ÁN
- **Tên đề tài chính thức**: Xây dựng website quản lý trang trại heo tích hợp trợ lý AI với ASP.NET Core MVC và SQL Server.
- **Giảng viên hướng dẫn**: ThS. Phan Đức Trí
- **Nhóm sinh viên thực hiện**:
  - Nguyễn Tấn An — MSSV: 2380600016 — Lớp: 23DTHC6
  - Phạm Quang Vinh — MSSV: 2380602562 — Lớp: 23DTHC6
- **Chuyên ngành**: Hệ thống thông tin ứng dụng — Khoa Công nghệ Thông tin
- **Nền tảng công nghệ**: ASP.NET Core 10.0 MVC, Entity Framework Core 10.0 (SQL Server), ASP.NET Core Identity, Local Tool `dotnet-ef`, OpenAI API.

---

### QUY ƯỚC KÝ HIỆU NGUỒN GỐC TRONG TÀI LIỆU
Để đảm bảo tính minh bạch học thuật và phân định rõ ràng giữa tài liệu khảo sát ban đầu và các giải pháp đề xuất, tài liệu sử dụng các nhãn quy ước:
- `[KẾ THỪA]`: Nội dung xuất phát trực tiếp từ tài liệu khảo sát ban đầu (Báo cáo Tuần 1, Tuần 2, Tuần 3).
- `[BỔ SUNG ĐỀ XUẤT]`: Nội dung phân tích, mở rộng hoặc chuẩn hóa thêm của nhóm kỹ thuật nhằm hoàn thiện hệ thống, đảm bảo tính khả thi khi lập trình, kiểm thử và demo.
- `[GIẢ ĐỊNH CẦN XÁC MINH]`: Các quy ước nghiệp vụ mô phỏng cần đối chiếu thực tế khi triển khai tại trang trại cụ thể.

---

## PHẦN 1: MỤC TIÊU, ĐỐI TƯỢNG SỬ DỤNG VÀ PHẠM VI HỆ THỐNG

### 1.1. Mục tiêu hệ thống
- `[KẾ THỪA]` Xây dựng hệ thống phần mềm web tập trung dữ liệu quản lý cho trang trại nuôi heo thịt thương phẩm theo từng chuồng (`Chuong`) và từng lô (`LoNuoi`).
- `[KẾ THỪA]` Khắc phục triệt để tình trạng phân tán dữ liệu ở sổ giấy, file Excel rời rạc và tin nhắn trao đổi; ngăn chặn việc ghi đè số dư, mất dấu lịch sử sửa đổi số liệu và xuất bán vượt số đàn thực tế.
- `[KẾ THỪA]` Thiết lập cơ chế **Sổ phát sinh số đàn** (`SoPhatSinh`), biến động tăng/giảm chỉ được ghi nhận từ các phiếu nghiệp vụ đã chính thức, đảm bảo tính toán số đàn chính xác tại mọi thời điểm quá khứ và hiện tại.
- `[KẾ THỪA]` Tích hợp trợ lý AI hỗ trợ người dùng theo đúng phân quyền: tra cứu kiến thức chăn nuôi heo thịt và tra cứu dữ liệu vận hành trang trại có trích dẫn nguồn, từ chối trả lời bịa đặt (Anti-hallucination), không tự ý can thiệp làm thay đổi dữ liệu nghiệp vụ.

### 1.2. Đối tượng sử dụng
Hệ thống phục vụ 4 nhóm người dùng chính `[KẾ THỪA]`:
1. **Quản trị viên (Admin)**: Quản lý tài khoản, gán vai trò, cấu hình hệ thống. Không mặc nhiên có quyền xem hoặc can thiệp dữ liệu chăn nuôi.
2. **Chủ trang trại (Chủ trại)**: Điều hành toàn bộ trang trại, có quyền truy cập toàn diện; phê duyệt các quyết định quan trọng (mở lô, xuất bán, điều chỉnh dữ liệu, khóa kỳ, kết thúc/mở lại lô); có thể trực tiếp lập và xác nhận bằng thao tác rõ ràng.
3. **Quản lý**: Phụ trách các chuồng/lô được phân công; phân công nhân viên chăm sóc; duyệt nhật ký hằng ngày, phiếu cân mẫu, phiếu kiểm đếm; lập phiếu xuất bán và đề nghị điều chỉnh số liệu trình chủ trại duyệt.
4. **Nhân viên chăm sóc**: Làm việc trực tiếp tại chuồng; ghi nhận nhật ký chăm sóc hằng ngày (thức ăn đã cấp, số heo chết, quan sát sức khỏe), lập phiếu cân mẫu, kiểm đếm theo phân công; gửi phiếu cho quản lý duyệt.

### 1.3. Phạm vi phiên bản đồ án (In-Scope vs. Out-of-Scope)

#### A. Phạm vi thực hiện cốt lõi (In-Scope)
- **Tài khoản và Phân quyền**: Đăng nhập, phân quyền 4 vai trò, kiểm soát truy cập dựa trên vai trò (RBAC) kết hợp phạm vi phụ trách theo thời gian (ABAC).
- **Quản lý Chuồng và Lô**: Danh mục chuồng, khởi tạo mở lô nuôi gắn với chuồng, theo dõi vòng đời lô (Mở lô → Nuôi dưỡng → Kết thúc lô).
- **Phân công nhân sự**: Phân công nhân viên chăm sóc và người tổng hợp chính theo khoảng thời gian `[TuLuc, DenLuc)` với cơ chế bàn giao rõ ràng.
- **Nhật ký chăm sóc hằng ngày**: Ghi nhận lượng cám cấp, số heo chết, quan sát biểu hiện sức khỏe bất thường, theo dõi trạng thái chốt nhật ký ngày (`NhatKyNgay`).
- **Cân mẫu và Kiểm đếm**: Lập phiếu cân mẫu (tính trung bình toàn đợt cân), phiếu kiểm đếm thực tế (so sánh chênh lệch với số sổ sách, không tự ghi đè số dư).
- **Xuất bán heo**: Lập phiếu xuất, chủ trại phê duyệt, kiểm soát giao dịch an toàn (Transaction Locking) chống xuất âm đàn khi thao tác đồng thời.
- **Sổ phát sinh số đàn & Kiểm soát số liệu**: Tính số đàn lũy kế theo thời gian; xử lý nhập muộn; quy trình điều chỉnh số liệu bằng bút toán đảo và phiếu thay thế; khóa kỳ chăn nuôi theo tháng.
- **Nhập Excel & Chứng từ**: Nhập lô và dữ liệu mở đàn từ tệp Excel mẫu; đính kèm tệp chứng từ (PDF, hình ảnh) vào phiếu.
- **Dashboard & Báo cáo**: Biểu đồ trực quan số đàn, lượng cám tiêu thụ, danh sách ngày thiếu nhật ký; xuất báo cáo theo lô và kỳ chăn nuôi.
- **Trợ lý AI**: Hỏi đáp kiến thức kỹ thuật chăn nuôi; tra cứu số liệu trang trại theo quyền người dùng có trích dẫn nguồn cụ thể.

#### B. Phạm vi ngoài đồ án (Out-of-Scope) `[KẾ THỪA]`
- Không quản lý cá thể từng con (gắn chip/RFID), không quản lý giống sinh sản, phò giống, phả hệ heo nái/heo đực giống.
- Không xây dựng phân hệ quản lý kho vật tư/thức ăn chuyên sâu (thẻ kho, kiểm kê tồn kho kho tổng, xuất nhập nguyên liệu sản xuất).
- Không xây dựng phân hệ kế toán tài chính đầy đủ (sổ cái, công nợ chi tiết, dòng tiền, bảng cân đối kế toán, lãi lỗ tài chính).
- Không tích hợp thiết bị phần cứng IoT, camera AI nhận diện khuôn mặt heo hoặc cảm biến nhiệt độ tự động.

---

## PHẦN 2: CÁC VAI TRÒ VÀ MA TRẬN PHÂN QUYỀN

### 2.1. Danh mục vai trò `[KẾ THỪA]`
1. **ADMIN** (Quản trị viên): Quản lý người dùng, vai trò, cấu hình hệ thống, giám sát token AI.
2. **CHUTRAI** (Chủ trang trại): Toàn quyền xem và quyết định trên toàn bộ trang trại; phê duyệt mở lô, xuất bán, điều chỉnh, khóa kỳ, kết thúc lô.
3. **QUANLY** (Quản lý): Quản lý các chuồng/lô được phân công; phân công nhân viên; duyệt nhật ký, cân mẫu, kiểm đếm; lập phiếu xuất bán và yêu cầu điều chỉnh.
4. **NHANVIEN** (Nhân viên chăm sóc): Nhập nhật ký chăm sóc, cân mẫu, kiểm đếm tại các lô được phân công; xem lịch sử công việc của mình.

### 2.2. Ma trận phân quyền chi tiết (RBAC & Phân công)

| Module / Chức năng | Admin | Chủ trại | Quản lý | Nhân viên | Ghi chú & Ràng buộc |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **Quản lý Tài khoản & Phân quyền** | **Tạo / Xem / Sửa hồ sơ / Gán vai trò / Khóa / Mở khóa / Đặt lại mật khẩu / Xóa có điều kiện** | - | - | - | Chỉ xóa tài khoản đã khóa và chưa có lịch sử nghiệp vụ hoặc hoạt động. |
| **Cấu hình hệ thống** | **Bật / Tắt hỏi đáp AI / Chọn mô hình OpenAI** | - | - | - | Lưu cấu hình trong SQL Server. Quyền xem lịch sử AI được kiểm tra riêng. |
| **Quản lý Chuồng trại (Chuong)** | - | **CRUD** | R | R | Chủ trại thiết lập danh mục chuồng và sức chứa. Quản lý và Nhân viên xem theo phạm vi lô được cấp. |
| **Mở lô nuôi mới (MO_LO)** | - | **Duyệt / Lập** | Lập | - | Quản lý lập phiếu; Chủ trại phê duyệt ghi sổ phát sinh mở đàn. |
| **Phân công nhân sự (PhanCong)** | - | **Xem / Phân công Quản lý** | **Xem / Phân công Nhân viên / Kết thúc / Bàn giao** | R (của mình) | Quản lý phân công Nhân viên trong lô đang phụ trách theo thời gian `[TuLuc, DenLuc)`. |
| **Nhập nhật ký chăm sóc hằng ngày** | - | **Xem / Ghi trực tiếp / Duyệt** | **Lập phiếu / Duyệt** | **Lập phiếu** | Quản lý gửi duyệt phiếu do mình lập và chỉ duyệt phiếu do người khác lập. |
| **Chốt nhật ký ngày (NhatKyNgay)** | - | **Chốt / Bỏ chốt** | **Chốt / Bỏ chốt theo phân công** | **Xem / Xác nhận cờ theo phân công** | Chốt khi đủ ba cờ Cám, Chết và Quan sát. Nhân viên xác nhận cờ Cám khi có ghi nhận cấp cám hợp lệ đã được duyệt trong ngày. |
| **Phiếu Cân mẫu (CAN_MAU)** | - | **Xem / Ghi trực tiếp / Duyệt** | **Lập phiếu / Duyệt** | **Lập phiếu** | Quản lý gửi duyệt phiếu do mình lập và chỉ duyệt phiếu do người khác lập. |
| **Phiếu Kiểm đếm (KIEM_DEM)** | - | **Lập phiếu / Duyệt / Đối chiếu** | **Lập phiếu / Duyệt / Đối chiếu** | **Lập phiếu** | Phiếu mới ở trạng thái chờ duyệt. Đối chiếu số thực tế với sổ phát sinh và giữ nguyên số dư sổ. |
| **Phiếu Xuất bán (XUAT_BAN)** | - | **Phê duyệt** | Lập phiếu | - | Quản lý lập phiếu → Chủ trại duyệt; kiểm tra số dư nguyên tử trong transaction. |
| **Yêu cầu điều chỉnh (DIEU_CHINH)** | - | **Phê duyệt** | Lập phiếu | - | Tạo bút toán đảo và công nhận phiếu thay thế; không sửa trực tiếp phiếu chính thức. |
| **Khóa kỳ chăn nuôi (KyKhoa)** | - | **Khóa** | R | - | Khóa theo tháng; ngăn chặn xác nhận phiếu mới trực tiếp vào kỳ khóa. |
| **Kết thúc / Mở lại lô** | - | **Đề xuất / Phê duyệt / Từ chối** | **Đề xuất** | Quản lý đề xuất kết thúc cho lô đang phụ trách hoặc mở lại lô từng phụ trách. Chủ trại quyết định trên đề xuất. |
| **Nhập lô và mở đàn từ Excel** | - | Thực hiện | - | - | Kiểm tra định dạng, mã lô và dữ liệu chuồng; phát hiện dòng trùng. |
| **Quản lý chứng từ đính kèm** | - | Tải lên / Xem / Tải xuống / Xóa | Tải lên / Xem / Tải xuống / Xóa theo quyền lô | Tải lên phiếu nháp do mình lập | PDF, JPG, PNG tối đa 10 MB. Quản lý xem theo phạm vi đọc lô và chỉ thay đổi chứng từ khi phân công có hiệu lực. |
| **Xem Sổ phát sinh số đàn** | - | Toàn trại | Các lô phụ trách | Lô được phân công | Tính toán số đàn lũy kế theo thời gian thực. |
| **Xem Quyết toán lô** | - | Toàn trại | Lô thuộc phạm vi được xem | - | Quyền của Quản lý gồm lịch sử lô từng phụ trách. |
| **Dashboard & Báo cáo** | - | Toàn trại | Các lô phụ trách | Lô được phân công | Lọc theo lô, khoảng thời gian; xuất Excel/PDF. |
| **Trợ lý AI - Hỏi đáp kiến thức** | - | Có | Có | Có | Kiến thức chăn nuôi heo thịt. |
| **Trợ lý AI - Tra cứu số liệu** | - | Toàn trại | Lô phụ trách | Lô được phân công | Giới hạn truy cập nghiêm ngặt theo User Context; có trích dẫn nguồn. |

*Ghi chú*: **CRUD** = Tạo, Đọc, Sửa, Xóa; **R** = Chỉ đọc; **-** = Không có quyền.

Quản lý được đọc hồ sơ lô từ thời điểm bắt đầu phân công và tiếp tục xem lịch sử khi phân công kết thúc. Thao tác ghi hoặc duyệt theo lô yêu cầu phân công đang hiệu lực. Nhân viên xem danh sách và chi tiết phiếu chăm sóc, cân mẫu và kiểm đếm theo phạm vi hiện có. Phiếu mở đàn, xuất bán và điều chỉnh dành cho các vai trò có quyền tương ứng.

---

## PHẦN 3: DANH SÁCH MODULE VÀ HỆ THỐNG MÀN HÌNH

Hệ thống được thiết kế gồm 10 module chức năng chính `[BỔ SUNG ĐỀ XUẤT]`:

```mermaid
flowchart TD
    subgraph M1["Module 1: Tài khoản & Hệ thống"]
        M1_1["Đăng nhập / Đổi mật khẩu"]
        M1_2["Quản lý người dùng & Vai trò"]
    end

    subgraph M2["Module 2: Chuồng & Lô nuôi"]
        M2_1["Danh mục Chuồng trại"]
        M2_2["Quản lý Lô nuôi & Vòng đời"]
        M2_3["Phiếu Mở lô / Mở đàn"]
    end

    subgraph M3["Module 3: Phân công nhân sự"]
        M3_1["Lịch sử phân công theo lô"]
        M3_2["Bàn giao công việc"]
    end

    subgraph M4["Module 4: Chăm sóc hằng ngày"]
        M4_1["Nhật ký Chăm sóc hằng ngày"]
        M4_2["Ghi nhận Cám, Chết, Quan sát"]
        M4_3["Bảng kiểm tra chốt ngày"]
    end

    subgraph M5["Module 5: Cân mẫu & Kiểm đếm"]
        M5_1["Phiếu Cân mẫu"]
        M5_2["Phiếu Kiểm đếm đối chiếu"]
    end

    subgraph M6["Module 6: Xuất bán heo"]
        M6_1["Lập phiếu Xuất bán"]
        M6_2["Phê duyệt giao dịch xuất"]
    end

    subgraph M7["Module 7: Sổ phát sinh & Kiểm soát"]
        M7_1["Sổ phát sinh biến động số đàn"]
        M7_2["Yêu cầu Điều chỉnh số liệu"]
        M7_3["Khóa kỳ theo tháng"]
    end

    subgraph M8["Module 8: Excel & Chứng từ"]
        M8_1["Nhập lô và mở đàn từ Excel"]
        M8_2["Quản lý Tệp đính kèm"]
    end

    subgraph M9["Module 9: Dashboard & Báo cáo"]
        M9_1["Dashboard tổng quan"]
        M9_2["Báo cáo Biến động số đàn"]
        M9_3["Báo cáo Tiêu thụ thức ăn"]
    end

    subgraph M10["Module 10: Trợ lý AI"]
        M10_1["Khung Chat AI nổi"]
        M10_2["Trang tra cứu chuyên sâu"]
    end
```

### Danh sách màn hình chi tiết:
1. **Màn hình M1-01**: Đăng nhập / Đăng xuất / Thông tin cá nhân.
2. **Màn hình M1-02**: Quản lý danh sách tài khoản & phân quyền vai trò (Admin).
3. **Màn hình M2-01**: Danh sách chuồng trại, trạng thái chuồng và thiết lập sức chứa.
4. **Màn hình M2-02**: Danh sách lô nuôi, trạng thái lô (Đang nuôi, Đã kết thúc) và lịch sử vòng đời.
5. **Màn hình M2-03**: Lập & Duyệt phiếu Mở lô nuôi (nhập số lượng ban đầu, căn cứ).
6. **Màn hình M3-01**: Bảng phân công nhân sự theo chuồng/lô; màn hình Bàn giao công việc.
7. **Màn hình M4-01**: Bảng theo dõi nhật ký ngày theo lô (`NhatKyNgay` - cờ Cám, Chết, Quan sát, Chốt ngày).
8. **Màn hình M4-02**: Nhập / Sửa phiếu Chăm sóc hằng ngày (Cám cấp, Chết, Quan sát sức khỏe).
9. **Màn hình M4-03**: Danh sách phiếu chờ duyệt dành cho Quản lý.
10. **Màn hình M5-01**: Lập & Duyệt phiếu Cân mẫu (nhập các nhóm mẫu, tự động tính khối lượng trung bình).
11. **Màn hình M5-02**: Lập & Duyệt phiếu Kiểm đếm (nhập số thực tế, hiển thị số sổ sách và chênh lệch).
12. **Màn hình M6-01**: Lập phiếu Xuất bán (khách hàng, số lượng, chứng từ).
13. **Màn hình M6-02**: Màn hình Duyệt xuất bán (Chủ trại duyệt, kiểm soát số dư nguyên tử).
14. **Màn hình M7-01**: Sổ phát sinh số đàn chi tiết (xem toàn bộ biến động tăng/giảm theo thứ tự thời gian).
15. **Màn hình M7-02**: Lập & Duyệt yêu cầu Điều chỉnh số liệu (chọn phiếu gốc, nhập lý do, tạo phiếu thay thế).
16. **Màn hình M7-03**: Quản lý Khóa kỳ theo tháng (Chủ trại khóa kỳ, xem trạng thái hồ sơ).
17. **Màn hình M8-01**: Màn hình Nhập lô và mở đàn từ Excel (tải mẫu, xem trước lỗi từng dòng, xác nhận nhập).
18. **Màn hình M8-02**: Quản lý tệp đính kèm chứng từ phiếu (xem trước PDF, ảnh).
19. **Màn hình M9-01**: Dashboard tổng quan trang trại (Thẻ chỉ số KPI, biểu đồ số đàn, biểu đồ cám).
20. **Màn hình M9-02**: Báo cáo tổng hợp số đàn & thức ăn theo lô (lọc theo ngày, xuất Excel/PDF).
    - Mở đàn, chết, xuất bán và lượng cám được tính theo ngày phát sinh trong khoảng lọc. Tồn đàn và các chỉ số lũy kế được tính đến hết ngày cuối kỳ. Báo cáo kỹ thuật và tệp xuất dùng cùng phạm vi truy cập của Chủ trại hoặc Quản lý.
21. **Màn hình M10-01**: Trợ lý AI Chat widget (cửa sổ chat nổi góc dưới màn hình, hỗ trợ Markdown).
22. **Màn hình M10-02**: Trang nhật ký hỏi đáp AI & thống kê token (Admin giám sát).

---

## PHẦN 4: QUY TRÌNH NGHIỆP VỤ, TRẠNG THÁI VÀ QUY TẮC KIỂM TRA

### 4.1. Vòng đời trạng thái phiếu nghiệp vụ (`TrangThai`) `[KẾ THỪA]`

```mermaid
stateDiagram-v2
    [*] --> NHAP: Người lập tạo phiếu
    NHAP --> CHO_XAC_NHAN: Gửi phê duyệt
    NHAP --> HUY: Hủy phiếu nháp
    CHO_XAC_NHAN --> CHINH_THUC: Người có thẩm quyền Duyệt
    CHO_XAC_NHAN --> TRA_LAI: Người duyệt từ chối / Yêu cầu sửa
    TRA_LAI --> CHO_XAC_NHAN: Người lập cập nhật & Gửi lại
    TRA_LAI --> HUY: Hủy bỏ phiếu
    CHINH_THUC --> DIEU_CHINH: Chỉ được sửa/hủy qua Yêu cầu Điều chỉnh
```

- **Quy tắc trạng thái**:
  - Trạng thái `HUY` chỉ được áp dụng cho phiếu chưa chính thức (`NHAP`, `CHO_XAC_NHAN`, `TRA_LAI`).
  - Phiếu đã `CHINH_THUC` **tuyệt đối không được xóa hoặc cập nhật trực tiếp**; nếu có sai sót, bắt buộc phải lập phiếu `DIEU_CHINH` do Chủ trại phê duyệt để tạo bút toán đảo và phiếu thay thế.
  - Người lập phiếu không được tự phê duyệt phiếu của chính mình (Separation of Duties).

### 4.2. Vòng đời Lô nuôi (`LoNuoi`) `[KẾ THỪA]`
- **Khởi tạo & Mở lô**: Quản lý lập hồ sơ lô và phiếu `MO_LO`, Chủ trại duyệt. Hệ thống kiểm tra: Chuồng tại thời điểm đó chưa có lô nào đang hoạt động; Số lượng heo mở đàn không vượt quá sức chứa chuồng (`SucChuaTaiMo`).
- **Giai đoạn nuôi**: Diễn ra các hoạt động chăm sóc, cấp cám, cân mẫu, kiểm đếm.
- **Xuất bán**: Giảm đàn dần qua các đợt xuất bán được Chủ trại duyệt.
- **Kết thúc lô**: Quản lý đề xuất, Chủ trại duyệt khi thỏa mãn đồng thời:
  1. Số đàn hiện tại bằng `0`.
  2. Toàn bộ hồ sơ nhật ký và phiếu nghiệp vụ liên quan đã ở trạng thái `CHINH_THUC`, không còn phiếu nào ở trạng thái chờ duyệt hoặc chênh lệch kiểm đếm chưa xử lý.
- **Mở lại lô (`MO_LAI_LO`)**: Chỉ dùng khi có quyết định sửa đổi do Chủ trại duyệt nhằm giải quyết sai sót; mở lại không được làm tăng số đàn và phải đảm bảo chuồng đó chưa được mở lô mới.
- Mỗi lô có tối đa một đề xuất vòng đời đang chờ duyệt. Phiếu đề xuất và quyết định được lưu trong hồ sơ lô. Khi duyệt kết thúc, hệ thống kiểm tra lại tồn đàn, phiếu chưa hoàn tất, kiểm đếm và các nhật ký chưa chốt. Khi duyệt mở lại, tất cả chuồng của lô phải còn hoạt động và chưa có lô khác đang sử dụng.

### 4.3. Cơ chế Sổ phát sinh số đàn & Kiểm soát xuất bán `[KẾ THỪA]`
- **Công thức tính số đàn tại thời điểm $t$**:
  $$Số\_đàn(t) = \sum Mở\_đàn(t) - \sum Chết(t) - \sum Xuất\_bán(t) + \sum Bút\_toán\_đảo(t)$$
- **Quy tắc bất biến**:
  - Không lưu số dư cố định vào bảng `LoNuoi` để tránh ghi đè.
  - Số dư tại bất kỳ mốc thời gian $t$ nào bị ảnh hưởng **không bao giờ được phép âm** ($\ge 0$).
  - Giao dịch xuất bán phải được khóa theo Lô (`lock` / transaction isolation level phù hợp) để xử lý tình huống 2 người duyệt xuất bán đồng thời.

---

## PHẦN 5: MÔ HÌNH DỮ LIỆU ĐỀ XUẤT VÀ GIẢI THÍCH CHI TIẾT

Cấu trúc cơ sở dữ liệu được kế thừa từ mô hình 17 bảng logic của nhóm và được bổ sung theo các nghiệp vụ triển khai.

**Phạm vi đánh giá 3NF** là các bảng nghiệp vụ của PigFarmAI, gồm lô nuôi, phiếu nghiệp vụ, sổ phát sinh, nhật ký và kế hoạch cám. Các bảng `AspNet*` do ASP.NET Identity quản lý thuộc phần hạ tầng tài khoản, xác thực và phân quyền. Kết luận 3NF của phần nghiệp vụ áp dụng trong phạm vi này.

Trong `AspNetUsers`, `Email` lưu địa chỉ email của tài khoản. Identity tạo và lưu `NormalizedEmail` từ `Email` để tra cứu theo dạng chuẩn qua chỉ mục `EmailIndex`. Chẳng hạn, địa chỉ `Minh@example.com` được tra cứu ở dạng `MINH@EXAMPLE.COM`. Luồng đăng nhập và khôi phục mật khẩu sử dụng cơ chế này. Khi đánh giá toàn bộ schema SQL Server theo 3NF nghiêm ngặt, đây là một ngoại lệ có chủ đích phục vụ tra cứu.

```mermaid
erDiagram
    NguoiDung ||--o{ PhanCong : "thực hiện"
    NguoiDung ||--o{ PhieuNghiepVu : "lập/duyệt"
    NguoiDung ||--o{ LichSuXuLy : "ghi nhận"
    NguoiDung ||--o{ LichSuHoiDapAI : "hỏi đáp"
    VaiTro ||--o{ NguoiDung : "phân quyền"

    Chuong ||--o{ LoNuoi : "chứa"
    LoNuoi ||--o{ PhanCong : "được phân công"
    LoNuoi ||--o{ NhatKyNgay : "theo dõi ngày"
    LoNuoi ||--o{ PhieuNghiepVu : "phát sinh phiếu"
    LoNuoi ||--o{ KyKhoa : "khóa theo tháng"

    PhieuNghiepVu ||--o{ ChiTietGhiNhan : "chứa chi tiết"
    PhieuNghiepVu ||--o{ ChiTietCanMau : "chứa chi tiết cân"
    PhieuNghiepVu ||--o| PhieuDieuChinh : "liên kết phiếu điều chỉnh"
    PhieuNghiepVu ||--o{ PhieuDieuChinh : "phiếu gốc"
    PhieuNghiepVu ||--o{ TepDinhKem : "đính kèm"
    PhieuNghiepVu ||--o{ SoPhatSinh : "căn cứ ghi sổ"
    PhieuNghiepVu ||--o{ LichSuXuLy : "truy vết"

    SoPhatSinh ||--o| ButToanGoc : "chi tiết ghi gốc"
    SoPhatSinh ||--o| ButToanDao : "chi tiết ghi đảo"
    ChiTietGhiNhan ||--o| ButToanGoc : "nguồn ghi sổ"
    ButToanGoc ||--o| ButToanDao : "được đảo"

    DotNhapExcel ||--o{ PhieuNghiepVu : "nguồn nhập"
```

### 5.1. Bảng 1: `NguoiDung` (Người dùng hệ thống)
- **Mục đích**: Lưu thông tin tài khoản người dùng, tích hợp với ASP.NET Core Identity.
- **Các trường chính**:
  - `NguoiDungId` (nvarchar(450), PK): Khóa chính, tương thích `AspNetUsers.Id`.
  - `VaiTroId` (nvarchar(450), FK → `VaiTro`): Khóa ngoại chỉ định vai trò nghiệp vụ.
  - `TenDangNhap` (nvarchar(256), UK): Tên đăng nhập.
  - `HoTen` (nvarchar(150)): Họ tên đầy đủ.
  - `DangHoatDong` (bit): Trạng thái tài khoản (1: Đang hoạt động, 0: Đã khóa).

### 5.2. Bảng 2: `VaiTro` (Vai trò người dùng)
- **Mục đích**: Định nghĩa 4 nhóm quyền cố định của hệ thống.
- **Các trường chính**:
  - `VaiTroId` (nvarchar(450), PK): Khóa chính, tương thích `AspNetRoles.Id`.
  - `MaVaiTro` (varchar(30), UK): Mã vai trò (`ADMIN`, `CHUTRAI`, `QUANLY`, `NHANVIEN`).
  - `TenVaiTro` (nvarchar(150)): Tên hiển thị của vai trò.

### 5.3. Bảng 3: `Chuong` (Hạ tầng Chuồng trại)
- **Mục đích**: Quản lý cơ sở vật chất các dãy chuồng, ô chuồng.
- **Các trường chính**:
  - `ChuongId` (bigint, PK, Identity): Mã định danh chuồng.
  - `MaChuong` (nvarchar(50), UK): Mã chuồng (VD: `CH-A1`, `CH-B2`).
  - `TenChuong` (nvarchar(150)): Tên gọi chuồng.
  - `SucChua` (int): Sức chứa tối đa (con). Ràng buộc `SucChua > 0`.
  - `DangHoatDong` (bit): Trạng thái chuồng.

### 5.4. Bảng 4: `LoNuoi` (Lô nuôi heo)
- **Mục đích**: Nhận diện một đợt nuôi heo thịt tại một chuồng suốt vòng đời.
- **Các trường chính**:
  - `LoId` (bigint, PK, Identity): Mã định danh lô.
  - `ChuongId` (bigint, FK → `Chuong`): Chuồng nuôi lô này.
  - `MaLo` (nvarchar(50), UK): Mã định danh nghiệp vụ (VD: `LO-2026-01`).
  - `GhiChu` (nvarchar(1000), Nullable): Ghi chú về giống heo, nguồn gốc.
- **Quy tắc**: Không lưu trường "Số lượng hiện tại" để tránh sai lệch; số lượng suy ra từ Sổ phát sinh.

### 5.5. Bảng 5: `PhanCong` (Phân công nhân sự phụ trách)
- **Mục đích**: Ghi nhận trách nhiệm quản lý/chăm sóc lô theo khoảng thời gian `[TuLuc, DenLuc)`.
- **Các trường chính**:
  - `PhanCongId` (bigint, PK, Identity).
  - `LoId` (bigint, FK → `LoNuoi`).
  - `NguoiDungId` (nvarchar(450), FK → `NguoiDung`).
  - `TuLuc` (datetime2(3)): Thời điểm bắt đầu phụ trách.
  - `DenLuc` (datetime2(3), Nullable): Thời điểm kết thúc (NULL = đang phụ trách).
- **Quy tắc**: Bàn giao công việc bằng cách chốt `DenLuc` dòng cũ và tạo dòng phân công mới.

### 5.6. Bảng 6: `NhatKyNgay` (Theo dõi chốt nhật ký theo ngày)
- **Mục đích**: Kiểm soát mức độ đầy đủ của việc ghi chép hằng ngày của từng lô.
- **Các trường chính**:
  - `NhatKyId` (bigint, PK, Identity).
  - `LoId` (bigint, FK → `LoNuoi`).
  - `Ngay` (date): Ngày theo dõi. `UNIQUE(LoId, Ngay)`.
  - `DaKiemTraCam` (bit): Đã kiểm tra lượng thức ăn cấp (1: Đã kiểm tra, 0: Chưa).
  - `DaKiemTraChet` (bit): Đã kiểm tra phát sinh heo chết.
  - `DaKiemTraQuanSat` (bit): Đã kiểm tra quan sát sức khỏe.
  - `NguoiChotId` (nvarchar(450), FK → `NguoiDung`, Nullable): Quản lý chốt ngày.
  - `ChotLuc` (datetime2(3), Nullable): Thời điểm chốt ngày.
- **Ý nghĩa**: Giúp phân biệt rõ ràng giữa "Ngày không có heo chết (chết = 0)" và "Ngày quên chưa nhập số liệu".

### 5.7. Bảng 7: `PhieuNghiepVu` (Phiếu nghiệp vụ chăn nuôi tổng quát)
- **Mục đích**: Bảng đầu phiếu cho mọi phát sinh: Mở lô, Chăm sóc, Cân mẫu, Kiểm đếm, Xuất bán, Điều chỉnh, Kết thúc lô.
- **Các trường chính**:
  - `PhieuId` (bigint, PK, Identity).
  - `MaPhieu` (nvarchar(50), UK): Mã phiếu (VD: `PK-CS-001`, `PK-XB-002`).
  - `LoGocId` (bigint, FK → `LoNuoi`, Nullable): Lô của phiếu thường. Phiếu điều chỉnh để trống trường này.
  - `LoId` (bigint, tính khi đọc): Lấy từ `LoGocId` hoặc suy ra theo chuỗi phiếu gốc.
  - `NguoiLapId` (nvarchar(450), FK → `NguoiDung`): Người tạo phiếu.
  - `DotNhapId` (bigint, FK → `DotNhapExcel`, Nullable): Đợt nhập nếu tạo từ Excel.
  - `NguoiXacNhanId` (nvarchar(450), FK → `NguoiDung`, Nullable): Người phê duyệt.
  - `XacNhanLuc` (datetime2(3), Nullable): Thời điểm phê duyệt.
  - `LoaiPhieu` (varchar(30)): `MO_LO`, `CHAM_SOC`, `CAN_MAU`, `KIEM_DEM`, `XUAT_BAN`, `DIEU_CHINH`, `KET_THUC_LO`, `MO_LAI_LO`.
  - `TaoLuc` (datetime2(3)): Thời điểm tạo phiếu.
  - `TrangThai` (varchar(30)): `NHAP`, `CHO_XAC_NHAN`, `CHINH_THUC`, `TRA_LAI`, `HUY`.
  - `RequestKey` (uniqueidentifier, UK): Chống gửi lặp yêu cầu tạo phiếu (Idempotency).
  - `RowVersion` (rowversion): Khóa lạc quan chống xung đột sửa đồng thời (Optimistic Concurrency).
  - `BenNhan` (nvarchar(200), Nullable): Đơn vị thu mua khi xuất bán.
  - `SoChungTu` (nvarchar(100), Nullable): Số hóa đơn/chứng từ giấy kèm theo.
  - `ThoiDiemThucHien` (datetime2(3), Nullable): Giờ cân thực tế hoặc ngày kết thúc lô.
  - `PhuongPhap` (nvarchar(1000), Nullable): Phương pháp chọn mẫu cân / kiểm đếm.
  - `SucChuaTaiMo` (int, Nullable): Sức chứa chuồng ghi nhận tại thời điểm mở lô.

### 5.8. Bảng 8: `ChiTietGhiNhan` (Dòng chi tiết ghi nhận nghiệp vụ)
- **Mục đích**: Nguồn chi tiết của mở đàn, chăm sóc, kiểm đếm và xuất bán.
- **Các trường chính**:
  - `ChiTietId` (bigint, PK, Identity).
  - `PhieuId` (bigint, FK → `PhieuNghiepVu`).
  - `STT` (int): Thứ tự dòng trong phiếu. `UNIQUE(PhieuId, STT)`.
  - `LoaiGhiNhan` (varchar(30)):
    - `MO_DAN`: Tăng số đàn mở lô (SoCon > 0).
    - `CAM`: Lượng cám cấp (SoKg > 0).
    - `CHET`: Heo chết ghi giảm đàn (SoCon > 0).
    - `QUAN_SAT`: Ghi nhận quan sát về tình trạng và hoạt động của đàn.
    - `KIEM_DEM`: Số heo đếm thực tế (SoCon $\ge$ 0).
    - `XUAT_DAN`: Heo xuất bán ghi giảm đàn (SoCon > 0).
  - `PhatSinhLuc` (datetime2(3)): Thời điểm thực tế phát sinh sự việc.
  - `SoCon` (int, Nullable).
  - `SoKg` (decimal(12,3), Nullable).
  - `NoiDung` (nvarchar(1000), Nullable): Nội dung quan sát hoặc ghi chú nghiệp vụ.

### 5.9. Bảng 9: `ChiTietCanMau` (Chi tiết các nhóm cân mẫu)
- **Mục đích**: Lưu trữ kết quả cân từng nhóm heo mẫu để tính khối lượng trung bình.
- **Các trường chính**:
  - `ChiTietCanId` (bigint, PK, Identity).
  - `PhieuCanId` (bigint, FK → `PhieuNghiepVu`): Phải là phiếu loại `CAN_MAU`.
  - `STT` (int): Thứ tự đợt cân trong phiếu. `UNIQUE(PhieuCanId, STT)`.
  - `SoCon` (int): Số con trong nhóm cân (SoCon > 0).
  - `TongKg` (decimal(12,3)): Tổng khối lượng của nhóm cân (TongKg > 0).
- **Quy tắc tính**: Khối lượng trung bình = $\frac{\sum TongKg}{\sum SoCon}$, không lấy trung bình cộng đơn giản giữa các lần cân.

### 5.10. Bảng 10. `PhieuDieuChinhs`

- `PhieuId` là khóa chính và khóa ngoại đến phiếu điều chỉnh. `PhieuGocId` tham chiếu phiếu được điều chỉnh, có thể là một phiếu điều chỉnh trước đó.
- Liên kết trỏ đến phiếu tạo trước để ngăn chu trình. Ứng dụng ghi phiếu và liên kết trong cùng giao dịch. Quyền theo lô dùng mã lô suy ra từ chuỗi.
- Khóa ngoại lô đặt trên cột lưu `LoGocId`. Quan hệ EF qua cột tính `LoId` phục vụ truy vấn. Migration tạo khóa ngoại và chỉ mục SQL trên cột lưu.

### 5.11. Bảng 11: `SoPhatSinh` (Sổ phát sinh biến động số đàn)
- **Mục đích**: Bảng nhật ký ghi sổ chỉ thêm (Append-only Ledger) ghi nhận toàn bộ biến động tăng/giảm đàn.
- **Các trường chính**:
  - `ButToanId` (bigint, PK, Identity).
  - `PhieuCanCuId` (bigint, FK → `PhieuNghiepVu`): Phiếu làm căn cứ ghi sổ.
  - `GhiSoLuc` (datetime2(3)): Thời điểm hệ thống ghi vào sổ.
- Ứng dụng ghi phần chung và đúng một loại bút toán trong cùng giao dịch.
  - `ButToanGocs` dùng chung khóa `ButToanId` và tham chiếu duy nhất đến dòng chi tiết `ChiTietId`. Ngày phát sinh lấy từ dòng chi tiết.
  - `ButToanDaos` dùng chung khóa `ButToanId` và có khóa ngoại duy nhất `ButToanGocId` đến bút toán gốc. `PhatSinhLuc` lưu ngày giờ hiệu lực của lần đảo.

### 5.12. Bảng 12: `KyKhoa` (Khóa kỳ chăn nuôi theo tháng)
- **Mục đích**: Đóng sổ kỳ chăn nuôi theo tháng để bảo vệ tính toàn vẹn của dữ liệu quá khứ.
- **Các trường chính**:
  - `KyId` (bigint, PK, Identity).
  - `LoId` (bigint, FK → `LoNuoi`).
  - `Thang` (date): Ngày đầu tiên của tháng bị khóa (VD: `2026-11-01`). `UNIQUE(LoId, Thang)`.
  - `NguoiKhoaId` (nvarchar(450), FK → `NguoiDung`): Chủ trại thực hiện khóa.
  - `KhoaLuc` (datetime2(3)): Thời điểm khóa kỳ.

### 5.13. Bảng 13: `DotNhapExcel` (Theo dõi đợt nhập tệp Excel)
- **Mục đích**: Quản lý lịch sử và trạng thái của các đợt tải lên tệp Excel nhập lô và mở đàn.
- **Các trường chính**:
  - `DotNhapId` (bigint, PK, Identity).
  - `NguoiNhapId` (nvarchar(450), FK → `NguoiDung`).
  - `NhapLuc` (datetime2(3)).
  - `TenTep` (nvarchar(255)): Tên file tải lên ban đầu.
  - `ObjectKey` (varchar(200), UK): Khóa lưu trữ file an toàn trên server.
  - `TrangThai` (varchar(30)): `DANG_XU_LY`, `HOAN_TAT`, `MOT_PHAN`, `THAT_BAI`.

### 5.14. Bảng 14: `TepDinhKem` (Quản lý tệp chứng từ đính kèm phiếu)
- **Mục đích**: Lưu trữ thông tin chứng từ hóa đơn, ảnh chụp phiếu cân, biên bản xác nhận gắn với phiếu nghiệp vụ.
- **Các trường chính**:
  - `TepId` (uniqueidentifier, PK).
  - `PhieuId` (bigint, FK → `PhieuNghiepVu`).
  - `TenTep` (nvarchar(180)).
  - `ContentType` (nvarchar(30)). Dung lượng được tính trực tiếp từ nội dung tệp khi truy vấn.
  - `TaiLenLuc` (datetime2).
  - `NoiDung` (varbinary(max)), đọc qua controller kiểm tra quyền phiếu.
  - Người tải lên và người xóa được ghi trong nhật ký xử lý của phiếu.

### 5.15. Bảng 15: `LichSuXuLy` (Nhật ký kiểm toán hệ thống - Audit Trail)
- **Mục đích**: Lưu vết toàn bộ các thao tác nghiệp vụ, ai làm gì, vào thời điểm nào, giá trị trước và sau khi thay đổi.
- **Các trường chính**:
  - `LichSuId` (bigint, PK, Identity).
  - `NguoiDungId` (nvarchar(450), FK → `NguoiDung`).
  - `PhieuId` (bigint, FK → `PhieuNghiepVu`, Nullable).
  - `ThoiDiem` (datetime2(3)): Thời điểm thao tác.
  - `HanhDong` (varchar(50)): `TAO_MOI`, `GUI_DUYET`, `PHE_DUYET`, `TRA_LAI`, `HUY`, `DIEU_CHINH`, `KHOA_KY`, `BAN_GIAO`.
  - `NoiDung` (nvarchar(1000)): Tóm tắt hành động.
  - `TruocJson` (nvarchar(max), Nullable): Dữ liệu trước thay đổi (JSON).
  - `SauJson` (nvarchar(max), Nullable): Dữ liệu sau thay đổi (JSON).

### 5.16. Bảng 16: `LichSuHoiDapAI` (Nhật ký hỏi đáp của trợ lý AI)
- **Mục đích**: Lưu từng lượt hỏi đáp thành công trong SQL Server theo tài khoản, chế độ và lô. Trang AI và widget dùng chung lịch sử. Người dùng có thể xóa lịch sử theo phạm vi đang chọn.
- **Các trường chính**:
  - `Id` (bigint, PK, Identity).
  - `NguoiDungId` (nvarchar(450), FK → `NguoiDung`).
  - `LoId` (bigint, Nullable): Mã định danh lô được tra cứu.
  - `PhamVi` (nvarchar(12)): `CHUNG`, `MOT_LO`, `TOAN_TRAI`.
  - `KhoaQuyen` (nvarchar(64)): Dấu kiểm tra vai trò và tập lô tại thời điểm trả lời. Máy chủ đối chiếu lại khi đọc lịch sử.
  - `CauHoi` (nvarchar(2000)) và `TraLoi` (nvarchar(max)).
  - `NguonHoiDapAIs` lưu một dòng cho mỗi nguồn với khóa `(LichSuId, ThuTu)`. Các cột `MaLoKhiTraLoi`, `MaPhieuKhiTraLoi`, `TrangThaiPhieuKhiTraLoi` và `TrangThaiNhatKyKhiTraLoi` ghi dữ liệu đã hiển thị tại thời điểm trả lời. Mã phiếu và ID phiếu để trống khi vai trò không có quyền xem phiếu. Đổi mã lô hoặc điều chỉnh phiếu về sau vẫn giữ nguyên nguồn trong lịch sử. Xóa lịch sử sẽ xóa các nguồn của câu trả lời đó.
  - `TaoLuc` (datetimeoffset): Thời điểm lưu phản hồi.

### 5.17. Bảng 17: `AIUsageEvent` (Theo dõi mức sử dụng token & hiệu năng AI)
- **Mục đích**: Giám sát kỹ thuật từng lượt gọi API AI, chi phí token và thời gian phản hồi.
- **Các trường chính**:
  - `EventId` (bigint, PK, Identity).
  - `ThoiDiem` (datetime2(3)).
  - `Model`: Tên mô hình OpenAI đã được gọi.
  - `DurationMs` (int): Thời gian gọi API (mili-giây).
  - `InputTokens` (int, Nullable): Số lượng prompt tokens.
  - `OutputTokens` (int, Nullable): Số lượng completion tokens.
  - `TrangThai` (varchar(20)): `SUCCESS`, `ERROR`, `TIMEOUT`.
  - `MaLoi` (varchar(100), Nullable): Mã lỗi nếu thất bại.

---

### 5.18. Kế hoạch cám tháng và phân bổ tuần

- `KeHoachCams` lưu hạn mức tháng và thông tin lần cập nhật, phân chia gần nhất. Khóa chính là `KeHoachId`. Cặp `(LoId, Thang)` là khóa ứng viên.
- `KeHoachCamTuans` lưu `SoKg` theo khóa ghép `(KeHoachId, TuanSo)`. Tuần từ 1 đến 4, số kg không âm. Tuần chưa phân bổ chưa có dòng, tuần phân bổ 0 kg có dòng riêng.
- `NguoiCapNhatId` và `NguoiPhanChiaId` tham chiếu tài khoản thực hiện. `TenKhiCapNhat` và `TenKhiPhanChia` ghi tên hiển thị tại thời điểm thao tác. Các bản ghi cũ thiếu ID vẫn giữ tên đã lưu.
- Thao tác phân bổ cập nhật kế hoạch và các dòng tuần trong cùng giao dịch. Phiên bản của kế hoạch tháng kiểm soát ghi đồng thời và ứng dụng kiểm tra kỳ khóa.

---

## PHẦN 6: THIẾT KẾ TRỢ LÝ AI (AI ASSISTANT)

Trợ lý AI là một điểm sáng công nghệ cốt lõi của đề tài, được thiết kế theo mô hình **AI đồng hành kiểm chứng (Verified Companion AI)**, tuân thủ nguyên tắc an toàn thông tin và kiểm soát dữ liệu `[KẾ THỪA & BỔ SUNG]`.

```mermaid
flowchart TD
    User["Người dùng gửi câu hỏi"] --> Server["Backend ASP.NET Core MVC"]
    Server --> AuthCheck{"1. Xác thực & Lấy User Context (Role + Lô phân công)"}
    
    AuthCheck --> IntentCheck{"2. Phân loại ý định (Intent Recognition)"}
    
    IntentCheck -- "Hỏi kỹ thuật chăn nuôi" --> KnowledgeBranch["Chế độ Kiến thức (Domain Knowledge)<br/>- Chăm sóc hằng ngày<br/>- Khẩu phần và theo dõi tăng trọng"]
    
    IntentCheck -- "Tra cứu số liệu trang trại" --> QueryBranch["Chế độ Tra cứu Dữ liệu (Structured Data Tools)<br/>- Xác thực quyền truy cập Lô<br/>- Gọi Service lấy số liệu chính thức"]
    
    KnowledgeBranch --> OpenAI["Gọi OpenAI API"]
    QueryBranch --> DBQuery["Truy vấn SQL Server (EF Core Services)<br/>- Chỉ đọc dữ liệu CHINH_THUC<br/>- Kèm cờ kiểm tra NhatKyNgay"]
    
    DBQuery --> OpenAI
    OpenAI --> ResponseFormatter["Hiển thị câu trả lời và nguồn tiêu biểu do backend xác định"]
    ResponseFormatter --> AuditLog["Lưu lịch sử cá nhân và ghi thống kê sử dụng AI"]
    AuditLog --> UserReturn["Hiển thị câu trả lời cho người dùng"]
```

### 6.1. Hai chế độ hoạt động của Trợ lý AI

#### Chế độ 1: Hỏi đáp kiến thức chăn nuôi (General Knowledge QA)
- Giải đáp câu hỏi về khẩu phần theo giai đoạn nuôi, chăm sóc hằng ngày, cân mẫu và theo dõi tăng trọng.

#### Chế độ 2: Tra cứu số liệu vận hành trang trại (Data Retrieval QA)
- Trả lời các câu hỏi về tình hình thực tế của trang trại:
  - *"Lô LO-2026-01 hiện còn bao nhiêu con?"*
  - *"Tuần qua lô chuồng A2 đã cấp bao nhiêu kg cám?"*
  - *"Những ngày nào trong tháng này còn thiếu nhật ký chăm sóc?"*
  - *"Khối lượng trung bình đợt cân gần nhất của lô 01 là bao nhiêu?"*

### 6.2. Các quy tắc an toàn và kiểm soát bảo mật AI
1. **Kiểm soát quyền truy cập trước khi gọi AI (Authorization-first)**:
   - Server trích xuất `NguoiDungId`, `VaiTro` và danh sách `LoId` mà người dùng đang được phân công hợp lệ tại thời điểm hiện tại.
   - Nếu Nhân viên hỏi về một lô mà mình **không phụ trách** → Hệ thống từ chối ngay lập tức: *"Bạn không có quyền truy cập dữ liệu của lô nuôi này."*
   - Khi tổng hợp dữ liệu trang trại, backend chỉ dùng các lô đang hoạt động trong phạm vi đọc của tài khoản. Chủ trại có phạm vi toàn trại.
2. **Không cho phép AI sinh SQL tùy ý (No Direct Dynamic SQL Generation)**:
   - Backend dùng truy vấn EF Core có điều kiện phân quyền để dựng ngữ cảnh. Trợ lý nhận số liệu đã tổng hợp qua OpenAI API.
3. **Cơ chế trích dẫn nguồn bắt buộc (Evidence Citations)**:
   - Giao diện hiển thị nguồn tiêu biểu gồm mã lô, ngày phát sinh, trạng thái phiếu và trạng thái nhật ký. Mã phiếu và liên kết chỉ xuất hiện với người có quyền xem phiếu. Các trường hợp còn lại dùng liên kết đến Sổ phát sinh của lô.
   - Nếu nguồn có ngày chưa chốt hoặc thiếu nhật ký, giao diện hiển thị cảnh báo số liệu có thể thay đổi.
4. **Cơ chế chống bịa đặt (Anti-Hallucination)**:
   - Khi dữ liệu không tồn tại trong hệ thống (chưa nhập, chưa cân mẫu, ngoài khoảng thời gian nuôi), AI phải trả lời rõ ràng: *"Hệ thống không tìm thấy dữ liệu về ... trong khoảng thời gian yêu cầu."* Tuyệt đối không được tự suy đoán hoặc làm tròn số liệu.
5. **Quyền hạn chỉ đọc tuyệt đối (Read-Only)**:
   - Trợ lý AI không có bất kỳ công cụ hoặc quyền hạn nào để tạo phiếu, sửa phiếu, xóa dữ liệu hay phê duyệt nghiệp vụ. Mọi thao tác thay đổi trạng thái bắt buộc người dùng phải thực hiện trực tiếp trên giao diện màn hình nghiệp vụ.

---

## PHẦN 7: YÊU CẦU BẢO MẬT, KIỂM THỬ VÀ TIÊU CHÍ NGHIỆM THU

### 7.1. Yêu cầu bảo mật
- **Bảo vệ mật khẩu & Secrets**: ASP.NET Core Identity lưu mật khẩu dưới dạng băm. Chuỗi kết nối database và khóa OpenAI được cung cấp qua cấu hình riêng của môi trường.
- **Bảo mật giao dịch web**:
  - Chống giả mạo yêu cầu chéo trang (`[ValidateAntiForgeryToken]` / CSRF token) trên tất cả các form gửi dữ liệu POST/PUT/DELETE.
  - Chống XSS bằng cơ chế tự động mã hóa HTML của Razor View Engine.
  - Chống lỗi tải file mã độc: Kiểm tra phần mở rộng file (chỉ cho phép `.pdf`, `.jpg`, `.jpeg`, `.png`, `.xlsx`), kiểm tra Content-Type thực tế, giới hạn kích thước $\le 10\text{ MB}$, lưu trữ bằng `ObjectKey` ngẫu nhiên thay vì tên gốc.

### 7.2. Kế hoạch kiểm thử (Test Plan)
Hệ thống sẽ được kiểm thử thông qua 12 ca kiểm thử kịch bản trọng yếu (Critical Test Cases) `[KẾ THỪA & BỔ SUNG]`:

| Mã TC | Kịch bản kiểm thử | Hành vi kỳ vọng của hệ thống |
| :--- | :--- | :--- |
| **TC-01** | Mở lô mới vào chuồng đang có một lô khác đang hoạt động | **Từ chối**: Báo lỗi chuồng đang nuôi, không cho phép chồng lấn thời gian. |
| **TC-02** | Mở lô với số lượng heo lớn hơn sức chứa của chuồng | **Từ chối**: Báo lỗi vượt quá sức chứa thiết kế của chuồng. |
| **TC-03** | Bàn giao nhân viên chăm sóc giữa chừng | Dòng phân công cũ đóng `DenLuc = Now`; dòng mới được tạo với `TuLuc = Now`. |
| **TC-04** | Nhập nhật ký có dòng heo chết nhưng không có cám | Hệ thống chấp nhận; đánh dấu cờ chết, cờ cám vẫn là 0 nếu chưa xác nhận kiểm tra. |
| **TC-05** | Nhập cùng 1 tệp Excel lô nuôi 2 lần liên tiếp | Phát hiện mã lô trùng và tránh tạo lại lô hoặc phiếu mở đàn. |
| **TC-06** | Nhân viên tự phê duyệt phiếu do chính mình lập | **Chặn ở Backend**: Báo lỗi 403 Forbidden; chỉ Quản lý/Chủ trại mới có quyền duyệt. |
| **TC-07** | Quản lý duyệt xuất bán heo vượt quá số lượng hiện có | **Từ chối**: Báo lỗi không đủ số đàn để xuất bán. |
| **TC-08** | Hai người duyệt đồng thời 2 phiếu xuất (Tổng 2 phiếu > Số đàn còn lại) | **Transaction Isolation**: Phiếu thứ nhất thành công, phiếu thứ hai bị từ chối do số dư không đủ. |
| **TC-09** | Nhập muộn một phiếu heo chết của 3 ngày trước | Tính toán lại số đàn lũy kế từ 3 ngày trước đến hiện tại; kiểm tra không âm ở mọi mốc. |
| **TC-10** | Lập phiếu điều chỉnh giảm số lượng heo chết đã duyệt | Tạo bút toán đảo hoàn lại số heo chết, tạo phiếu thay thế mới; lưu đầy đủ lịch sử. |
| **TC-11** | Cố tình tạo phiếu mới vào một tháng đã bị Khóa kỳ (`KyKhoa`) | **Từ chối**: Kỳ đã bị khóa bởi Chủ trại, chỉ được phép sửa qua quy trình Điều chỉnh. |
| **TC-12** | Nhân viên hỏi AI số liệu của một Lô mình không phụ trách | **Từ chối**: AI thông báo người dùng không có quyền truy cập dữ liệu của lô này. |

### 7.3. Tiêu chí nghiệm thu (KPIs) `[KẾ THỪA]`
- **KPI-01 (Thời gian lập báo cáo)**: Giảm $\ge 50\%$ thời gian tổng hợp so với phương pháp thủ công.
- **KPI-02 (Thời gian tra cứu)**: Giảm $\ge 60\%$ thời gian tìm kiếm chứng từ và lịch sử phân công.
- **KPI-03 (Chốt nhật ký đúng hạn)**: Đạt $\ge 95\%$ trên bộ dữ liệu kiểm thử chuẩn.
- **KPI-04 (Chặn vi phạm toàn vẹn dữ liệu)**: Đạt **100%** đối với các lỗi làm âm đàn, nhập trùng hoặc vượt quyền.
- **KPI-05 (Độ chính xác AI)**: Đạt $\ge 90\%$ trên bộ test case câu hỏi chuẩn có đáp án đối chiếu; **0%** trường hợp bịa đặt số liệu.
- **KPI-06 (Tính truy vết lịch sử)**: Đạt **100%** các thao tác trọng yếu có lưu vết người thực hiện, thời điểm và nội dung thay đổi trong `LichSuXuLy`.

---

## PHẦN 8: LỘ TRÌNH TRIỂN KHAI TỪNG MODULE (ROADMAP 10 TUẦN)

Kế hoạch triển khai được ánh xạ trực tiếp từ Phiếu theo dõi tiến độ của 2 sinh viên Nguyễn Tấn An và Phạm Quang Vinh:

```mermaid
flowchart LR
    W1_3["Tuần 1-3: Khảo sát, Nghiệp vụ, 3NF"] --> W4["Tuần 4: Khởi tạo Solution, SQL, EF Core"]
    W4 --> W5["Tuần 5: Xác thực Identity & Chuồng, Lô, Phân công"]
    W5 --> W6["Tuần 6: Chăm sóc, Excel, Duyệt phiếu & Xuất bán"]
    W6 --> W7["Tuần 7: Sổ phát sinh, Báo cáo & Trợ lý AI"]
    W7 --> W8["Tuần 8: Nhập muộn, Điều chỉnh, Khóa kỳ & Test đồng thời"]
    W8 --> W9_10["Tuần 9-10: Đánh giá KPI, Báo cáo đồ án & Bảo vệ"]
```

| Giai đoạn | Tuần lễ | Nội dung công việc chi tiết | Sản phẩm bàn giao |
| :---: | :---: | :--- | :--- |
| **Giai đoạn 1** | Tuần 1 – 3 *(Đã qua)* | Khảo sát bài toán trang trại heo thịt; chuẩn hóa 12 quy tắc nghiệp vụ (BR-01 → BR-12) & 6 KPI; thiết kế mô hình thực thể 17 bảng đạt chuẩn 3NF. | Báo cáo Tuần 1, 2, 3; Sơ đồ ERD; Thuyết minh 3NF. |
| **Giai đoạn 2** *(Hiện tại)* | Tuần 4 *(02/11 – 08/11)* | Khởi tạo solution `PigFarmAI`, project `PigFarmAI.Web`, kết nối SQL Server qua User Secrets, vá lỗi bảo mật PKCS, lập đặc tả hệ thống hoàn chỉnh `DAC_TA_HE_THONG.md`. | Khung dự án MVC .NET 10, kết nối SQL Server thành công; Bản đặc tả hệ thống. |
| **Giai đoạn 3** | Tuần 5 *(09/11 – 15/11)* | Triển khai Domain Entities, DbContext Fluent API, Migration SQL Server; Module xác thực ASP.NET Core Identity & phân quyền 4 vai trò; Màn hình Quản lý Chuồng trại, Lô nuôi, Mở lô và Phân công nhân viên. | Đăng nhập/phân quyền hoạt động; CRUD Chuồng, Lô, Mở lô và Phân công. |
| **Giai đoạn 4** | Tuần 6 *(16/11 – 22/11)* | Xây dựng Module Chăm sóc hằng ngày (Cám, Chết, Quan sát); Bảng theo dõi chốt nhật ký ngày (`NhatKyNgay`); Nhập lô và mở đàn từ Excel; Luồng duyệt phiếu; Module Xuất bán heo với Transaction Locking chống âm đàn. | Nhật ký hoạt động đầy đủ; nhập Excel thành công; duyệt xuất bán an toàn. |
| **Giai đoạn 5** | Tuần 7 *(23/11 – 29/11)* | Xây dựng Sổ phát sinh số đàn (`SoPhatSinh`), dashboard, báo cáo số đàn và thức ăn. Tích hợp trợ lý OpenAI với quyền truy cập theo lô, lịch sử cá nhân và nguồn số liệu do backend xác định. | Dashboard hiển thị. Trợ lý AI trả lời theo phạm vi và hiển thị nguồn dẫn chứng. |
| **Giai đoạn 6** | Tuần 8 *(30/11 – 06/12)* | Xử lý các ca nâng cao: Nhập muộn, Yêu cầu điều chỉnh số liệu (Bút toán đảo), Khóa kỳ chăn nuôi theo tháng; Kiểm thử tích hợp và kiểm thử đồng thời (Concurrency Test). | Nghiệp vụ điều chỉnh và khóa kỳ hoàn thiện; pass toàn bộ 12 test case. |
| **Giai đoạn 7** | Tuần 9 – 10 *(07/12 – 20/12)* | Đo lường thực nghiệm 6 chỉ số KPI; tinh chỉnh giao diện UI/UX; hoàn thiện Báo cáo đồ án tốt nghiệp, quay video demo và slide bảo vệ trước Hội đồng. | Báo cáo chính thức, mã nguồn đóng gói, sẵn sàng bảo vệ đồ án. |

---

## PHẦN 9: ĐẶC TẢ CHI TIẾT VÀ QUYẾT ĐỊNH THIẾT KẾ MODULE 1 (VAI TRÒ, CHUỒNG, LÔ VÀ PHÂN CÔNG)

### 9.1. Phạm vi thực hiện của Module 1
Module 1 tập trung thiết lập nền tảng quản trị và cấu trúc tổ chức không gian chăn nuôi:
1. **Quản lý vai trò (Roles)**: Cấu hình 4 role `ADMIN`, `CHUTRAI`, `QUANLY`, `NHANVIEN` trong ASP.NET Core Identity; tự động seed role khi ứng dụng khởi chạy nếu chưa tồn tại (chạy lại an toàn, không tạo trùng).
2. **Quản lý chuồng trại (`Chuong`)**: Thiết lập danh mục chuồng, mã chuồng duy nhất, sức chứa $S > 0$, trạng thái hoạt động.
3. **Quản lý hồ sơ lô nuôi (`LoNuoi`)**: Tạo hồ sơ lô gắn với chuồng, mã lô duy nhất, ghi chú; ở bước này **chưa làm tăng đàn**, chưa tạo phiếu mở đàn hay chăm sóc.
4. **Phân công nhân sự (`PhanCong`)**: Quản lý lịch sử phân công người dùng phụ trách lô nuôi theo khoảng thời gian; kiểm soát thời gian kết thúc sau bắt đầu, chống phân công chồng lấn thời gian.
5. **Giao diện Razor Views & Phân quyền Server**:
   - Chủ trại (`CHUTRAI`): Quản lý danh mục chuồng, lô và phân công Quản lý phụ trách lô.
   - Quản lý (`QUANLY`): Xem các lô mình được phân công phụ trách; thực hiện phân công Nhân viên chăm sóc vào lô của mình.
   - Nhân viên (`NHANVIEN`): Chỉ xem danh sách các lô mình đang hoặc đã được giao chăm sóc.
   - Quản trị viên (`ADMIN`): Quản lý tài khoản, gán vai trò; **không mặc định có quyền xem dữ liệu chăn nuôi**.

### 9.2. Phân biệt Yêu cầu có sẵn vs. Quyết định thiết kế & Giả định nghiệp vụ

| Thành phần | Yêu cầu có sẵn (From Source Docs) | Quyết định thiết kế & Giả định thực hiện (Module 1) | Căn cứ & Biện luận |
| :--- | :--- | :--- | :--- |
| **Mã định danh Chuong & LoNuoi** | `MaChuong`, `MaLo` phải duy nhất. | Ràng buộc `UNIQUE INDEX` trên cột `MaChuong` và `MaLo` ở mức CSDL và Server-side validation khi tạo/sửa. | Chống lỗi nhập trùng mã chuồng hoặc mã lô. |
| **Sức chứa chuồng** | `SucChua` phải lớn hơn 0. | Thêm `CHECK CONSTRAINT (SucChua > 0)` và `[Range(1, int.MaxValue)]` trong ViewModel. | Đảm bảo tính hợp lệ logic cơ sở hạ tầng. |
| **Khóa ngoại & Xóa dữ liệu** | Không xóa dây chuyền dữ liệu nghiệp vụ. | Thiết lập `DeleteBehavior.Restrict` cho toàn bộ liên kết `Chuong -> LoNuoi` và `LoNuoi -> PhanCong`. Chặn nút Xóa trên giao diện nếu đã có dữ liệu con, chuyển sang cơ chế chuyển trạng thái `DangHoatDong = false`. | Bảo vệ tính toàn vẹn và lịch sử kiểm toán của hệ thống. |
| **Thời gian phân công** | Phân công theo khoảng thời gian `[TuLuc, DenLuc)`. | Ràng buộc `DenLuc == null || DenLuc > TuLuc`. Kiểm tra chống chồng lấn thời gian (Overlapping intervals) trên cùng một `(LoId, NguoiDungId)` trước khi lưu. | Ngăn chặn việc cùng 1 người bị phân công 2 lần đè lên nhau trong cùng một lô tại cùng thời điểm. |
| **Bảo mật Seed Data** | Hỗ trợ 4 role; không tự cấp quyền công khai. | **Tuyệt đối không hardcode mật khẩu** hoặc tạo tài khoản mặc định có mật khẩu cố định vào mã nguồn. Khởi tạo sẵn 4 Role; cung cấp trang `/Admin/ManageRoles` cho tài khoản `ADMIN` gán vai trò cho người dùng đăng ký. | Tuân thủ nguyên tắc an toàn thông tin OWASP và chỉ đạo của đề tài. |
| **Quyền truy cập Admin** | `ADMIN` không mặc định có quyền xem dữ liệu chăn nuôi. | Controller `ChuongController`, `LoNuoiController`, `PhanCongController` phân quyền `[Authorize(Roles = "CHUTRAI,QUANLY,NHANVIEN")]`; riêng chức năng thêm/sửa/xóa giới hạn theo đúng thẩm quyền từng vai trò. | Giữ vững nguyên tắc Separation of Duties (Tách biệt quyền quản trị hệ thống và quyền nghiệp vụ). |

---

### KẾT LUẬN & ĐỀ XUẤT BƯỚC TIẾP THEO
Bản đặc tả hệ thống trên đã hệ thống hóa toàn bộ nghiệp vụ từ tài liệu ban đầu, đồng thời bổ sung các chuẩn hóa kỹ thuật cần thiết để dự án hoàn chỉnh, khả thi và vừa sức cho nhóm 2 sinh viên. 

Sau khi xem xét và chốt tài liệu đặc tả này, bước tiếp theo sẽ là **hiện thực hóa mô hình dữ liệu (Domain Entities & DbContext)** và áp migration SQL Server để bước vào Tuần 5 của tiến độ.

