# PigFarmAI — Hệ thống Quản lý Trang trại Heo Thông minh

**PigFarmAI** là hệ thống quản lý vận hành trang trại heo thịt theo **chuồng nuôi, lô nuôi, ca trực phân công và thời điểm phát sinh**. Mọi biến động đàn đều được hạch toán từ **Sổ phát sinh bất biến**, kết hợp kiểm soát thức ăn 3 cấp (tháng → tuần → ngày), quy trình phê duyệt 4 mắt và **Trợ lý AI chỉ đọc** có nguồn đối chiếu theo đúng phạm vi phân quyền.

---

## Tính năng nổi bật

- **Quản lý Chuồng & Lô nuôi:** Theo dõi sức chứa từng chuồng và tổng sức chứa toàn trại, bảo đảm quy tắc 1 chuồng chỉ nuôi tối đa 1 lô đang hoạt động (`BR-01`), hỗ trợ nhập lô hàng loạt từ Excel.
- **Sổ phát sinh bất biến & Quy trình phiếu nghiệp vụ:** Hỗ trợ đầy đủ phiếu Mở đàn (`MO_LO`), Chăm sóc hằng ngày (`CHAM_SOC`), Cân mẫu định kỳ (`CAN_MAU`), Kiểm đếm (`KIEM_DEM`), Xuất bán (`XUAT_BAN`) và Điều chỉnh bằng bút toán đảo (`DIEU_CHINH`) — không cho sửa/xóa trực tiếp chứng từ đã duyệt.
- **Phân công ca trực có thời hạn:** Phân công Quản lý và Nhân viên theo từng lô nuôi, có bàn giao trách nhiệm và giới hạn phạm vi thao tác theo phân công đang hiệu lực.
- **Kiểm soát thức ăn 3 cấp & Chốt sổ:** Lập kế hoạch cám tháng (Chủ trại) → phân bổ cám tuần (Quản lý) → ghi nhận cấp cám hằng ngày (Nhân viên), chốt nhật ký ngày (`NhatKyNgay`) và khóa kỳ tháng (`KyKhoa`) kèm mở chốt có lý do kiểm toán.
- **Cảnh báo dịch tễ & Thông báo thời gian thực (SSE):** Phát hiện đột biến heo chết trong 24 giờ, hỗ trợ ghi nhận đã báo thú y/xử lý sự cố, cập nhật thông báo chờ duyệt tức thời qua Server-Sent Events.
- **Báo cáo kỹ thuật & Chứng từ:** Tính tự động **Tồn đàn, Tỷ lệ sống, ADG (g/con/ngày), FCR (kg cám/kg tăng trọng)**; đính kèm chứng từ PDF/JPG/PNG (tối đa 10 MB); xuất báo cáo Excel/CSV/PDF.
- **Trợ lý AI chỉ đọc:** Hỏi đáp số liệu trang trại theo thời gian thực (hỗ trợ OpenAI và Google Gemini fallback), chỉ trả lời trong phạm vi quyền của tài khoản và luôn đính kèm nguồn đối chiếu.

---

## Phân quyền 4 vai trò

| Vai trò           | Mã quyền   | Phạm vi & Trách nhiệm chính                                                                                                                                                                       |
| :---------------- | :--------- | :------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| **Chủ trại**      | `CHUTRAI`  | Điều hành toàn trại, quản lý chuồng/lô, phân công Quản lý, duyệt phiếu trọng yếu (`MO_LO`, `XUAT_BAN`, `DIEU_CHINH`, hao hụt, cám tuần), lập kế hoạch cám tháng, khóa kỳ và xem báo cáo tổng hợp. |
| **Quản lý**       | `QUANLY`   | Điều phối các lô đang được phân công, phân công Nhân viên, lập & duyệt phiếu theo nguyên tắc 4 mắt, phân bổ cám tuần, chốt nhật ký ngày.                                                          |
| **Nhân viên**     | `NHANVIEN` | Thực hiện công việc hằng ngày tại các lô được giao: ghi nhận cấp cám ngày, báo heo chết, quan sát sức khỏe, cân mẫu, kiểm đếm và gửi phiếu chờ duyệt.                                             |
| **Quản trị viên** | `ADMIN`    | Quản trị tài khoản, gán vai trò, đặt lại mật khẩu, khóa/mở khóa người dùng, cấu hình mô hình AI và xem nhật ký quản trị; **tách biệt hoàn toàn** với dữ liệu chăn nuôi.                           |

---

## Công nghệ sử dụng

- **Backend:** ASP.NET Core 10.0 MVC & Razor Pages, ASP.NET Core Identity, Entity Framework Core 10.
- **Cơ sở dữ liệu:** Microsoft SQL Server / SQL Server Express.
- **Frontend:** Bootstrap 5, Chart.js, điều hướng mượt không tải lại trang (PJAX), Server-Sent Events (SSE).
- **Tài liệu & Email:** MailKit (gửi OTP/email), PdfPig (đọc/xử lý PDF), xuất Excel/CSV/PDF tích hợp.
- **AI:** OpenAI API & Google Gemini API (hỗ trợ streaming và fallback model).

---

## Cấu trúc thư mục

```text
PigFarmAI/
├── src/PigFarmAI.Web/          # Ứng dụng web ASP.NET Core MVC chính
├── tests/PigFarmAI.Checks/     # Bộ kiểm thử tự động (unit, SQL regression, workflow)
├── docs/                       # Đặc tả hệ thống, hướng dẫn SQL Server & thiết kế AI
├── database-backup/            # Bản sao lưu SQL Server mẫu (.bak) và hướng dẫn khôi phục
├── scripts/                    # Script PowerShell thiết lập & sao lưu cơ sở dữ liệu
├── PRODUCT.md                  # Tài liệu định vị sản phẩm & nguyên tắc nghiệp vụ
├── DESIGN.md                   # Hệ thống thiết kế giao diện (Design System)
└── PigFarmAI.slnx              # Solution .NET
```

---

## Yêu cầu môi trường

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Microsoft SQL Server hoặc SQL Server Express (LocalDB / SQLEXPRESS)
- _(Tùy chọn)_ API Key của OpenAI hoặc Google Gemini nếu muốn sử dụng Trợ lý AI

---

## Hướng dẫn cài đặt & chạy cục bộ

### 1. Clone dự án

```bash
git clone https://github.com/pqvinh2108/PigFarmAI.git
cd PigFarmAI
```

### 2. Cấu hình kết nối & bí mật (User Secrets)

Cập nhật chuỗi kết nối trong `src/PigFarmAI.Web/appsettings.Development.json` hoặc cấu hình qua `dotnet user-secrets` (khuyến nghị, không commit mật khẩu/API key lên Git):

```bash
dotnet user-secrets --project src/PigFarmAI.Web set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=PigFarmAI;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
dotnet user-secrets --project src/PigFarmAI.Web set "OpenAI:ApiKey" "<YOUR_OPENAI_API_KEY>"
dotnet user-secrets --project src/PigFarmAI.Web set "Gemini:ApiKey" "<YOUR_GEMINI_API_KEY>"
dotnet user-secrets --project src/PigFarmAI.Web set "Smtp:Password" "<YOUR_SMTP_APP_PASSWORD>"
```

### 3. Khởi tạo cơ sở dữ liệu

Chọn một trong hai cách:

- **Cách 1 — Dùng script PowerShell có sẵn:**
  ```powershell
  .\scripts\Setup-Database.ps1
  ```
- **Cách 2 — Chạy EF Core Migrations thủ công:**
  ```bash
  dotnet ef database update --project src/PigFarmAI.Web
  ```

> Xem thêm hướng dẫn chi tiết cài đặt SQL Server tại [docs/SQL_SERVER.md](docs/SQL_SERVER.md) hoặc khôi phục dữ liệu mẫu tại [database-backup/README.md](database-backup/README.md).

### 4. Khởi chạy ứng dụng

```bash
dotnet run --project src/PigFarmAI.Web
```

Mở trình duyệt theo địa chỉ hiển thị trên terminal (mặc định `https://localhost:xxxx` hoặc `http://localhost:xxxx`).

---

## Kiểm thử

Chạy toàn bộ bộ kiểm tra tự động (logic nghiệp vụ, truy vấn SQL, kiểm soát phân quyền):

```bash
dotnet run --project tests/PigFarmAI.Checks
```

---

## Tài liệu tham khảo

- [Đặc tả hệ thống (DAC_TA_HE_THONG.md)](docs/DAC_TA_HE_THONG.md)
- [Phân công nhiệm vụ & Kế hoạch kiểm thử (PHAN_CONG_NHIEM_VU.md)](docs/PHAN_CONG_NHIEM_VU.md)
- [Thiết kế Trợ lý AI (THIET_KE_AI.md)](docs/THIET_KE_AI.md)
- [Hướng dẫn SQL Server (SQL_SERVER.md)](docs/SQL_SERVER.md)
- [Định vị sản phẩm (PRODUCT.md)](PRODUCT.md)
- [Hệ thống thiết kế UI (DESIGN.md)](DESIGN.md)
- [Quy ước đóng góp (CONTRIBUTING.md)](CONTRIBUTING.md)
