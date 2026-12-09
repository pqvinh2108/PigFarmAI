# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- **Chủ trại (`CHUTRAI`):** Điều hành toàn trang trại, quản lý chuồng nuôi, hồ sơ lô, phân công Quản lý, phê duyệt phiếu trọng yếu (Mở đàn, Xuất bán, Điều chỉnh, hao hụt, cám tuần), khóa kỳ theo tháng và theo dõi báo cáo kỹ thuật (ADG, FCR, tồn đàn).
- **Quản lý (`QUANLY`):** Giám sát và điều phối ca trực các lô đang được phân công, phân công Nhân viên, lập và duyệt phiếu chăm sóc/cân mẫu/kiểm đếm theo nguyên tắc 4 mắt, phân bổ cám tuần và chốt nhật ký ngày.
- **Nhân viên (`NHANVIEN`):** Thực hiện công việc hằng ngày tại các lô trong phân công đang hiệu lực: ghi nhận cấp cám ngày, báo heo chết, quan sát sức khỏe, cân mẫu, kiểm đếm và gửi phiếu chờ duyệt.
- **Quản trị viên (`ADMIN`):** Quản trị tài khoản, cấp vai trò, đặt lại mật khẩu, khóa/mở khóa tài khoản, theo dõi nhật ký đăng nhập, thống kê sử dụng AI và cấu hình mô hình AI; tách biệt hoàn toàn với dữ liệu chăn nuôi.

## Product Purpose

PigFarmAI tập trung hóa toàn bộ hồ sơ vận hành trang trại heo thịt theo **chuồng, lô nuôi, người phụ trách và thời điểm phát sinh**, đảm bảo số liệu tồn đàn chính xác từ Sổ phát sinh bất biến, kiểm soát hao hụt và thức ăn theo 3 cấp (tháng → tuần → ngày), đồng thời hỗ trợ tra cứu và giải đáp số liệu thực tế qua Trợ lý AI chỉ đọc có nguồn đối chiếu.

## Positioning

Khác với sổ ghi chép rời rạc hoặc phần mềm nhập số tồn trực tiếp dễ sai lệch, PigFarmAI tính mọi biến động đàn từ **Sổ phát sinh bất biến** kết hợp **bút toán đảo (`DIEU_CHINH`)**, kiểm soát phân quyền **4 vai trò tách bạch (`ADMIN` không chạm dữ liệu đàn, nguyên tắc 4 mắt, phân công có thời hạn)** và tích hợp **Trợ lý AI chỉ đọc có nguồn kiểm chứng theo đúng phạm vi quyền của từng tài khoản**.

## Operating Context

- Môi trường vận hành trang trại heo thịt hằng ngày (máy tính văn phòng của Chủ trại/Quản lý/Admin và trình duyệt di động/máy tính bảng trong ca trực của Nhân viên).
- Chu trình nghiệp vụ thực tế: tạo chuồng trống → mở hồ sơ lô → lập & duyệt phiếu Mở đàn (`MO_LO`) → phân công Quản lý & Nhân viên → phân bổ định mức cám tháng/tuần → cấp cám, kiểm tra heo chết & quan sát sức khỏe hằng ngày → chốt nhật ký ngày → cân mẫu định kỳ (`CAN_MAU`) để tính ADG/FCR → kiểm đếm thực tế (`KIEM_DEM`) → xuất bán (`XUAT_BAN`) → khóa kỳ tháng (`KyKhoa`) & nghiệm thu lô.
- Hỗ trợ nhập lô hàng loạt từ Excel, đính kèm chứng từ PDF/JPG/PNG (tối đa 10 MB), xuất báo cáo CSV/Excel/PDF và thông báo thời gian thực (SSE).

## Capabilities and Constraints

- **Nền tảng kỹ thuật:** ASP.NET Core 10 MVC + Razor Pages, Entity Framework Core, SQL Server, ASP.NET Core Identity, Chart.js, OpenAI / Google Gemini API.
- **Ràng buộc nghiệp vụ bắt buộc:**
  - Một chuồng đang hoạt động chỉ nuôi tối đa 1 lô đang hoạt động tại một thời điểm (`BR-01`); mỗi lô chỉ mở đàn (`MO_LO`) 1 lần duy nhất.
  - Phiếu chính thức (`CHINH_THUC`) không được sửa/xóa trực tiếp — phải lập phiếu Điều chỉnh (`DIEU_CHINH`) có bút toán đảo và kiểm tra dòng thời gian không âm đàn.
  - Ngày đã chốt (`NhatKyNgay.ChotLuc != null`) và kỳ đã khóa (`KyKhoa`) chặn thao tác ghi cho đến khi mở lại hợp lệ có lý do kiểm toán.
  - Trợ lý AI chỉ đọc, không sửa/xóa/duyệt phiếu, không tiết lộ mật khẩu, OTP, khóa API hay dữ liệu ngoài phạm vi phân quyền.
- **Ngoài phạm vi sản phẩm:** Theo dõi từng cá thể bằng RFID, quản lý đàn giống/phả hệ, kế toán tài chính đầy đủ, quản lý kho chuyên sâu và tự động thu thập cảm biến IoT.

## Brand Commitments

- **Tên thương hiệu:** PigFarmAI (`Hệ thống quản lý trang trại heo thông minh`).
- **Ngôn ngữ giao diện:** Tiếng Việt rõ ràng, thuật ngữ đúng chuyên ngành chăn nuôi heo thịt (`Lô nuôi`, `Chuồng`, `Tồn đàn`, `Sổ phát sinh`, `Cân mẫu`, `ADG`, `FCR`, `Chốt ngày`, `Khóa kỳ`).

## Evidence on Hand

- Đặc tả hệ thống đầy đủ: `docs/DAC_TA_HE_THONG.md`.
- Hiến pháp kỹ thuật & phân quyền: `.specify/memory/constitution.md`.
- Bộ kiểm tra tự động (unit, SQL regression, HTTP workflow): `tests/PigFarmAI.Checks/`.
- Ảnh vận hành thực tế đã có sẵn: `src/PigFarmAI.Web/wwwroot/images/auth/farm-hero.jpg`, `src/PigFarmAI.Web/wwwroot/images/dashboard/manager-banner.jpg`, `src/PigFarmAI.Web/wwwroot/images/dashboard/staff-banner.jpg`.

## Product Principles

1. **Minh bạch sổ sách & truy vết đầy đủ:** Mọi con số tồn đàn, cám, hao hụt và phê duyệt đều phải có chứng từ gốc và lịch sử kiểm toán rõ ràng.
2. **Phân quyền chặt chẽ, không gây bẫy thao tác:** Giao diện chỉ hiển thị hành động đúng thẩm quyền và đúng phân công còn hiệu lực; máy chủ luôn kiểm tra lại ở mọi endpoint.
3. **Vận hành nhanh gọn theo ca trực:** Ưu tiên thao tác rõ ràng, ít bước lặp cho công việc lặp hằng ngày (cấp cám nhanh, nhật ký ngày, duyệt phiếu, mở chốt ngay khi cần).
4. **AI hỗ trợ có kiểm chứng:** Trợ lý AI bám sát số liệu thật từ máy chủ, luôn gắn nguồn đối chiếu và không bao giờ thay con người phê duyệt hay ghi sổ.

## Accessibility & Inclusion

- Hỗ trợ điều hướng bàn phím, nhãn `aria-label` / `role="alert"` tiếng Việt rõ ràng và tôn trọng tùy chọn `prefers-reduced-motion: reduce`.
- Tương thích màn hình desktop vận hành lẫn màn hình nhỏ (mobile/tablet) tại chuồng trại.
