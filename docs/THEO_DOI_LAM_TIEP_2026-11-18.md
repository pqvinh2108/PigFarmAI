# Theo dõi làm tiếp nghiệp vụ — 18/11/2026

Nguồn bắt đầu: `feature/frontend`, commit `5ba23a3`. File này ghi các đợt làm tiếp sau bản bàn giao; không sửa kết luận lịch sử trong `DOI_CHIEU_FRONTEND_881e489.md`.

Bàn giao hiện tại: xem `docs/BAN_GIAO_LAM_TIEP.md`. Những ghi chú "chưa commit/push" hoặc "chưa áp dụng migrations" trong các đợt bên dưới mô tả thời điểm thực hiện; trạng thái database mới nhất ở đợt 2, mã nguồn được bàn giao qua nhánh `feature/frontend`.

## Danh sách theo thứ tự

| Thứ tự | Nội dung | Trạng thái đợt này |
|---|---|---|
| 1 | Kiểm tra HTTP và giao diện 4 vai trò, toàn luồng phiếu | HTTP/Edge, OTP form và responsive 4 vai trò đã chạy đạt trong fixture; chưa thử OTP SMTP, điện thoại thật hoặc mọi màn hình |
| 2 | Tiêm phòng/điều trị và chứng từ có phân quyền | Chưa triển khai trong đợt này |
| 3 | OpenAI thật và lịch sử chat theo tài khoản/phạm vi | Adapter giả lập đạt; lệnh gọi API thật đã thêm nhưng chưa chạy vì chưa cấu hình key được phép dùng |
| 4 | Excel vào kỳ khóa, dữ liệu lỗi/trùng/đồng thời | HTTP đã kiểm tra preview/confirm, bản ghi trùng, dòng quá sức chứa, file sai định dạng/quá 10 MB và confirm lặp; chưa kiểm tra cạnh tranh đồng thời hoặc kỳ khóa |
| 5 | Độ bền và đồng thời dữ liệu kế hoạch cám JSON | Đã chuyển sang bảng SQL KeHoachCams (Migration 8), có RowVersion chống ghi đè đồng thời, kiểm tra kỳ khóa tại PeriodWriteGuard, tự động migrate dữ liệu JSON cũ và bổ sung kiểm thử SQL concurrency |
| 6 | Hiệu năng, truy vấn N+1, benchmark/index | Hai trang đầu của 101 lô đo 168–172 ms qua HTTP trên máy này; chỉ là phép đo fixture nhỏ, chưa benchmark dữ liệu lớn/N+1 |
| 7 | Nhập muộn, chốt ngày, màn hình phụ và tài liệu | Nhập muộn, chốt ngày, mở lại sau 48 giờ và kiểm toán đạt trong HTTP; SQL regression đạt; chưa bao phủ toàn bộ chính sách |

## Đợt 4 — Mở rộng kiểm tra quy trình (đang làm)

Trên nhánh `feature/quality-hardening-1-3-4`, bộ kiểm tra đang được mở rộng để bao phủ thêm các điểm còn thiếu:

- HTTP Excel: xem trước phân loại lô hợp lệ/đã tồn tại/lỗi, xác nhận nhập, chống xác nhận lặp, từ chối phần mở rộng sai và tệp quá 10 MB.
- Trình duyệt: kiểm tra biểu mẫu OTP, bao gồm thuộc tính nhập mã phù hợp với bàn phím di động và thao tác gửi lại mã. Đây chỉ là kiểm tra hiển thị, chưa xác nhận gửi/nhận OTP qua SMTP.
- Nhập muộn: đối chiếu ngày phát sinh với thời điểm ghi sổ trên bút toán.
- Chốt ngày: kiểm tra thiếu xác nhận, chốt đủ điều kiện, giới hạn mở lại sau 48 giờ và ghi nhật ký kiểm toán.
- Danh sách lô: tạo 101 hồ sơ để quan sát thời gian tải hai trang đầu. Đây là số đo ghi log trong một fixture nhỏ, chưa phải benchmark hay kết luận hiệu năng dữ liệu lớn.
- OpenAI: thêm lệnh `--openai-live` tùy chọn; chỉ gọi khi người vận hành tự cung cấp key trong shell. Không chạy API thật trong lần cập nhật mã này.

### Kết quả chạy ngày 28/11/2026

- `dotnet build PigFarmAI.slnx`: đạt, 0 cảnh báo, 0 lỗi.
- `dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --http`: đạt toàn bộ kiểm tra độc lập và HTTP; database kiểm tra GUID được dọn sau khi chạy.
- `dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --browser-only`: đạt luồng Edge, OTP form, các thao tác mở đàn/chăm sóc/cân mẫu/điều chỉnh/kiểm đếm/xuất bán/kết thúc lô, responsive 4 vai trò và không có lỗi JavaScript; database kiểm tra GUID được dọn.
- Chạy kết hợp `dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --browser`: đạt toàn bộ HTTP + Edge sau các sửa lỗi; database kiểm tra GUID được dọn.
- `dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --sql`: đạt các hồi quy phân quyền, sổ đàn, rollback, chỉnh phiếu, ngày chốt, khóa kỳ, đồng thời và báo cáo; database kiểm tra GUID được dọn.
- Browser check phát hiện jQuery Validate ném lỗi với `step="any"` trên `datetime-local`; bỏ thuộc tính này vẫn cần căn giá trị khởi tạo theo phút để tránh step mismatch của trình duyệt. Đã sửa giá trị mặc định phiếu mở đàn về đầu phút và cập nhật ca Edge theo hộp thoại xác nhận hiện hành.
- API OpenAI thật không được gọi. Lệnh này có thể phát sinh phí và cần key riêng do người vận hành cấu hình trong shell.

Các kết quả trên xác nhận các ca đã nêu, không đánh dấu hoàn tất toàn bộ Excel đồng thời/kỳ khóa, OTP qua SMTP, benchmark dữ liệu lớn, hay mọi chính sách nhập muộn/chốt ngày.

## Đợt 1 — HTTP, đăng nhập và phân quyền

### Đã sửa

- Đăng nhập nhận email nhưng trước đây truyền email vào overload nhận username. Khi username khác email, đúng mật khẩu vẫn không đăng nhập được. Nay tìm user theo email rồi gọi overload nhận user; giữ kiểm tra tài khoản hoạt động, lockout và 2FA.
- URL chuyển hướng sau đăng nhập chỉ chấp nhận đường dẫn local; giữ ReturnUrl khi form có lỗi.
- Form mở đàn/chăm sóc/cân mẫu/xuất bán/kiểm đếm kiểm tra quyền quản lý khi nhận `loId` trên GET. Trước đây lọc danh sách nhưng một số form vẫn đọc thông tin lô được chỉ định ngoài phân công.
- Thêm project kiểm thử vào solution để `dotnet restore`/`dotnet build` từ solution bao gồm tests, tránh dùng assets cũ sau khi chuyển nhánh.

### Bộ kiểm tra mới

File: `tests/PigFarmAI.Checks/HttpWorkflowChecks.cs`.

Lệnh sau chạy các kiểm tra độc lập hiện có rồi chạy HTTP:

```powershell
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --http
```

Yêu cầu SQL Server `.\SQLEXPRESS`, Windows Authentication và quyền tạo/xóa database kiểm thử. Bộ này tạo database tên `PigFarmAI_HttpChecks_<GUID>`, chạy migrations, tạo 4 tài khoản tạm với mật khẩu ngẫu nhiên, mở web ở cổng loopback tự chọn và content root tạm. Kết thúc thì dừng đúng tiến trình web do bộ kiểm tra tạo và xóa đúng database/thư mục tạm. Không dùng connection string của web, không sửa database PigFarmAI, không gọi SMTP/OpenAI. Nếu buộc đóng tiến trình kiểm tra thì cần kiểm tra và dọn tài nguyên tạm của lần chạy bị ngắt.

Các ca được lập trình để kiểm tra:

- Truy cập ẩn danh phải đăng nhập; sai mật khẩu trả lại form; 4 vai trò đăng nhập bằng email với username khác email.
- Cookie thật, render Razor và antiforgery từ form thật; POST thiếu antiforgery bị từ chối.
- Nhân viên không vào quản trị, admin không vào kiểm đếm; quản lý không mở form của lô ngoài phân công; nhân viên không ghi kiểm đếm ngoài phân công.
- Chủ trại mở 100 con → nhân viên gửi chăm sóc chết 2 → quản lý trả lại → nhân viên sửa/gửi lại → quản lý duyệt → sổ còn 98.
- Quản lý lập cân mẫu, gửi cờ xác nhận ngay và tự duyệt vẫn không được chính thức; chủ trại duyệt được.
- Chủ trại điều chỉnh chết 2 thành 1 → sổ còn 99, giữ nguyên dòng nguồn.
- Nhân viên kiểm đếm 99 → quản lý duyệt/đối chiếu, không sinh bút toán tăng giảm.
- Chủ trại xuất bán 99 → sổ 0 → kết thúc lô được lưu.
- Quản lý không khóa kỳ; chủ trại khóa kỳ và ghi phiếu vào tháng khóa bị từ chối, không có phiếu lưu dở.
- Ngừng hoạt động tài khoản đã đăng nhập làm cookie cũ mất quyền ở yêu cầu sau.

### Giới hạn

HTTP dùng HttpClient, không phải trình duyệt: chưa xác nhận JavaScript, widget AI, mobile, CSS hay hành vi click. Bộ SQL cũ kiểm tra ngày chốt/rollback/điều chỉnh đồng thời; bộ HTTP mới chưa bao phủ mọi nhánh lỗi, mọi loại phiếu và mọi đường nhập Excel. Kết quả cụ thể được cập nhật sau lần chạy hoàn tất, không suy ra đã hoàn thành toàn bộ mục 1.

### Kết quả thực chạy

- Build web và checks: thành công, 0 cảnh báo, 0 lỗi. Xuất vào thư mục artifacts riêng vì web của người dùng đang mở và giữ file executable ở output mặc định.
- Bộ kiểm tra độc lập/OTP/Excel parser/adapter AI giả lập: đạt.
- Bộ SQL thật: đạt các kiểm tra phân quyền, số đàn, rollback, điều chỉnh đồng thời/tiếp, ngày chốt, khóa kỳ, kiểm đếm và chỉ số. Database kiểm thử đã được xóa sau khi chạy.
- Bản cuối `--http`: đạt toàn bộ các ca liệt kê, từ đăng nhập đến kết thúc lô, khóa kỳ và thu hồi phiên; host và database tạm đã được dọn.
- Các lần thử HTTP ban đầu phát hiện cấu hình fixture Identity chưa khớp (`MaxLengthForKeys`) và timeout do tắt connection pooling. Đã sửa fixture cho khớp ứng dụng và bật pooling; không tăng timeout để che lỗi.
- Chưa áp dụng migration lên database trại, chưa commit/push các thay đổi của đợt này.

## Đợt 2 — Nền database và kiểm tra trình duyệt

Trình tự hiện tại: backup/schema → giao diện 4 vai trò → độ bền kế hoạch cám → Excel → thú y/chứng từ → nghiệp vụ biên/hiệu năng → OpenAI thật. Các mục chưa bắt đầu vẫn giữ trạng thái chưa hoàn thành.

### Database đã xử lý

- Xác nhận database phát triển `PigFarmAI` trên `localhost\SQLEXPRESS` ban đầu chỉ có 4 migrations.
- Tạo backup `COPY_ONLY` có checksum trong thư mục backup mặc định của SQL Server, chạy `RESTORE VERIFYONLY` trước khi cập nhật. Đường dẫn và đối chiếu nằm ở `artifacts/database-upgrade/backup-record.json` trên máy này; artifacts không được đưa vào Git.
- Áp dụng đủ 3 migrations còn thiếu, tổng cộng 7. Model không có thay đổi chưa được migration mô tả.
- Đối chiếu số dòng: 4 tài khoản, 4 vai trò, 4 quan hệ user-role, 2 chuồng được giữ nguyên; các bảng nghiệp vụ cũ vẫn có cùng số dòng. Không đặt lại mật khẩu hoặc vai trò.
- Mở lại web local ở http://localhost:5148 bằng bản mới.
- Bổ sung kiểm tra schema trước seed khi web khởi động; schema thiếu thì báo rõ lệnh cập nhật, không tự migrate.
- Script setup tự backup/verify database tồn tại trước khi cập nhật; backup lỗi thì dừng. Kết nối cập nhật được truyền tường minh để đúng database đã backup.
- Thêm `scripts/Backup-Database.ps1`, đã thực chạy tạo và verify backup thành công.
- Sửa alias `[RowCount]` trong script tra cứu SQL để không lỗi cú pháp trên SQL Server.

### Trình duyệt

- Thêm chế độ `--browser` chạy HTTP rồi Edge headless bằng Playwright; `--browser-only` dành cho lặp kiểm tra trình duyệt, vẫn dùng database tạm riêng.
- Dùng form và cookie thật, nhấn nút và mở modal thực; kiểm tra lại trạng thái/số đàn trong SQL.
- Chặn CDN bên ngoài trong bộ kiểm tra chức năng để không phụ thuộc mạng; không kiểm chứng font/icon tải từ CDN hay API thật.
- Có chụp ảnh desktop và viewport mobile. Kiểm tra viewport không thay thế vận hành trên điện thoại thật hoặc kiểm thử mọi màn hình.
- Phát hiện chi tiết phiếu vẫn tính ngày nuôi từ ngày tạo hồ sơ, làm nhãn tuổi và gợi ý cám khác các màn hình chính; đã đổi sang ngày mở đàn chính thức và thêm ca HTTP/trình duyệt.
- Kết quả thực chạy ở phần dưới; không đánh dấu đạt chỉ vì đã thêm mã kiểm thử.
- Những lần thử đầu gặp timeout khi điều hướng sau đăng nhập về trang chủ; chưa có bằng chứng kết luận chỉ do CDN hay dashboard. Bộ chức năng dùng trang đích cụ thể để tách nguyên nhân; kiểm tra trang chủ/hiệu năng vẫn cần ghi riêng.
- Log request cho thấy CSS/JS/ảnh cũng đi qua pipeline xác thực, trong khi cookie được kiểm tra security stamp ở mỗi request. Đã dùng `MapStaticAssets().ShortCircuit()` cho các asset công khai để bỏ phần Identity/SQL ở các request này; controller/Razor Pages vẫn kiểm tra cookie và quyền. Có thêm ca HTTP kiểm tra asset không làm mới cookie. Không coi đây là benchmark toàn hệ thống.

### Kết quả đợt 2

- Build cuối: 0 lỗi, 0 cảnh báo.
- Kiểm tra startup với database trống: từ chối khởi động, hướng dẫn lệnh cập nhật và liệt kê migrations còn thiếu; database đã migrate khởi động được.
- HTTP: các ca của đợt 1 chạy lại đạt, thêm kiểm tra tuổi phiếu đúng 10 ngày và static asset không làm mới cookie. Cookie cũ bị từ chối khi tài khoản ngừng hoạt động.
- Edge: đăng nhập 4 vai trò, chuyển hướng admin, dashboard Chủ trại/Quản lý/Nhân viên, mở 100 con, nhập sai số chết không lưu, chăm sóc/trả lại/sửa/gửi lại/duyệt, cân mẫu và chặn tự duyệt, điều chỉnh còn 99 con, kiểm đếm không thay sổ, xuất hết 99 và kết thúc lô qua modal: đạt. Không có lỗi JavaScript chưa xử lý trong vòng kiểm tra.
- Ảnh lần đầu từng bắt đúng lúc layout đang chuyển động sau resize, nên nhìn bị ép dù kiểm tra overflow sau đó đã đạt. Đã tắt/hoàn tất animation khi chụp và bổ sung kiểm tra x/chiều rộng vùng nội dung (ít nhất 350px ở viewport 390px), không sửa CSS theo ảnh chuyển động.
- Sửa menu dùng cùng breakpoint CSS/JS: trạng thái `aria-expanded` đúng khi resize, không giữ sidebar hẹp của desktop trên mobile, sidebar ẩn có `inert`/`aria-hidden`, Escape đóng và trả focus. Nút menu dùng SVG nội tuyến để vẫn nhìn thấy khi CDN icon không tải.
- `--responsive`: 4 vai trò đạt chuyển desktop thu gọn → mobile, mở/đóng menu bằng nút và Escape, chiều rộng nội dung/overflow và chụp ảnh ổn định. Ảnh đã xem trực tiếp gồm trang lô desktop và quản trị mobile.
- Ảnh luồng đầy đủ: `artifacts/browser-checks/20261118-081107-edd6a13d192b4f9088c0d586b6e197be`; ảnh responsive ổn định: `artifacts/browser-checks/20261118-082241-fc2b52396fba4f8eabc60b4f4391bd1c` (chỉ trên máy này, không lên Git).
- Các database/host tạm của các vòng trên đã được dọn. Database PigFarmAI đã nâng cấp và được backup; không còn ở trạng thái "chưa áp dụng migrations" của đợt 1.
- Chưa benchmark dữ liệu lớn, chưa kiểm tra mọi trình duyệt/điện thoại thật, OTP qua SMTP/giao diện, mọi form/mobile, Excel đồng thời hay API OpenAI thật. Chưa commit/push.

Chạy riêng khi chỉ sửa menu/responsive:

```powershell
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --responsive
```

Phần dùng asset công khai tham khảo [Microsoft: short-circuit static assets](https://learn.microsoft.com/aspnet/core/fundamentals/static-files?view=aspnetcore-10.0#short-circuit-the-middleware-pipeline). Không đặt chứng từ riêng tư trong `wwwroot` khi làm module đính kèm sau này.

Lệnh:

```powershell
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj -- --browser
```

Cần Microsoft Edge trên Windows. Bộ kiểm tra dùng Playwright `Channel=msedge`, không cần tải thêm Chromium riêng. Tham khảo [Playwright .NET library](https://playwright.dev/dotnet/docs/library).

## Đợt 3 — Làm bền kế hoạch cám (Chuyển sang SQL Server, chống ghi đè và khóa kỳ)

### Đã triển khai

- **Thực thể `KeHoachCam`**:
  - Lưu trữ kế hoạch cám theo từng lô và tháng (`LoId`, `Thang` dạng `date`, `QuotaKg`, thông tin người cấp/phân chia và 4 tuần `Week1Kg`..`Week4Kg`).
  - Thêm cột `RowVersion` (`[Timestamp]`) làm concurrency token để chống hai người cùng cập nhật đồng thời gây mất dữ liệu.
  - Check constraint: `DAY([Thang]) = 1`, `[QuotaKg] >= 0`, Unique Index trên `(LoId, Thang)`.
- **Migration 8**: `20261118093920_AddMonthlyFeedQuotaTable` tạo bảng `KeHoachCams` với foreign key liên kết `LoNuois`.
- **Tích hợp Khóa kỳ (`PeriodWriteGuard`)**:
  - Đưa `KeHoachCam` vào `PeriodWriteGuard.CollectAsync`: Khi tháng đã bị Chủ trại khóa kỳ (`KyKhoas`), mọi thao tác thêm/sửa/xóa hạn mức hoặc phân bổ tuần đều bị chặn và ném `PeriodLockedException`.
- **Nâng cấp `FeedQuotaService`**:
  - Chuyển từ đọc/ghi JSON sang truy vấn SQL qua `ApplicationDbContext` (đăng ký Scoped).
  - Giữ nguyên giao diện DTO `MonthlyFeedQuotaEntry` và logic chia ngày 3 tầng (`ComputeDailyCommand`), không gây ảnh hưởng đến các màn hình Controller/View/AI hiện hành.
  - Tự động di chuyển dữ liệu cũ từ `App_Data/feed_quotas.json` sang SQL nếu file tồn tại khi khởi động service, sau đó đổi tên file thành `.migrated`.
  - Bắt lỗi `DbUpdateConcurrencyException` và trả về thông báo lỗi thân thiện khi xảy ra xung đột đồng thời.
- **Kiểm thử**:
  - Bổ sung ca kiểm thử trong `PrioritySqlChecks`: lưu SQL, validate tuần vượt quỹ tháng, chặn ghi vào tháng đã khóa, và kiểm tra phát hiện xung đột `RowVersion` khi hai tiến trình cùng sửa dữ liệu.

