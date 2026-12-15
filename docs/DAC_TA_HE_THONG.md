# Đặc tả hệ thống PigFarmAI

PigFarmAI là ứng dụng web quản lý trang trại heo thịt theo chuồng và lô nuôi. Hệ thống theo dõi phân công, phiếu nghiệp vụ, số đàn, nhật ký ngày, kế hoạch cám và báo cáo. Trợ lý AI giúp người dùng diễn giải dữ liệu trong phạm vi được cấp quyền.

| Thông tin đồ án      | Nội dung                                                                                      |
| -------------------- | --------------------------------------------------------------------------------------------- |
| Đề tài               | Xây dựng website quản lý trang trại heo tích hợp trợ lý AI với ASP.NET Core MVC và SQL Server |
| Giảng viên hướng dẫn | ThS. Phan Đức Trí                                                                             |
| Sinh viên            | Nguyễn Tấn An (2380600016) và Phạm Quang Vinh (2380602562), lớp 23DTHC6                       |
| Chuyên ngành         | Hệ thống thông tin ứng dụng, Khoa Công nghệ Thông tin                                         |
| Nền tảng             | ASP.NET Core 10 MVC, Entity Framework Core, SQL Server, ASP.NET Core Identity và OpenAI API   |

Tài liệu này mô tả hành vi của mã nguồn hiện tại. Mục nghiệm thu nêu các tình huống cần xác minh khi triển khai.

## 1. Mục tiêu và phạm vi

- Tập trung hồ sơ chăn nuôi theo **chuồng, lô, người phụ trách và thời điểm phát sinh**.
- Tính tồn đàn từ sổ phát sinh. Khi số liệu chính thức sai, lưu phiếu điều chỉnh và bút toán đảo để truy vết.
- Cấp quyền theo vai trò và phạm vi phân công, kể cả khi người dùng truy cập một bản ghi bằng URL trực tiếp.
- Hỗ trợ tổng hợp số liệu, xuất báo cáo và hỏi đáp AI có nguồn kiểm chứng.

Phạm vi ngoài đồ án gồm theo dõi từng cá thể bằng RFID, quản lý đàn giống và phả hệ, kế toán tài chính đầy đủ, quản lý kho chuyên sâu và tự động thu thập dữ liệu từ thiết bị IoT.

## 2. Tác nhân và phân quyền

| Tác nhân                    | Trách nhiệm và phạm vi                                                                                                                                                                                                                           |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| **Quản trị viên (`ADMIN`)** | Quản lý vòng đời tài khoản, vai trò, cấu hình AI và nhật ký vận hành. Các nghiệp vụ chăn nuôi thuộc các vai trò trang trại.                                                                                                                      |
| **Chủ trại (`CHUTRAI`)**    | Quản lý chuồng và lô, phân công Quản lý, duyệt nghiệp vụ theo loại phiếu, xét duyệt vòng đời lô, khóa kỳ và xem báo cáo toàn trại. Có quyền tra cứu thông tin quản trị được phép qua AI ở chế độ chỉ đọc.                                        |
| **Quản lý (`QUANLY`)**      | Điều hành lô đang phụ trách, phân công Nhân viên, lập hoặc xét duyệt phiếu theo loại phiếu, chốt nhật ký và xem báo cáo. Quyền xem hồ sơ có thể tiếp tục sau khi phân công kết thúc. Quyền thao tác ghi trên lô yêu cầu phân công đang hiệu lực. |
| **Nhân viên (`NHANVIEN`)**  | Xem lô và công việc trong phân công đang hiệu lực. Ghi nhận chăm sóc, cân mẫu và kiểm đếm theo quyền, gửi phiếu để xét duyệt.                                                                                                                    |
| **Dịch vụ AI (OpenAI)**     | Tác nhân hỗ trợ bên ngoài. Nhận câu hỏi và dữ liệu đã được PigFarmAI chọn theo quyền để tạo câu trả lời.                                                                                                                                         |

Trong sơ đồ use case, có thể dùng **Người dùng trang trại** làm tác nhân cha của Chủ trại, Quản lý và Nhân viên. Các đường nối từ tác nhân cha chỉ thể hiện chức năng chung. Quyền riêng, chẳng hạn khóa kỳ, nối trực tiếp với vai trò được cấp quyền.

## 3. Đặc tả chức năng

### 01 · Quản lý tài khoản cá nhân

- **Đăng ký tài khoản.** Người dùng đăng ký và xác minh mã OTP email. Khi chưa được gán vai trò nghiệp vụ, tài khoản chờ cấp quyền.
- **Đăng nhập và đăng xuất.** Hệ thống xác thực thông tin đăng nhập, kiểm tra trạng thái tài khoản và điều hướng theo vai trò. Khi đăng xuất, phiên hiện tại kết thúc.
- **Khôi phục mật khẩu.** Người dùng yêu cầu liên kết qua email rồi mở liên kết hợp lệ để đặt mật khẩu mới. Thao tác đổi mật khẩu khi đã đăng nhập là chức năng riêng.
- **Quản lý hồ sơ.** Người dùng cập nhật thông tin cá nhân, tải lên hoặc xóa ảnh đại diện và xác minh email bằng OTP khi cần.

Nguồn đối chiếu: [Các trang tài khoản Identity](../src/PigFarmAI.Web/Areas/Identity/Pages/Account).

### 02 · Quản trị tài khoản người dùng

Quản trị viên xem và lọc danh sách tài khoản, tạo tài khoản, cập nhật hồ sơ, gán vai trò, đặt lại mật khẩu, khóa, mở khóa và xóa tài khoản đủ điều kiện. Việc xóa yêu cầu tài khoản đã khóa và không còn lịch sử hoặc liên kết thuộc diện cần giữ. Hệ thống ghi nhận các thao tác quản trị để đối chiếu. Khi khóa tài khoản, quyền truy cập của phiên hiện có bị thu hồi theo cơ chế xác thực.

Quản trị viên có thể xem nhật ký đăng nhập, thống kê sử dụng AI và cấu hình bật hoặc tắt hỏi đáp, cùng mô hình AI đang sử dụng. Lịch sử hội thoại riêng được kiểm tra theo tài khoản và phạm vi riêng.

Nguồn đối chiếu: [Quản trị tài khoản](../src/PigFarmAI.Web/Controllers/AdminController.cs) và [Bảo trì tài khoản, cấu hình](../src/PigFarmAI.Web/Controllers/AdminController.Maintenance.cs).

### 03 · Điều hành hoạt động chăn nuôi

| Chức năng                   | Quyền và quy tắc                                                                                                                                                                                                                               |
| --------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Tra cứu chuồng và lô**    | Chủ trại xem toàn trại. Quản lý và Nhân viên xem theo phạm vi lô. Chủ trại quản lý danh mục chuồng và hồ sơ lô. Một lô có thể gắn nhiều chuồng.                                                                                                |
| **Quản lý phân công**       | Chủ trại phân công Quản lý. Quản lý phân công Nhân viên trên lô đang phụ trách. Nhân viên xem phân công của mình. Phân công có hiệu lực từ thời điểm bắt đầu đến trước thời điểm kết thúc.                                                     |
| **Bàn giao phân công**      | Người có quyền chọn phân công đang hiệu lực và người nhận hợp lệ. Hệ thống kết thúc phân công cũ và tạo phân công mới cùng thời điểm trong một giao dịch. Hủy phân công đã lên lịch thuộc quyền Chủ trại.                                      |
| **Theo dõi nhật ký ngày**   | Hiển thị tình trạng cám cấp, heo chết và quan sát sức khỏe. Việc xác nhận từng nội dung phụ thuộc quyền, chứng từ và trạng thái ngày. Ví dụ, Nhân viên xác nhận mục cám khi có ghi nhận cấp cám chính thức phù hợp.                            |
| **Chốt nhật ký ngày**       | Chủ trại và Quản lý có quyền trên lô được chốt hoặc yêu cầu thao tác phù hợp với trạng thái ngày. Để chốt thường, ba nội dung kiểm tra phải hoàn tất và ngày không còn phiếu chờ xác nhận. Quyền bỏ chốt phụ thuộc vai trò, thời hạn và lý do. |
| **Xem quyết toán lô**       | Chủ trại và Quản lý trong phạm vi được xem có thể đối chiếu số liệu tổng kết và in biên bản nghiệm thu lô.                                                                                                                                     |
| **Kết thúc hoặc mở lại lô** | Chủ trại hoặc Quản lý đủ quyền lập đề xuất và ghi lý do. Chủ trại xét duyệt. Hệ thống kiểm tra lại điều kiện ngay khi duyệt, chẳng hạn tồn đàn, hồ sơ dở dang hoặc chuồng đã được lô khác sử dụng.                                             |

Nguồn đối chiếu: [Chuồng](../src/PigFarmAI.Web/Controllers/ChuongController.cs), [Lô nuôi](../src/PigFarmAI.Web/Controllers/LoNuoiController.cs), [Phân công](../src/PigFarmAI.Web/Controllers/PhanCongController.cs) và [Nhật ký ngày](../src/PigFarmAI.Web/Controllers/NhatKyNgayController.cs).

### 04 · Quản lý phiếu chăn nuôi

| Loại phiếu                    | Nội dung nghiệp vụ                                                                                                                             |
| ----------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------- |
| **Mở đàn** (`MO_LO`)          | Ghi nhận số con đầu vào, khối lượng và thông tin nguồn giống. Tồn đàn tăng khi phiếu được xác nhận và ghi sổ.                                  |
| **Chăm sóc** (`CHAM_SOC`)     | Ghi lượng cám, số chết và quan sát sức khỏe. Hao hụt chính thức làm giảm tồn đàn theo thời điểm phát sinh.                                     |
| **Cân mẫu** (`CAN_MAU`)       | Ghi số con cân và tổng khối lượng để tính trọng lượng bình quân và hỗ trợ theo dõi tăng trọng.                                                 |
| **Kiểm đếm** (`KIEM_DEM`)     | Ghi số con thực tế và so với sổ tại thời điểm kiểm đếm. Chủ trại hoặc Quản lý có quyền đối chiếu. Số kiểm đếm được lưu để xác minh chênh lệch. |
| **Xuất bán** (`XUAT_BAN`)     | Ghi số con bán, trọng lượng và hồ sơ liên quan. Máy chủ kiểm tra đủ tồn đàn khi xác nhận.                                                      |
| **Điều chỉnh** (`DIEU_CHINH`) | Tham chiếu phiếu chính thức cần sửa, ghi lý do và dữ liệu thay thế. Bút toán đảo và bút toán mới được xử lý theo giao dịch nghiệp vụ.          |
| **Kết thúc lô và mở lại lô**  | Lưu yêu cầu và quyết định vòng đời theo luồng ở nhóm 03.                                                                                       |

Nhân viên lập phiếu chăm sóc, cân mẫu và kiểm đếm theo phân công. Chủ trại và Quản lý tham gia các loại phiếu cần quyền cao hơn. Quyền duyệt phụ thuộc loại phiếu, người lập và phạm vi lô. Quản lý gửi duyệt các phiếu cần người khác xác nhận. Duyệt hàng loạt chỉ áp dụng cho phiếu đủ điều kiện.

**Vòng đời phiếu.** Phiếu hỗ trợ lưu nháp có thể được gửi chờ xác nhận. Người có quyền duyệt có thể xác nhận hoặc trả lại. Người lập sửa phiếu bị trả lại và gửi lại nếu loại phiếu cho phép. Chỉ hủy phiếu chưa chính thức. Dữ liệu chính thức được sửa qua điều chỉnh để giữ dấu vết.

**Chứng từ.** Phiếu có thể kèm PDF, JPG hoặc PNG, tối đa 10 MB. Quyền tải lên, xem, tải xuống và xóa phụ thuộc người thao tác, phiếu, trạng thái và lô. Máy chủ kiểm tra quyền khi mở tệp.

Nguồn đối chiếu: [Phiếu nghiệp vụ](../src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.cs), [Chứng từ](../src/PigFarmAI.Web/Controllers/PhieuNghiepVuController.Attachments.cs) và [Kiểm đếm](../src/PigFarmAI.Web/Controllers/KiemDemController.cs).

### 05 · Xem sổ phát sinh và kiểm soát kỳ

- **Xem sổ theo lô.** Chủ trại, Quản lý và Nhân viên đọc sổ trong phạm vi tương ứng. Số tồn tính theo phát sinh mở đàn, chết, xuất đàn và bút toán đảo. Kiểm đếm đơn thuần giữ nguyên số dư.
- **Xem trạng thái kỳ.** Chủ trại và Quản lý xem các kỳ khóa theo lô thuộc quyền.
- **Khóa hoặc mở lại kỳ.** Chủ trại chọn lô, tháng và ghi lý do. Khi khóa, hệ thống kiểm tra hồ sơ trong kỳ, gồm phiếu dở dang, nhật ký chưa chốt và kiểm đếm chưa xử lý. Khi kỳ đã khóa, máy chủ từ chối các thao tác ghi ảnh hưởng đến kỳ cho đến khi được mở lại theo quyền.
- **Khóa hoặc mở lại kỳ.** Chủ trại chọn lô, tháng và ghi lý do. Khi khóa, hệ thống kiểm tra hồ sơ trong kỳ, gồm phiếu dở dang, nhật ký chưa chốt và kiểm đếm chưa xử lý. Khi kỳ đã khóa, máy chủ từ chối các thao tác ghi ảnh hưởng đến kỳ cho đến khi được mở lại theo quyền.

Nguồn đối chiếu: [Sổ phát sinh](../src/PigFarmAI.Web/Controllers/SoPhatSinhController.cs) và [Khóa kỳ](../src/PigFarmAI.Web/Controllers/KhoaKyController.cs).

### 06 · Tra cứu thông tin qua trợ lý AI

| Use case                                  | Tác nhân chính               | Phạm vi dữ liệu                                                                                                                                      |
| ----------------------------------------- | ---------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------- |
| **06.01 · Hỏi về chủ đề chung**           | Chủ trại, Quản lý, Nhân viên | Hỏi kiến thức chăn nuôi và hướng dẫn sử dụng. Chế độ này không truy xuất số liệu nghiệp vụ.                                                          |
| **06.02 · Tra cứu dữ liệu lô nuôi**       | Chủ trại, Quản lý, Nhân viên | Tra cứu một lô hợp lệ trong phạm vi tài khoản và theo quyền xem từng loại thông tin.                                                                 |
| **06.03 · Tổng hợp các lô phụ trách**     | Quản lý                      | Tổng hợp số liệu, phân công và tiến độ của các lô đang phụ trách.                                                                                    |
| **06.04 · Tra cứu công việc được giao**   | Nhân viên                    | Xem phân công của mình, mục kiểm tra, nhật ký cần xử lý và trạng thái phiếu của mình trong phạm vi được cấp.                                         |
| **06.05 · Tra cứu dữ liệu toàn hệ thống** | Chủ trại                     | Xem cả lô đang nuôi lẫn đã kết thúc, số liệu tổng hợp, phân công và các trường quản trị được phép như tên hiển thị, vai trò và trạng thái tài khoản. |

Chủ trại dùng tài khoản của mình để hỏi ai đang phụ trách lô nào và đối chiếu tiến độ mà không cần đăng nhập thay người khác. AI chỉ đọc dữ liệu nghiệp vụ. Máy chủ kiểm tra quyền, lấy dữ liệu liên quan và gắn nguồn. PigFarmAI chỉ gửi dữ liệu cần thiết cho câu trả lời. Các trường như mật khẩu, OTP, token, khóa API và chuỗi kết nối nằm ngoài phạm vi tra cứu.

Tra cứu đích danh hiện hỗ trợ tên hiển thị trong ngoặc kép, mã lô, mã phiếu và khoảng ngày cho phiếu, nhật ký hoặc phân công theo tên. Kết quả rút gọn ghi riêng tổng số bản ghi và số dòng hiển thị. Câu trả lời cần nêu kết luận, thời điểm, đơn vị, nguồn và trạng thái số liệu. Khi thiếu dữ liệu hoặc không có quyền, hệ thống thông báo phù hợp với phạm vi tài khoản.

Lịch sử được tách theo người dùng, chế độ hỏi, lô và phạm vi quyền. Máy chủ kiểm tra lại quyền trước khi trả kết quả hoặc cho xem lại lịch sử.

Nguồn đối chiếu: [Thiết kế AI](thi%E1%BA%BFt%20k%E1%BA%BF%20AI.md), [Controller trợ lý AI](../src/PigFarmAI.Web/Controllers/TroLyAIController.cs) và [Truy vấn đích danh](../src/PigFarmAI.Web/Services/AiAssistant/AiFarmDataService.Targeted.cs).

### 07 · Quản lý dữ liệu chăn nuôi

| Chức năng                  | Tác nhân và xử lý                                                                                                                                                                                                                      |
| -------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Nhập dữ liệu từ Excel**  | Chủ trại tải mẫu, tải tệp, xem trước lỗi hoặc dòng trùng, xác nhận hoặc hủy lần nhập theo trạng thái. Màn hình kết quả cho biết dòng nào đã nhập và dòng nào bị bỏ qua. Phiếu mở đàn từ đợt nhập xử lý theo luồng nghiệp vụ tương ứng. |
| **Đặt định mức cám tháng** | Chủ trại đặt định mức cho từng lô và tháng.                                                                                                                                                                                            |
| **Phân bổ cám theo tuần**  | Chủ trại và Quản lý có quyền trên lô phân bổ trong bốn tuần. Phân bổ bằng 0 được lưu riêng với tuần chưa phân bổ.                                                                                                                      |
| **Xem báo cáo kỹ thuật**   | Chủ trại và Quản lý xem tồn đầu kỳ, tồn cuối kỳ, biến động đàn, cám, tỷ lệ sống, ADG và FCR theo dữ liệu có đủ căn cứ. Báo cáo hỗ trợ lọc theo lô, trạng thái và khoảng ngày.                                                          |
| **Xuất báo cáo**           | Chủ trại và Quản lý xuất CSV, Excel hoặc PDF với cùng bộ lọc và phạm vi được phép xem.                                                                                                                                                 |

Các số liệu phát sinh trong kỳ được tính theo ngày phát sinh. Tồn đàn và các chỉ số lũy kế được tính theo mốc cuối kỳ khi có bộ lọc thời gian. ADG là tăng trọng bình quân ngày. FCR là hệ số chuyển đổi thức ăn.

Nguồn đối chiếu: [Báo cáo và kế hoạch cám](../src/PigFarmAI.Web/Controllers/BaoCaoController.cs) và [Nhập Excel](../src/PigFarmAI.Web/Controllers/LoNuoiController.cs).

## 4. Quy tắc dữ liệu và kiến trúc

Luồng chính đi từ trình duyệt đến controller ASP.NET Core MVC. Máy chủ xác thực bằng Identity, kiểm tra quyền theo vai trò và phân công, sau đó gọi dịch vụ nghiệp vụ. Entity Framework Core truy cập SQL Server. Dịch vụ OpenAI chỉ tham gia luồng tạo câu trả lời.

| Nhóm dữ liệu                                               | Vai trò trong nghiệp vụ                                                                   |
| ---------------------------------------------------------- | ----------------------------------------------------------------------------------------- |
| `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`            | Hồ sơ tài khoản và gán vai trò.                                                           |
| `Chuongs`, `LoNuois`, `PhanCongs`                          | Hồ sơ chuồng, lô và lịch sử người phụ trách theo thời gian.                               |
| `PhieuNghiepVus`, `ChiTietGhiNhans`, `TepDinhKems`         | Hồ sơ phiếu, các dòng nghiệp vụ và tệp chứng từ. Phiếu điều chỉnh liên kết với phiếu gốc. |
| `SoPhatSinhs`, `ButToanGocs`, `ButToanDaos`                | Căn cứ tính biến động và tồn đàn. Lưu mối liên hệ giữa bút toán gốc và bút toán đảo.      |
| `NhatKyNgays`, `KyKhoas`, `KeHoachCams`, `KeHoachCamTuans` | Nhật ký theo ngày, kiểm soát kỳ và kế hoạch cám.                                          |
| `LichSuXuLys`, `LoginAuditEvents`, `AiUsageEvents`         | Kiểm toán thao tác, đăng nhập và thống kê sử dụng AI.                                     |
| `LichSuHoiDapAIs`, `NguonHoiDapAIs`, `CauHinhHeThongs`     | Hội thoại, nguồn tại thời điểm trả lời và cấu hình vận hành hệ thống.                     |

**Thời điểm phát sinh** là căn cứ tính sổ, có thể khác **thời điểm hệ thống ghi sổ** khi nhập muộn. Khi duyệt phiếu làm thay đổi tồn đàn, hệ thống kiểm tra dòng thời gian để tránh phát sinh âm đàn. Các thao tác liên quan nhiều bản ghi, như bàn giao hoặc điều chỉnh, lưu trong giao dịch để tránh trạng thái cập nhật dở dang.

Nguồn đối chiếu: [Mô hình EF Core](../src/PigFarmAI.Web/Data/ApplicationDbContext.cs) và [vận hành SQL Server](SQL_SERVER.md).

## 5. Tiêu chí nghiệm thu

| Mã    | Tình huống                                                | Kết quả mong đợi                                                                                                                |
| ----- | --------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| TC-01 | Đăng nhập bốn vai trò và truy cập URL ngoài quyền         | Máy chủ từ chối truy cập. Tài khoản khóa mất quyền truy cập.                                                                    |
| TC-02 | Chủ trại bàn giao phân công Quản lý                       | Phân công cũ kết thúc đúng thời điểm phân công mới bắt đầu.                                                                     |
| TC-03 | Nhân viên lập phiếu rồi được Quản lý trả lại              | Người lập sửa và gửi lại trong giới hạn quyền. Chỉ phiếu chính thức ảnh hưởng sổ.                                               |
| TC-04 | Duyệt xuất bán vượt tồn hoặc duyệt điều chỉnh gây âm đàn  | Giao dịch bị từ chối. Số dư và dữ liệu gốc giữ nguyên.                                                                          |
| TC-05 | Kiểm đếm lệch với sổ                                      | Hệ thống hiển thị chênh lệch để đối chiếu. Tồn đàn không thay đổi chỉ vì lập phiếu kiểm đếm.                                    |
| TC-06 | Chốt nhật ký hoặc khóa kỳ khi hồ sơ chưa đủ điều kiện     | Hệ thống từ chối và báo nguyên nhân. Chủ trại mở lại kỳ hợp lệ bằng thao tác có lý do.                                          |
| TC-07 | Đề xuất kết thúc hoặc mở lại lô                           | Chủ trại xét duyệt sau khi hệ thống kiểm tra lại điều kiện. Quản lý có quyền đề xuất theo phạm vi.                              |
| TC-08 | Nhập Excel có dòng trùng và xuất báo cáo theo lô          | Kết quả nhập chỉ rõ dòng lỗi hoặc trùng. Tệp xuất có dữ liệu đúng phạm vi và kỳ lọc.                                            |
| TC-09 | AI tra cứu theo tên, mã phiếu hoặc thời gian              | Kết quả đúng phạm vi và ghi tổng số lẫn số dòng hiển thị. Lô ngoài quyền không được đưa vào dữ liệu gửi AI hoặc nguồn hiển thị. |
| TC-10 | Thu hồi phân công, xem lại hội thoại và truy cập nguồn    | Lịch sử và nguồn ngoài quyền không hiển thị. Người dùng nhận thông báo phù hợp.                                                 |
| TC-11 | Gửi OTP qua SMTP và gọi OpenAI trên môi trường triển khai | Xác minh gửi nhận email, kết quả thực từ dịch vụ AI, lỗi nhà cung cấp và thời gian phản hồi bằng dữ liệu mẫu.                   |

Bộ kiểm tra mặc định, SQL và HTTP là căn cứ kiểm chứng các luồng nghiệp vụ đã được tự động hóa. Kiểm tra SQL và HTTP sử dụng cơ sở dữ liệu tạm. Việc nghiệm thu SMTP, OpenAI thật và giao diện trên thiết bị cần được ghi riêng theo kết quả thực tế.

Nguồn đối chiếu: [Điểm vào bộ kiểm tra](../tests/PigFarmAI.Checks/Program.cs), [kiểm tra SQL](../tests/PigFarmAI.Checks/SqlRegressionChecks.cs) và [kiểm tra HTTP](../tests/PigFarmAI.Checks/HttpWorkflowChecks.cs).
