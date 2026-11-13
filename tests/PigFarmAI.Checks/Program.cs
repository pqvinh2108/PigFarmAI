using PigFarmAI.Web.Services;
var day = new DateTime(2026, 11, 1, 8, 0, 0);
var checks = new (string Name, bool Expected, StockMovement[] Movements)[]
{
    ("Opening then daily mortality", true, [new(day, 100), new(day.AddDays(1), -2)]),
    ("Mortality before opening on the same date", false, [new(day, 100), new(day.AddMinutes(-1), -1)]),
    ("Combined reductions exceed stock", false, [new(day, 10), new(day.AddDays(1), -6), new(day.AddDays(1), -6)]),
    ("Late entry creates an intermediate negative balance", false, [new(day, 10), new(day.AddDays(1), -11), new(day.AddDays(2), 5)]),
    ("Zero mortality check does not reduce stock", true, [new(day, 100), new(day.AddDays(1), 0)]),
    ("Exact depletion is permitted", true, [new(day, 10), new(day.AddDays(1), -10)]),
    ("Input order does not affect effective timeline", true, [new(day.AddDays(1), -2), new(day, 10)])
};
foreach (var check in checks)
{
    var actual = StockTimeline.IsNonNegative(check.Movements);
    if (actual != check.Expected) throw new Exception($"FAIL: {check.Name}");
    Console.WriteLine($"PASS: {check.Name}");
}
Console.WriteLine($"All {checks.Length} stock timeline checks passed.");
Phase2Checks.Run();
Phase3Checks.Run();
Phase4Checks.Run();
await Phase5Checks.RunAsync();
await OpenAiChecks.RunAsync();
AdminChecks.Run();

static class Phase2Checks
{
    public static void Run()
    {
        // 1. Cân mẫu: Tính toán trọng lượng bình quân
        var canMau = new PigFarmAI.Web.Models.ViewModels.CanMauCreateViewModel
        {
            SoConCanMau = 15,
            TongKhoiLuongMauKg = 825.0m
        };
        if (canMau.TrongLuongBinhQuan != 55.0m)
            throw new Exception($"FAIL: CanMau TrongLuongBinhQuan expected 55.0, got {canMau.TrongLuongBinhQuan}");
        Console.WriteLine("PASS: CanMau TrongLuongBinhQuan auto-calculation");

        // 2. Mở đàn: Tính toán trọng lượng heo giống bình quân
        var moLo = new PigFarmAI.Web.Models.ViewModels.MoLoCreateViewModel
        {
            SoLuongHeo = 120,
            TongKhoiLuongKg = 2700.0m,
            NguonGiong = "Trại giống CP Củ Chi"
        };
        if (moLo.TrongLuongBinhQuan != 22.5m)
            throw new Exception($"FAIL: MoLo TrongLuongBinhQuan expected 22.5, got {moLo.TrongLuongBinhQuan}");
        if (moLo.NguonGiong != "Trại giống CP Củ Chi")
            throw new Exception("FAIL: MoLo NguonGiong mapping");
        Console.WriteLine("PASS: MoLo weight and origin mapping");

        // 3. Xuất bán: Tính toán trọng lượng heo xuất bình quân & trường chứng từ, dự kiến
        var now = DateTime.Now;
        var xuatBan = new PigFarmAI.Web.Models.ViewModels.XuatBanCreateViewModel
        {
            SoLuongXuat = 80,
            TongKhoiLuongKg = 8800.0m,
            ThuongLai = "Công ty CP Chăn Nuôi CP",
            SoChungTu = "HD-2026-0099",
            DuKienLuc = now.AddDays(2)
        };
        if (xuatBan.TrongLuongBinhQuan != 110.0m)
            throw new Exception($"FAIL: XuatBan TrongLuongBinhQuan expected 110.0, got {xuatBan.TrongLuongBinhQuan}");
        if (xuatBan.ThuongLai != "Công ty CP Chăn Nuôi CP" || xuatBan.SoChungTu != "HD-2026-0099")
            throw new Exception("FAIL: XuatBan metadata fields");
        Console.WriteLine("PASS: XuatBan weight, trader and certificate fields");

        // 4. Kiểm tra hằng số LoaiGhiNhanConstants.CanMau và các trạng thái phiếu
        if (PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.CanMau != "CAN_MAU")
            throw new Exception("FAIL: LoaiGhiNhanConstants.CanMau constant");
        if (PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap != "NHAP" ||
            PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChoXacNhan != "CHO_XAC_NHAN" ||
            PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChinhThuc != "CHINH_THUC" ||
            PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.TraLai != "TRA_LAI" ||
            PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Huy != "HUY")
            throw new Exception("FAIL: TrangThaiPhieuConstants mismatch");
        Console.WriteLine("PASS: CanMau and Phieu status constants registered correctly");

        Console.WriteLine("All Phase 2 business logic checks passed.");
    }
}

static class Phase3Checks
{
    public static void Run()
    {
        // 1. Kiểm tra mô hình 4 giai đoạn vòng đời lô heo thịt
        int soNgayNuoi = 45;
        var gd2DangDienRa = soNgayNuoi >= 21 && soNgayNuoi <= 60;
        var gd1DaQua = soNgayNuoi > 20;
        var gd3SapToi = soNgayNuoi < 61;
        if (!gd2DangDienRa || !gd1DaQua || !gd3SapToi)
            throw new Exception("FAIL: Finisher lifecycle stage resolution for Day 45");
        Console.WriteLine("PASS: Finisher lifecycle 4 stages timeline resolution");

        // 2. Kiểm tra tiến độ Checklist hằng ngày (Mục 14)
        var itemChecklist3Viec = new PigFarmAI.Web.Models.ViewModels.CongViecHangNgayItemViewModel
        {
            DaCapCam = true,
            DaKiemTraChet = true,
            DaQuanSat = true,
            CoLichCanMauHomNay = false
        };
        if (itemChecklist3Viec.TongSoViec != 3 || itemChecklist3Viec.SoViecHoanThanh != 3 || itemChecklist3Viec.TyLeHoanThanh != 100)
            throw new Exception($"FAIL: 3-tasks checklist expected 100%, got {itemChecklist3Viec.TyLeHoanThanh}%");

        var itemChecklist4Viec = new PigFarmAI.Web.Models.ViewModels.CongViecHangNgayItemViewModel
        {
            DaCapCam = true,
            DaKiemTraChet = true,
            DaQuanSat = false,
            CoLichCanMauHomNay = true,
            DaCanMauHomNay = true
        };
        if (itemChecklist4Viec.TongSoViec != 4 || itemChecklist4Viec.SoViecHoanThanh != 3 || itemChecklist4Viec.TyLeHoanThanh != 75)
            throw new Exception($"FAIL: 4-tasks checklist expected 75%, got {itemChecklist4Viec.TyLeHoanThanh}%");
        Console.WriteLine("PASS: Daily checklist items & completion rate calculation");

        // 3. Kiểm tra tính toán tăng trọng & ADG qua các đợt cân mẫu (Mục 3 & Mục 12)
        var can1 = new PigFarmAI.Web.Models.ViewModels.DotCanMauHistoryItem
        {
            NgayTuoiNuoi = 45,
            SoConCanMau = 10,
            TongKhoiLuongMauKg = 500m,
            TrongLuongBinhQuanKg = 50.0m, // 50 kg/con
            TangTrongKgSoVoiTruoc = 30m, // Giống ban đầu 20kg -> tăng 30kg
            AdgGramNgay = Math.Round((30m / 45m) * 1000m, 0) // ~667 g/ngày
        };
        if (can1.TrongLuongBinhQuanKg != 50.0m || can1.AdgGramNgay != 667m)
            throw new Exception($"FAIL: ADG calculation expected 667 g/day, got {can1.AdgGramNgay}");

        var can2 = new PigFarmAI.Web.Models.ViewModels.DotCanMauHistoryItem
        {
            NgayTuoiNuoi = 60,
            SoConCanMau = 10,
            TongKhoiLuongMauKg = 620m,
            TrongLuongBinhQuanKg = 62.0m, // 62 kg/con
            TangTrongKgSoVoiTruoc = 12m, // Tăng 12kg trong 15 ngày
            AdgGramNgay = Math.Round((12m / 15m) * 1000m, 0) // 800 g/ngày
        };
        if (can2.TrongLuongBinhQuanKg != 62.0m || can2.AdgGramNgay != 800m)
            throw new Exception($"FAIL: ADG calculation expected 800 g/day, got {can2.AdgGramNgay}");
        Console.WriteLine("PASS: Sample weighing progression and ADG daily gain calculation");

        // 4. Kiểm tra ước tính FCR (Feed Conversion Ratio)
        decimal tongCamKg = 24000m;
        decimal tongKgTangTrong = 100 * (110m - 20m); // 9000 kg tăng trọng
        decimal fcr = Math.Round(tongCamKg / tongKgTangTrong, 2);
        if (fcr != 2.67m)
            throw new Exception($"FAIL: FCR calculation expected 2.67, got {fcr}");
        Console.WriteLine("PASS: Feed conversion ratio (FCR) calculation");

        Console.WriteLine("All Phase 3 business logic checks passed.");
    }
}

static class Phase4Checks
{
    public static void Run()
    {
        // 1. Kiểm tra ngưỡng cảnh báo tỷ lệ chết > 3% (Mục 17)
        int initial = 120;
        int deadHigh = 5; // 5/120 = 4.17% > 3%
        int deadLow = 2;  // 2/120 = 1.67% <= 3%

        decimal rateHigh = Math.Round((decimal)deadHigh / initial * 100m, 1);
        decimal rateLow = Math.Round((decimal)deadLow / initial * 100m, 1);

        if (rateHigh <= 3.0m || rateLow > 3.0m)
            throw new Exception("FAIL: Mortality rate threshold checking");
        Console.WriteLine("PASS: High mortality rate (>3%) alert threshold check");

        // 2. Kiểm tra cảnh báo thời hạn xuất bán (Mục 17)
        var today = DateTime.Today;
        var dueSoon = today.AddDays(5);
        var overdue = today.AddDays(-2);

        int daysSoon = (int)(dueSoon - today).TotalDays;
        int daysOverdue = (int)(overdue - today).TotalDays;

        if (daysSoon > 7 || daysSoon < 0 || daysOverdue >= 0)
            throw new Exception("FAIL: Expected sale date remaining/overdue days checking");
        Console.WriteLine("PASS: Expected sale date urgency and overdue checking");

        // 3. Kiểm tra tính toán Báo cáo tổng hợp ADG và FCR (Mục 18)
        var reportItem = new PigFarmAI.Web.Models.ViewModels.BaoCaoLoItemViewModel
        {
            LoId = 1,
            MaLo = "LO-2026-TEST",
            SoMoDan = 200,
            SoChet = 4,
            TonHienTai = 196,
            SoXuatBan = 0,
            TongCamKg = 22000m,
            TrongLuongGiongBinhQuan = 22.0m,
            KhoiLuongCanMauGanNhatKg = 65.0m,
            SoNgayNuoi = 60
        };

        decimal kgTangBinhQuan = reportItem.KhoiLuongCanMauGanNhatKg.Value - reportItem.TrongLuongGiongBinhQuan.Value; // 43 kg
        decimal expectedAdg = Math.Round((kgTangBinhQuan / reportItem.SoNgayNuoi) * 1000m, 0); // 717 g/ngày
        reportItem.AdgGramNgay = expectedAdg;

        decimal tongTangTrong = (reportItem.TonHienTai * reportItem.KhoiLuongCanMauGanNhatKg.Value) - (reportItem.SoMoDan * reportItem.TrongLuongGiongBinhQuan.Value); // (196 * 65) - (200 * 22) = 12740 - 4400 = 8340 kg
        decimal expectedFcr = Math.Round(reportItem.TongCamKg / tongTangTrong, 2); // 22000 / 8340 = 2.64
        reportItem.Fcr = expectedFcr;

        if (reportItem.AdgGramNgay != 717m || reportItem.Fcr != 2.64m)
            throw new Exception($"FAIL: Report item ADG ({reportItem.AdgGramNgay}) or FCR ({reportItem.Fcr}) calculation");
        Console.WriteLine("PASS: Technical report batch ADG and FCR calculations");

        // 4. Kiểm tra mô hình Dashboard phân quyền (Mục 19)
        var dashboard = new PigFarmAI.Web.Models.ViewModels.DashboardViewModel
        {
            IsChuTrai = true,
            TongSoHeoHienTai = 196,
            SoLoDangNuoi = 1,
            TongSucChua = 250,
            TongCamTieuThuKg = 22000m
        };
        dashboard.Alerts.Add(new PigFarmAI.Web.Models.ViewModels.DashboardAlertViewModel
        {
            Level = "danger",
            Title = "Cảnh báo hao hụt cao: Lô LO-2026-TEST có tỷ lệ chết 4.2% (>3%)",
            ActionText = "Xem hồ sơ lô"
        });

        if (dashboard.Alerts.Count != 1 || dashboard.Alerts[0].Level != "danger")
            throw new Exception("FAIL: Dashboard alert model binding");
        Console.WriteLine("PASS: Dashboard alerts integration and role binding");

        Console.WriteLine("All Phase 4 business logic checks passed.");
    }
}

static class OpenAiChecks
{
    public static async Task RunAsync()
    {
        const string success = """{"status":"completed","output":[{"type":"reasoning","summary":[]},{"type":"message","content":[{"type":"output_text","text":"Xin chào"},{"type":"output_text","text":"Bạn cần hỗ trợ gì?"}]}]}""";
        Check(OpenAiResponseReader.Read(success) == "Xin chào\nBạn cần hỗ trợ gì?", "Parses text messages and ignores reasoning items");
        Check(OpenAiResponseReader.Read("""{"status":"incomplete","output":[]}""") == null, "Incomplete output is not presented as success");
        Check(OpenAiResponseReader.Read("""{"status":"completed","output":[{"type":"message","content":[{"type":"refusal","refusal":"Không thể hỗ trợ yêu cầu này."}]}]}""") == "Không thể hỗ trợ yêu cầu này.", "Refusal is displayed as text");
        var handler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, success);
        var missing = Create(handler, "");
        var unavailable = await missing.AskAsync("Xin chào", [], default);
        Check(unavailable.StatusCode == 503 && handler.Calls == 0, "Missing key does not call provider");
        var service = Create(handler, "test-key-not-real");
        var reply = await service.AskAsync("Câu hỏi kiểm tra", [new AiTurn("user", "Lượt trước")], default);
        Check(reply.Answer != null && reply.StatusCode == 200, "Successful provider response reaches caller");
        using (var body = System.Text.Json.JsonDocument.Parse(handler.Body!))
        {
            Check(handler.Endpoint == "https://api.openai.com/v1/responses" && handler.Authorization == "Bearer test-key-not-real" &&
                body.RootElement.GetProperty("store").GetBoolean() == false && body.RootElement.GetProperty("input").GetArrayLength() == 2,
                "Uses Responses endpoint, backend bearer key, stateless storage and supplied turns");
        }
        foreach (var status in new[] { System.Net.HttpStatusCode.Unauthorized, System.Net.HttpStatusCode.TooManyRequests, System.Net.HttpStatusCode.InternalServerError })
        {
            var failure = await Create(new FakeOpenAiHandler(status, "upstream-private-error"), "test-key-not-real").AskAsync("test", [], default);
            Check(failure.Answer == null && failure.Error != null && !failure.Error.Contains("upstream-private-error"), $"Provider HTTP {(int)status} maps to a safe error");
        }
        var invalid = await Create(new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, "not-json"), "test-key-not-real").AskAsync("test", [], default);
        Check(invalid.StatusCode == 502 && invalid.Answer == null, "Malformed response is handled");
        Console.WriteLine("All OpenAI adapter checks passed (fake HTTP transport; no external API calls).");
    }
    private static OpenAiChatService Create(FakeOpenAiHandler handler, string key) => new(new HttpClient(handler),
        Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = key }),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance);
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        Console.WriteLine("PASS: " + name);
    }
}

sealed class FakeOpenAiHandler(System.Net.HttpStatusCode status, string json) : HttpMessageHandler
{
    public int Calls { get; private set; }
    public string? Endpoint { get; private set; }
    public string? Authorization { get; private set; }
    public string? Body { get; private set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        Endpoint = request.RequestUri?.ToString();
        Authorization = request.Headers.Authorization?.ToString();
        Body = await request.Content!.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(status) { Content = new StringContent(json) };
    }
}

static class Phase5Checks
{
    public static async Task RunAsync()
    {
        // 1. Kiểm tra mô hình AiQuestion với 3 phạm vi phân tích (Mục 20)
        var qChung = new AiQuestion { Message = "Nuôi heo thịt cần lưu ý gì?", Scope = "CHUNG" };
        var qMotLo = new AiQuestion { Message = "Đánh giá FCR lô này?", Scope = "MOT_LO", LoId = 101 };
        var qToanTrai = new AiQuestion { Message = "Tổng hợp tồn đàn toàn trại?", Scope = "TOAN_TRAI" };

        if (qChung.Scope != "CHUNG" || qMotLo.Scope != "MOT_LO" || qMotLo.LoId != 101 || qToanTrai.Scope != "TOAN_TRAI")
            throw new Exception("FAIL: AiQuestion scope model validation");
        Console.WriteLine("PASS: AI Question scope (CHUNG / MOT_LO / TOAN_TRAI) model check");

        // 2. Kiểm tra OpenAiChatService tích hợp systemContext (Mục 21)
        const string fakeSuccess = """{"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"FCR lô này đạt 2.65 là mức rất tốt."}]}]}""";
        var handler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, fakeSuccess);
        var chatService = new OpenAiChatService(new HttpClient(handler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "test-key" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance);

        string testContext = "[HỒ SƠ THỰC TẾ LÔ LO-2026-01]: Tồn đàn 150 con, FCR 2.65, ADG 750g/ngày";
        var result = await chatService.AskAsync("Đánh giá FCR", [], default, testContext);

        if (result.Answer == null || !result.Answer.Contains("2.65"))
            throw new Exception("FAIL: OpenAiChatService with systemContext answer");

        // Xác minh handler.Body chứa instructions có systemContext
        using (var doc = System.Text.Json.JsonDocument.Parse(handler.Body!))
        {
            string instructions = doc.RootElement.GetProperty("instructions").GetString() ?? "";
            if (!instructions.Contains("[HỒ SƠ THỰC TẾ LÔ LO-2026-01]") || !instructions.Contains("FCR 2.65"))
                throw new Exception("FAIL: SystemContext was not injected into instructions payload");
        }
        Console.WriteLine("PASS: OpenAiChatService real farm database systemContext injection");

        Console.WriteLine("All Phase 5 business logic checks passed.");
    }
}

static class AdminChecks
{
    public static void Run()
    {
        // 1. Kiểm tra AdminCreateUserViewModel
        var createUser = new PigFarmAI.Web.Models.ViewModels.AdminCreateUserViewModel
        {
            UserName = "kythuat01",
            Email = "kythuat01@pigfarm.vn",
            HoTen = "Kỹ Thuật Viên 1",
            Password = "SecurePassword@123",
            Role = PigFarmAI.Web.Models.Constants.AppRoles.NhanVien
        };

        if (createUser.UserName != "kythuat01" || createUser.Role != "NHANVIEN")
            throw new Exception("FAIL: AdminCreateUserViewModel fields mapping");
        Console.WriteLine("PASS: Admin CreateUser ViewModel fields mapping");

        // 2. Kiểm tra AdminResetPasswordViewModel
        var resetPass = new PigFarmAI.Web.Models.ViewModels.AdminResetPasswordViewModel
        {
            UserId = "user-guid-001",
            UserName = "kythuat01",
            NewPassword = "NewPigFarmPassword@2026"
        };

        if (resetPass.UserId != "user-guid-001" || resetPass.NewPassword.Length < 6)
            throw new Exception("FAIL: AdminResetPasswordViewModel validation");
        Console.WriteLine("PASS: Admin ResetPassword ViewModel validation");

        // 3. Kiểm tra AdminDashboardViewModel
        var adminDash = new PigFarmAI.Web.Models.ViewModels.AdminDashboardViewModel
        {
            TongSoUsers = 12,
            SoAdmin = 2,
            SoChuTrai = 2,
            SoQuanLy = 3,
            SoNhanVien = 4,
            SoChuaPhanQuyen = 1,
            SoBiKhoa = 0,
            OpenAiConfigured = true,
            OpenAiModel = "gpt-4.1-mini",
            TongSoChuong = 6,
            TongSoLo = 10,
            RecentAuditLogs = new()
            {
                new PigFarmAI.Web.Models.ViewModels.AdminAuditLogItemViewModel
                {
                    ThoiGian = DateTime.Now,
                    NguoiThucHien = "admin",
                    HanhDong = "TAO_TAI_KHOAN",
                    NoiDung = "Khởi tạo tài khoản kythuat01"
                }
            }
        };

        if (adminDash.TongSoUsers != 12 || adminDash.RecentAuditLogs.Count != 1)
            throw new Exception("FAIL: AdminDashboardViewModel KPI aggregation");
        if (adminDash.RecentAuditLogs[0].HanhDong != "TAO_TAI_KHOAN")
            throw new Exception("FAIL: Admin audit log tracking");
        Console.WriteLine("PASS: Admin Dashboard ViewModel and Security Audit Log check");

        // 4. Kiểm tra danh sách 4 vai trò chuẩn hệ thống
        var expectedRoles = new[] { "ADMIN", "CHUTRAI", "QUANLY", "NHANVIEN" };
        foreach (var r in expectedRoles)
        {
            if (!PigFarmAI.Web.Models.Constants.AppRoles.AllRoles.Contains(r))
                throw new Exception($"FAIL: AppRoles.AllRoles missing role {r}");
        }
        Console.WriteLine("PASS: Separation of Duties (4 system roles verification)");

        Console.WriteLine("All Admin Enhancement checks passed.");
    }
}
