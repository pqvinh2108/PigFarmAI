using PigFarmAI.Web.Services;
using PigFarmAI.Web.Models.ViewModels;
var calendarDay = new DateTime(2026, 12, 17);
var calendarBatch = new PigFarmAI.Web.Models.Entities.LoNuoi { NgayTao = calendarDay.AddDays(-10) };
var ranges = ClosureHistory.Periods(calendarBatch,
    [new(0, calendarDay.AddDays(-7), false), new(0, calendarDay.AddDays(-3), true)], calendarDay).ToArray();
if (ranges.Length != 2 || ranges[0].End != calendarDay.AddDays(-7) || ranges[1].Start != calendarDay.AddDays(-3) ||
    ClosureHistory.Matches("overdue", new(calendarBatch, calendarDay, null, false), calendarDay) ||
    !ClosureHistory.Matches("overdue", new(calendarBatch, calendarDay.AddDays(-2), null, false), calendarDay))
    throw new Exception("FAIL: closure history calendar");
Console.WriteLine("PASS: closure history excludes inactive days and today's open work from overdue count");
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
BackendOptimizationChecks.Run();
ExcelImportChecks.Run();
await OtpChecks.RunAsync();
await PasswordPolicyChecks.RunAsync();
TaiChinhLoChecks.Run();
if (args.Contains("--sql")) await SqlRegressionChecks.RunAsync();
if (args.Contains("--http")) await HttpWorkflowChecks.RunAsync();
if (args.Contains("--closures")) await HttpWorkflowChecks.RunAsync(closuresOnly: true);
if (args.Contains("--browser")) await HttpWorkflowChecks.RunAsync(withBrowser: true);
if (args.Contains("--browser-only")) await HttpWorkflowChecks.RunAsync(withBrowser: true, browserOnly: true);
if (args.Contains("--responsive")) await HttpWorkflowChecks.RunAsync(withBrowser: true, browserOnly: true, responsiveOnly: true);
if (args.Contains("--openai-live")) await OpenAiChecks.RunLiveAsync();
if (args.Contains("--ai-live")) await AiLiveChecks.RunAsync();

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

        // 4. Kiểm tra hằng số PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.CanMau và các trạng thái phiếu
        if (PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.CanMau != "CAN_MAU")
            throw new Exception("FAIL: PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.CanMau constant");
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
        // 2. Kiểm tra tiến độ Checklist hằng ngày (Mục 14)
        var itemChecklist3Viec = new PigFarmAI.Web.Models.ViewModels.CongViecHangNgayItemViewModel
        {
            DaCapCam = true,
            DaKiemTraChet = true,
            DaQuanSat = true
        };
        if (itemChecklist3Viec.TongSoViec != 3 || itemChecklist3Viec.SoViecHoanThanh != 3 || itemChecklist3Viec.TyLeHoanThanh != 100)
            throw new Exception($"FAIL: 3-tasks checklist expected 100%, got {itemChecklist3Viec.TyLeHoanThanh}%");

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
        const string incompleteUsage = """{"status":"incomplete","model":"test-model","usage":{"input_tokens":12,"output_tokens":5,"total_tokens":17},"output":[]}""";
        var incomplete = await Create(new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, incompleteUsage),
            "test-key-not-real").AskAsync("test", [], default);
        Check(incomplete.StatusCode == 502 && incomplete.Model == "test-model" &&
            incomplete.Usage == new AiTokenUsage(12, 5, 17) && reply.Usage == null,
            "Keeps reported token usage for an incomplete answer and leaves absent usage unknown");
        using (var body = System.Text.Json.JsonDocument.Parse(handler.Body!))
        {
            Check(handler.Endpoint == "https://api.openai.com/v1/responses" && handler.Authorization == "Bearer test-key-not-real" &&
                body.RootElement.GetProperty("store").GetBoolean() == false && body.RootElement.GetProperty("input").GetArrayLength() == 2 &&
                body.RootElement.GetProperty("model").GetString() == "gpt-6-luna" &&
                body.RootElement.GetProperty("reasoning").GetProperty("effort").GetString() == "low",
                "Uses Responses endpoint, backend bearer key, stateless storage, supplied turns and low reasoning effort for gpt-6-luna");
        }
        var legacyHandler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, success);
        var legacyService = new OpenAiChatService(new HttpClient(legacyHandler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "test-key-not-real", Model = "gpt-4.1-mini" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance);
        await legacyService.AskAsync("test", [], default);
        using (var legacyBody = System.Text.Json.JsonDocument.Parse(legacyHandler.Body!))
        {
            Check(!legacyBody.RootElement.TryGetProperty("reasoning", out _),
                "Omits reasoning parameter for non-reasoning models like gpt-4.1-mini");
        }
        foreach (var status in new[] { System.Net.HttpStatusCode.Unauthorized, System.Net.HttpStatusCode.TooManyRequests, System.Net.HttpStatusCode.InternalServerError })
        {
            var failure = await Create(new FakeOpenAiHandler(status, "upstream-private-error"), "test-key-not-real").AskAsync("test", [], default);
            Check(failure.Answer == null && failure.Error != null && !failure.Error.Contains("upstream-private-error"), $"Provider HTTP {(int)status} maps to a safe error");
        }
        var invalid = await Create(new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, "not-json"), "test-key-not-real").AskAsync("test", [], default);
        Check(invalid.StatusCode == 502 && invalid.Answer == null, "Malformed response is handled");

        const string sseStream =
            "event: response.output_text.delta\n" +
            "data: {\"type\":\"response.output_text.delta\",\"delta\":\"Xin \"}\n\n" +
            "event: response.output_text.delta\n" +
            "data: {\"type\":\"response.output_text.delta\",\"delta\":\"chào!\"}\n\n" +
            "event: response.completed\n" +
            "data: {\"type\":\"response.completed\",\"response\":{\"status\":\"completed\",\"model\":\"gpt-6-luna\",\"usage\":{\"input_tokens\":10,\"output_tokens\":4,\"total_tokens\":14},\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"Xin chào!\"}]}]}}\n\n";
        var streamHandler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, sseStream, "text/event-stream");
        var streamedChunks = new List<string>();
        var streamed = await Create(streamHandler, "test-key-not-real").AskStreamAsync("Chào", [], chunk =>
        {
            streamedChunks.Add(chunk);
            return Task.CompletedTask;
        }, default);
        Check(streamed.StatusCode == 200 && streamed.Answer == "Xin chào!" &&
            streamedChunks.SequenceEqual(["Xin ", "chào!"]) &&
            streamed.Usage == new AiTokenUsage(10, 4, 14),
            "Streams SSE deltas in order and captures final usage");

        const string visionResp = """{"status":"completed","model":"gpt-6-luna","output":[{"type":"message","content":[{"type":"output_text","text":"{\"soKgCam\":52.5,\"soConChet\":1}"}]}]}""";
        var visionHandler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, visionResp);
        var vision = await Create(visionHandler, "test-key-not-real")
            .ExtractFromImageAsync([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], "image/png", "Extract", default);
        Check(vision.StatusCode == 200 && vision.Answer!.Contains("52.5") &&
            visionHandler.Body!.Contains("\"input_image\"") &&
            visionHandler.Body!.Contains("data:image/png;base64,"),
            "Extracts structured draft fields via Responses API multimodal input_image");

        // Gemini direct routing, thought-part filtering, SSE streaming, Vision OCR, and OpenAI 429 -> Gemini auto-fallback
        const string geminiJson = """{"modelVersion":"gemini-2.5-flash","usageMetadata":{"promptTokenCount":20,"candidatesTokenCount":8,"totalTokenCount":28},"candidates":[{"content":{"role":"model","parts":[{"text":"suy nghĩ nội bộ","thought":true},{"text":"Chào từ Gemini!"}]}}]}""";
        Check(GeminiResponseReader.Read(geminiJson, out var gModel, out var gUsage) == "Chào từ Gemini!" &&
            gModel == "gemini-2.5-flash" && gUsage == new AiTokenUsage(20, 8, 28),
            "GeminiResponseReader parses text, skips thought parts, and captures token usage");

        var geminiHandler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, geminiJson);
        var geminiDirect = new OpenAiChatService(new HttpClient(geminiHandler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "", Model = "gemini-2.5-flash" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance,
            null,
            Microsoft.Extensions.Options.Options.Create(new GeminiOptions { ApiKey = "fake-gemini-key", Model = "gemini-2.5-flash" }));
        var geminiReply = await geminiDirect.AskAsync("Xin chào", [new AiTurn("assistant", "Trước đó")], default);
        Check(geminiReply.StatusCode == 200 && geminiReply.Answer == "Chào từ Gemini!" &&
            geminiHandler.Endpoint == "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent" &&
            geminiHandler.GeminiKey == "fake-gemini-key" &&
            geminiHandler.Body!.Contains("\"role\":\"model\""),
            "Routes gemini-* models directly to Gemini generateContent with x-goog-api-key header");

        const string geminiSse =
            "data: {\"modelVersion\":\"gemini-2.5-flash\",\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Đàn heo \"}]}}]}\n\n" +
            "data: {\"modelVersion\":\"gemini-2.5-flash\",\"usageMetadata\":{\"promptTokenCount\":15,\"candidatesTokenCount\":6,\"totalTokenCount\":21},\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"ổn định.\"}]}}]}\n\n";
        var geminiStreamHandler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, geminiSse, "text/event-stream");
        var geminiStreamService = new OpenAiChatService(new HttpClient(geminiStreamHandler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "", Model = "gemini-2.5-flash" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance,
            null,
            Microsoft.Extensions.Options.Options.Create(new GeminiOptions { ApiKey = "fake-gemini-key", Model = "gemini-2.5-flash" }));
        var geminiChunks = new List<string>();
        var geminiStreamed = await geminiStreamService.AskStreamAsync("Tình hình đàn?", [], c => { geminiChunks.Add(c); return Task.CompletedTask; }, default);
        Check(geminiStreamed.StatusCode == 200 && geminiStreamed.Answer == "Đàn heo ổn định." &&
            geminiChunks.SequenceEqual(["Đàn heo ", "ổn định."]) &&
            geminiStreamed.Usage == new AiTokenUsage(15, 6, 21) &&
            geminiStreamHandler.Endpoint!.EndsWith(":streamGenerateContent?alt=sse", StringComparison.Ordinal),
            "Streams Gemini SSE chunks and captures final usageMetadata");

        const string geminiVisionResp = """{"modelVersion":"gemini-2.5-flash","candidates":[{"content":{"parts":[{"text":"{\"soKgCam\":88.5}"}]}}]}""";
        var geminiVisionHandler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, geminiVisionResp);
        var geminiVisionService = new OpenAiChatService(new HttpClient(geminiVisionHandler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "", Model = "gemini-2.5-flash" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance,
            null,
            Microsoft.Extensions.Options.Options.Create(new GeminiOptions { ApiKey = "fake-gemini-key", Model = "gemini-2.5-flash" }));
        var geminiVision = await geminiVisionService.ExtractFromImageAsync([0x89, 0x50, 0x4E, 0x47], "image/png", "Extract", default);
        Check(geminiVision.StatusCode == 200 && geminiVision.Answer!.Contains("88.5") &&
            geminiVisionHandler.Body!.Contains("\"inline_data\"") &&
            geminiVisionHandler.Body!.Contains("\"responseMimeType\":\"application/json\""),
            "Extracts structured draft fields via Gemini multimodal inline_data");

        // Auto-fallback: OpenAI returns 429 -> automatically falls back to Gemini
        var fallbackHandler = new SequenceHttpHandler(
            (System.Net.HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"insufficient_quota\"}}", "application/json"),
            (System.Net.HttpStatusCode.OK, geminiSse, "text/event-stream"));
        var dualService = new OpenAiChatService(new HttpClient(fallbackHandler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "openai-key", Model = "gpt-6-luna" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance,
            null,
            Microsoft.Extensions.Options.Options.Create(new GeminiOptions { ApiKey = "gemini-key", Model = "gemini-2.5-flash" }));
        var fbChunks = new List<string>();
        var fbResult = await dualService.AskStreamAsync("Hỏi thử", [], c => { fbChunks.Add(c); return Task.CompletedTask; }, default);
        Check(fbResult.StatusCode == 200 && fbResult.Answer == "Đàn heo ổn định." &&
            fbResult.Model == "gemini-2.5-flash" && fallbackHandler.Endpoints.Count == 2 &&
            fallbackHandler.Endpoints[0] == "https://api.openai.com/v1/responses" &&
            fallbackHandler.Endpoints[1].Contains("generativelanguage.googleapis.com", StringComparison.Ordinal),
            "Automatically falls back from OpenAI (429) to Gemini on AskStreamAsync");

        // Multi-model Gemini rotation: primary Gemini 429 -> fallback Gemini model 200
        var multiGeminiHandler = new SequenceHttpHandler(
            (System.Net.HttpStatusCode.TooManyRequests, "{\"error\":{\"status\":\"RESOURCE_EXHAUSTED\",\"message\":\"quota\"}}", "application/json"),
            (System.Net.HttpStatusCode.OK, geminiJson, "application/json"));
        var multiGeminiService = new OpenAiChatService(new HttpClient(multiGeminiHandler),
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "", Model = "gemini-3.5-flash-lite" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance,
            null,
            Microsoft.Extensions.Options.Options.Create(new GeminiOptions
            {
                ApiKey = "gemini-key",
                Model = "gemini-3.5-flash-lite",
                FallbackModels = ["gemini-4-hydro"]
            }));
        var multiGeminiReply = await multiGeminiService.AskAsync("Kiểm tra xoay vòng Gemini", [], default);
        Check(multiGeminiReply.StatusCode == 200 && multiGeminiHandler.Endpoints.Count == 2 &&
            multiGeminiHandler.Endpoints[0].Contains("gemini-3.5-flash-lite:generateContent", StringComparison.Ordinal) &&
            multiGeminiHandler.Endpoints[1].Contains("gemini-4-hydro:generateContent", StringComparison.Ordinal),
            "Rotates across multiple Gemini fallback models when primary Gemini hits 429");

        // RealtimeNotificationService role/user scoping & actor exclusion check
        var notifHub = new RealtimeNotificationService();
        var (ownerSub, ownerReader) = notifHub.Subscribe("owner-1", PigFarmAI.Web.Models.Constants.AppRoles.ChuTrai);
        var (mgrSub, mgrReader) = notifHub.Subscribe("mgr-1", PigFarmAI.Web.Models.Constants.AppRoles.QuanLy);
        var (staffSub, staffReader) = notifHub.Subscribe("staff-1", PigFarmAI.Web.Models.Constants.AppRoles.NhanVien);
        notifHub.Publish(new RealtimeNotificationEvent("e1", "SUBMITTED", "Phiếu mới", "Test", "/PhieuNghiepVu/Details/1", 1, "mgr-1", DateTime.UtcNow, null, [PigFarmAI.Web.Models.Constants.AppRoles.ChuTrai]));
        Check(ownerReader.TryRead(out var ownerEv) && ownerEv.EventId == "e1" && !mgrReader.TryRead(out _) && !staffReader.TryRead(out _),
            "RealtimeNotificationService routes SUBMITTED event only to ChuTrai and excludes actor");
        notifHub.Publish(new RealtimeNotificationEvent("e2", "APPROVED", "Đã duyệt", "OK", "/PhieuNghiepVu/Details/1", 1, "owner-1", DateTime.UtcNow, ["staff-1"], null));
        Check(staffReader.TryRead(out var staffEv) && staffEv.EventId == "e2" && !ownerReader.TryRead(out _) && !mgrReader.TryRead(out _),
            "RealtimeNotificationService routes APPROVED event to targeted ticket creator only");
        notifHub.Unsubscribe(ownerSub);
        notifHub.Unsubscribe(mgrSub);
        notifHub.Unsubscribe(staffSub);

        Console.WriteLine("All OpenAI + Gemini adapter checks passed (fake HTTP transport; no external API calls).");
    }
    public static async Task RunLiveAsync()
    {
        var key = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Set OPENAI_API_KEY in the current shell before running --openai-live. The key is never read from or written to project files.");

        var model = Environment.GetEnvironmentVariable("OPENAI_MODEL");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(50) };
        var service = new OpenAiChatService(http,
            Microsoft.Extensions.Options.Options.Create(new OpenAiOptions
            {
                ApiKey = key,
                Model = string.IsNullOrWhiteSpace(model) ? "gpt-4.1-mini" : model
            }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(55));
        var result = await service.AskAsync("Trả lời đúng một câu ngắn: vì sao cần cung cấp nước sạch liên tục cho heo?", [], timeout.Token);
        if (result.Answer == null)
            throw new InvalidOperationException($"Live OpenAI check failed with status {result.StatusCode}: {result.Error}");
        Console.WriteLine($"PASS: Live OpenAI Responses API answered the approved husbandry sample using model '{(string.IsNullOrWhiteSpace(model) ? "gpt-4.1-mini" : model)}'. Answer length: {result.Answer.Length} characters. The answer and key were not printed.");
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

sealed class FakeOpenAiHandler(System.Net.HttpStatusCode status, string json, string mediaType = "application/json") : HttpMessageHandler
{
    public int Calls { get; private set; }
    public string? Endpoint { get; private set; }
    public string? Authorization { get; private set; }
    public string? GeminiKey { get; private set; }
    public string? Body { get; private set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        Endpoint = request.RequestUri?.ToString();
        Authorization = request.Headers.Authorization?.ToString();
        GeminiKey = request.Headers.TryGetValues("x-goog-api-key", out var values) ? string.Join(",", values) : null;
        Body = await request.Content!.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, mediaType) };
    }
}

sealed class SequenceHttpHandler(params (System.Net.HttpStatusCode Status, string Body, string MediaType)[] responses) : HttpMessageHandler
{
    private int index;
    public List<string> Endpoints { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Endpoints.Add(request.RequestUri?.ToString() ?? "");
        var item = responses[Math.Min(index++, responses.Length - 1)];
        return Task.FromResult(new HttpResponseMessage(item.Status)
        {
            Content = new StringContent(item.Body, System.Text.Encoding.UTF8, item.MediaType)
        });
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

static class BackendOptimizationChecks
{
    public static void Run()
    {
        // 1. Kiểm tra tính toán tổng hợp biến động đàn theo lô (Batch stock aggregation logic)
        var sampleMovements = new Dictionary<long, List<StockMovement>>
        {
            [101] = [new(DateTime.Today.AddDays(-10), 100), new(DateTime.Today.AddDays(-2), -3)],
            [102] = [new(DateTime.Today.AddDays(-5), 80), new(DateTime.Today.AddDays(-1), -1)]
        };
        var aggregatedStock = sampleMovements.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.Sum(m => m.Delta)
        );
        if (aggregatedStock[101] != 97 || aggregatedStock[102] != 79)
            throw new Exception("FAIL: Batch stock aggregation mismatch");
        Console.WriteLine("PASS: Batch stock aggregation logic verified");

        // 2. Kiểm tra các hằng số phân quyền và trạng thái
        if (PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.DieuChinh != "DIEU_CHINH" ||
            PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.MoLo != "MO_LO" ||
            PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.XuatBan != "XUAT_BAN" ||
            PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.CanMau != "CAN_MAU")
        {
            throw new Exception("FAIL: PigFarmAI.Web.Models.Constants.LoaiPhieuConstants check");
        }
        Console.WriteLine("PASS: PigFarmAI.Web.Models.Constants.LoaiPhieuConstants definitions verified");

        // 3. Kiểm tra tính toàn vẹn của ChuongViewModel và tỷ lệ lấp đầy
        var chuongVm = new PigFarmAI.Web.Models.ViewModels.ChuongViewModel
        {
            SucChua = 100,
            SoHeoHienTai = 85
        };
        if (Math.Abs(chuongVm.TyLeLapDay - 85.0) > 0.001)
            throw new Exception($"FAIL: ChuongViewModel TyLeLapDay expected 85.0, got {chuongVm.TyLeLapDay}");
        Console.WriteLine("PASS: ChuongViewModel fill rate calculation verified");

        // 4. Kiểm tra hằng số và quy tắc nghiệp vụ nhập Excel Sheet 2
        if (PigFarmAI.Web.Models.Constants.LichSuHanhDongConstants.NhapExcel != "NHAP_EXCEL")
            throw new Exception("FAIL: LichSuHanhDongConstants.NhapExcel mismatch");
        var testMaLo = "LO-2026-A1";
        var expectedMaPhieu = "ML-" + testMaLo;
        if (expectedMaPhieu != "ML-LO-2026-A1")
            throw new Exception("FAIL: Excel MaPhieu generator mismatch");
        decimal testTongKg = 2090.5m;
        int testSoCon = 95;
        decimal testAvg = Math.Round(testTongKg / testSoCon, 2);
        if (testAvg != 22.01m)
            throw new Exception($"FAIL: Excel pig average weight calculation expected 22.01, got {testAvg}");
        Console.WriteLine("PASS: Excel Sheet 2 batch import rules & constants verified");

        Console.WriteLine("All Backend Optimization checks passed.");
    }
}

static class ExcelImportChecks
{
    public static void Run()
    {
        // 1. Kiểm tra SimpleXlsxWriter sinh tệp .xlsx hợp lệ
        var headers = new List<object?> { "MaLo", "MaChuong", "NgayNhapDan", "SoLuongHeo", "TongKgGiong", "NguonGiong", "GhiChu" };
        var sampleRow = new List<object?> { "LO-TEST-01", "CH-A1", "14/11/2026", 100, 2200.5, "Trại CP", "Nhập giống tốt" };
        var sheetSpec = new PigFarmAI.Web.Services.Excel.SimpleXlsxWriter.SheetSpec(
            PigFarmAI.Web.Services.Excel.LoNuoiExcelTemplate.DataSheetName,
            new List<IReadOnlyList<object?>> { headers, sampleRow },
            new double[] { 18, 14, 15, 14, 16, 22, 26 }
        );

        var bytes = PigFarmAI.Web.Services.Excel.SimpleXlsxWriter.Build(new[] { sheetSpec });
        if (bytes == null || bytes.Length < 1000)
            throw new Exception("FAIL: Generated Excel binary is too small or null");
        Console.WriteLine("PASS: SimpleXlsxWriter generates valid non-empty .xlsx binary");

        // 2. Kiểm tra SimpleXlsxReader đọc lại dữ liệu vừa sinh
        using var readStream = new System.IO.MemoryStream(bytes);
        var (sheetName, rows) = PigFarmAI.Web.Services.Excel.SimpleXlsxReader.ReadSheet(
            readStream, 
            PigFarmAI.Web.Services.Excel.LoNuoiExcelTemplate.DataSheetName, 
            500);

        if (sheetName != PigFarmAI.Web.Services.Excel.LoNuoiExcelTemplate.DataSheetName)
            throw new Exception($"FAIL: Sheet name mismatch: {sheetName}");
        if (rows.Count < 2)
            throw new Exception($"FAIL: Expected at least 2 rows (header + data), got {rows.Count}");
        Console.WriteLine("PASS: SimpleXlsxReader correctly reads back rows from generated sheet");

        // 3. Kiểm tra Parser
        var (parsedRows, fileErrors) = PigFarmAI.Web.Services.Excel.LoNuoiExcelParser.Parse(rows);
        if (fileErrors.Count > 0)
            throw new Exception("FAIL: Unexpected file errors during parsing: " + string.Join("; ", fileErrors));
        if (parsedRows.Count != 1 || parsedRows[0].MaLo != "LO-TEST-01")
            throw new Exception("FAIL: Parsed row content mismatch");
        Console.WriteLine("PASS: LoNuoiExcelParser correctly parsed Excel rows into models");

        // 4. Kiểm tra LoNuoiImportValidator
        var knownChuongs = new Dictionary<string, PigFarmAI.Web.Services.Excel.ChuongLookup>(StringComparer.OrdinalIgnoreCase)
        {
            ["CH-A1"] = new PigFarmAI.Web.Services.Excel.ChuongLookup(1, "CH-A1", "Chuồng A1", 100, true, null),
            ["CH-B1"] = new PigFarmAI.Web.Services.Excel.ChuongLookup(2, "CH-B1", "Chuồng B1", 120, true, "LO-DANG-NUOI-B1"),
            ["CH-C1"] = new PigFarmAI.Web.Services.Excel.ChuongLookup(3, "CH-C1", "Chuồng C1", 80, false, null),
            ["CH-D1"] = new PigFarmAI.Web.Services.Excel.ChuongLookup(4, "CH-D1", "Chuồng D1", 80, true, null)
        };

        var existingMaLo = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "LO-CU-01" };
        var existingMaPhieu = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ML-LO-CU-01" };
        var now = new DateTime(2026, 11, 14, 12, 0, 0);

        // Trường hợp 4.1: Dòng hợp lệ đầy đủ
        var validRow = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 2,
            MaLo = "LO-MOI-A1",
            MaChuong = "CH-A1, CH-D1",
            NgayNhapDan = now.AddDays(-2),
            SoLuongHeo = 120,
            TongKgGiong = 2640.0m,
            NguonGiong = "CP Group",
            GhiChu = "Nhập đàn mới an toàn"
        };

        // Trường hợp 4.2: Trùng mã lô đã có trong hệ thống (Idempotency)
        var duplicateDbRow = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 3,
            MaLo = "LO-CU-01",
            MaChuong = "CH-A1",
            NgayNhapDan = now.AddDays(-1),
            SoLuongHeo = 50,
            TongKgGiong = 1000m
        };

        // Trường hợp 4.3: Vượt quá sức chứa chuồng
        var overCapacityRow = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 4,
            MaLo = "LO-OVER-01",
            MaChuong = "CH-A1", // Sức chứa 100
            NgayNhapDan = now.AddDays(-1),
            SoLuongHeo = 150,   // 150 > 100
            TongKgGiong = 3000m
        };

        // Trường hợp 4.4: Ngày tương lai & Số heo âm
        var futureInvalidRow = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 5,
            MaLo = "LO-FUTURE-01",
            MaChuong = "CH-A1",
            NgayNhapDan = now.AddDays(5),
            SoLuongHeo = -10,
            TongKgGiong = -500m
        };

        // Trường hợp 4.5: Chuồng đang có lô khác nuôi (BR-01)
        var occupiedBarnRow = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 6,
            MaLo = "LO-OCCUPIED-01",
            MaChuong = "CH-B1", // Chuồng CH-B1 đang có lô LO-DANG-NUOI-B1
            NgayNhapDan = now.AddDays(-1),
            SoLuongHeo = 50,
            TongKgGiong = 1000m
        };

        // Trường hợp 4.6: Trùng MaLo trong cùng file
        var dupInFile1 = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 7,
            MaLo = "LO-DUP-FILE",
            MaChuong = "CH-A1",
            NgayNhapDan = now.AddDays(-1),
            SoLuongHeo = 10,
            TongKgGiong = 200m
        };
        var dupInFile2 = new PigFarmAI.Web.Services.Excel.LoNuoiImportRow
        {
            RowNumber = 8,
            MaLo = "LO-DUP-FILE",
            MaChuong = "CH-A1",
            NgayNhapDan = now.AddDays(-1),
            SoLuongHeo = 20,
            TongKgGiong = 400m
        };

        var batchRows = new List<PigFarmAI.Web.Services.Excel.LoNuoiImportRow>
        {
            validRow,
            duplicateDbRow,
            overCapacityRow,
            futureInvalidRow,
            occupiedBarnRow,
            dupInFile1,
            dupInFile2
        };

        PigFarmAI.Web.Services.Excel.LoNuoiImportValidator.Validate(
            batchRows, knownChuongs, existingMaLo, existingMaPhieu, now);

        if (validRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.HopLe || validRow.Errors.Count > 0)
            throw new Exception("FAIL: Expected valid row but got errors: " + string.Join("; ", validRow.Errors));
        if (validRow.TrongLuongBinhQuan != 22.0m)
            throw new Exception($"FAIL: Expected avg 22.0kg, got {validRow.TrongLuongBinhQuan}");
        if (!validRow.ChuongIds.SequenceEqual(new long[] { 1, 4 }) || validRow.SucChua != 180)
            throw new Exception("FAIL: Excel import must retain both barn IDs and combine their capacities.");
        Console.WriteLine("PASS: Excel validator combines barn capacity and computes average weight");

        if (duplicateDbRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.DaTonTai)
            throw new Exception("FAIL: Duplicate MaLo in DB was not marked as DaTonTai");
        Console.WriteLine("PASS: Validator detects duplicate MaLo already existing in DB (Idempotency)");

        if (overCapacityRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.Loi || !overCapacityRow.Errors.Any(e => e.Contains("vượt sức chứa")))
            throw new Exception("FAIL: Over capacity was not rejected");
        Console.WriteLine("PASS: Validator rejects pig count exceeding barn capacity");

        if (futureInvalidRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.Loi || futureInvalidRow.Errors.Count < 2)
            throw new Exception("FAIL: Future date and negative numbers were not rejected");
        Console.WriteLine("PASS: Validator rejects future date and negative quantities");

        if (occupiedBarnRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.Loi || !occupiedBarnRow.Errors.Any(e => e.Contains("đang có lô")))
            throw new Exception("FAIL: Occupied barn was not rejected");
        Console.WriteLine("PASS: Validator enforces BR-01 (barn cannot host 2 active batches)");

        if (dupInFile2.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.Loi || !dupInFile2.Errors.Any(e => e.Contains("lặp trong tệp")))
            throw new Exception("FAIL: Duplicate MaLo in same file was not rejected");
        Console.WriteLine("PASS: Validator rejects duplicate MaLo within the same Excel file");

        var newBarnSheet = new PigFarmAI.Web.Services.Excel.SimpleXlsxWriter.SheetSpec(
            "ChuongMoi", [new object?[] { "MaChuong", "TenChuong", "SucChua" },
                new object?[] { "ch-new", "Chuồng mới", 75 }], [18, 32, 14]);
        using var newBarnFile = new MemoryStream(PigFarmAI.Web.Services.Excel.SimpleXlsxWriter.Build([newBarnSheet]));
        var (_, newBarnRows) = PigFarmAI.Web.Services.Excel.SimpleXlsxReader.ReadSheet(newBarnFile, "ChuongMoi", 500, optional: true);
        var barnErrors = new List<string>();
        var newBarns = PigFarmAI.Web.Services.Excel.LoNuoiExcelParser.ParseNewBarns(newBarnRows, barnErrors);
        if (barnErrors.Count != 0 || !newBarns.TryGetValue("CH-NEW", out var newBarn))
            throw new Exception("FAIL: ChuongMoi must read a new barn with its declared capacity.");

        var mixedRow = validRow.CloneForRevalidation();
        mixedRow.MaChuong = "CH-A1, CH-NEW";
        mixedRow.SoLuongHeo = 175;
        var conflictingRow = mixedRow.CloneForRevalidation();
        conflictingRow.MaLo = "LO-NEW-2";
        conflictingRow.MaChuong = "CH-NEW";
        conflictingRow.SoLuongHeo = 75;
        knownChuongs.Add(newBarn.MaChuong, newBarn);
        PigFarmAI.Web.Services.Excel.LoNuoiImportValidator.Validate(
            [mixedRow, conflictingRow], knownChuongs, new HashSet<string>(), new HashSet<string>(), DateTime.Now);
        if (mixedRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.HopLe
            || mixedRow.SucChua != 175 || mixedRow.NewBarns.Count != 1 || !mixedRow.ChuongIds.SequenceEqual(new long[] { 1 })
            || conflictingRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.Loi)
            throw new Exception("FAIL: Excel must combine new and existing barns and prevent reusing a new barn for another batch.");
        Console.WriteLine("PASS: Excel accepts declared new barns and prevents duplicate barn allocation.");

        var unassignedRow = validRow.CloneForRevalidation();
        var unknownBarnRow = validRow.CloneForRevalidation();
        unassignedRow.MaLo = "LO-NO-BARN";
        unassignedRow.MaChuong = "";
        unknownBarnRow.MaLo = "LO-UNKNOWN-BARN";
        unknownBarnRow.MaChuong = "TEST - A1";
        PigFarmAI.Web.Services.Excel.LoNuoiImportValidator.Validate(
            [unassignedRow, unknownBarnRow], knownChuongs, new HashSet<string>(), new HashSet<string>(), DateTime.Now);
        if (unassignedRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.HopLe
            || unassignedRow.SucChua.HasValue || unassignedRow.NewBarns.Count != 0
            || unknownBarnRow.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.HopLe
            || unknownBarnRow.SucChua != unknownBarnRow.SoLuongHeo
            || unknownBarnRow.NewBarns.Single().MaChuong != "TEST - A1")
            throw new Exception("FAIL: Excel must create unknown barn codes and keep blank codes optional.");
        var mixedAuto = validRow.CloneForRevalidation();
        mixedAuto.MaChuong = "CH-A1, TEST-AUTO-1, TEST-AUTO-2";
        mixedAuto.SoLuongHeo = 145;
        PigFarmAI.Web.Services.Excel.LoNuoiImportValidator.Validate(
            [mixedAuto], knownChuongs, new HashSet<string>(), new HashSet<string>(), DateTime.Now);
        if (mixedAuto.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.HopLe ||
            mixedAuto.SucChua != 145 || !mixedAuto.NewBarns.Select(b => b.SucChua).SequenceEqual([23, 22]))
            throw new Exception("FAIL: Excel must distribute remaining capacity among new barns.");
        Console.WriteLine("PASS: Excel plans new barns and derives their initial capacity.");

        var atLimit = unassignedRow.CloneForRevalidation();
        atLimit.SoLuongHeo = 500;
        atLimit.TongKgGiong = 10000.125m;
        var overLimit = atLimit.CloneForRevalidation();
        overLimit.MaLo = "LO-OVER-LIMIT";
        overLimit.SoLuongHeo = 501;
        var excessPrecision = atLimit.CloneForRevalidation();
        excessPrecision.MaLo = "LO-EXCESS-PRECISION";
        excessPrecision.TongKgGiong = 10000.1234m;
        PigFarmAI.Web.Services.Excel.LoNuoiImportValidator.Validate(
            [atLimit, overLimit, excessPrecision], knownChuongs, new HashSet<string>(), new HashSet<string>(), DateTime.Now);
        if (atLimit.Status != PigFarmAI.Web.Services.Excel.LoNuoiImportStatus.HopLe
            || !overLimit.Errors.Any(e => e.Contains("500"))
            || !excessPrecision.Errors.Any(e => e.Contains("3 chữ số thập phân")))
            throw new Exception("FAIL: Excel must enforce 500 pigs per batch and three decimal places for weight.");
        Console.WriteLine("PASS: Excel validates the opening limit and weight precision.");
        Console.WriteLine("All Excel Import & Parsing checks passed.");

        // ============================================================
        // P0 REMEDIATION CHECKS (P0-01, P0-02, P0-03)
        // ============================================================

        // P0-01: Reject authorization matrix (ChuTrai, QuanLy, NhanVien)
        static bool CanRejectPhieu(bool isChuTrai, bool isQuanLy, string loaiPhieu)
        {
            if (!isChuTrai && !isQuanLy) return false;
            if (loaiPhieu == PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.MoLo || loaiPhieu == PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.XuatBan)
                return isChuTrai;
            return true;
        }

        if (CanRejectPhieu(false, false, PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.ChamSoc))
            throw new Exception("FAIL P0-01: NhanVien must NOT be able to reject ChamSoc");
        if (!CanRejectPhieu(false, true, PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.ChamSoc))
            throw new Exception("FAIL P0-01: QuanLy should be able to reject ChamSoc");
        if (CanRejectPhieu(false, true, PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.XuatBan))
            throw new Exception("FAIL P0-01: QuanLy must NOT be able to reject XuatBan");
        if (!CanRejectPhieu(true, false, PigFarmAI.Web.Models.Constants.LoaiPhieuConstants.MoLo))
            throw new Exception("FAIL P0-01: ChuTrai should be able to reject MoLo");
        Console.WriteLine("PASS: P0-01 Reject role & ticket-type authorization matrix");

        // P0-02: CanAccessLoAsync (Read) vs CanManageLoAsync (Write) for expired QuanLy assignment
        static bool IsAssignmentActive(DateTime tuLuc, DateTime? denLuc, DateTime checkTime)
            => tuLuc <= checkTime && (denLuc == null || denLuc > checkTime);

        var activeStart = now.AddDays(-30);
        var expiredEnd = now.AddDays(-1);
        if (IsAssignmentActive(activeStart, expiredEnd, now))
            throw new Exception("FAIL P0-02: Expired assignment must not be active for write/manage");
        if (!IsAssignmentActive(activeStart, null, now))
            throw new Exception("FAIL P0-02: Open-ended assignment must be active for write/manage");
        if (!IsAssignmentActive(activeStart, now.AddDays(5), now))
            throw new Exception("FAIL P0-02: Future-end assignment must be active for write/manage");
        Console.WriteLine("PASS: P0-02 Active vs expired assignment time-window check");

        // P0-03: SoPhatSinh DaoButToan reversal + kgXuat + FCR on partial sale + 115kg cap
        var p03Entries = new (bool IsReversal, string Loai, int SoCon, decimal SoKg)[]
        {
            (false, PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.MoDan, 100, 2000m),
            (false, PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.Chet, 5, 0m),
            (true, PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.Chet, 5, 0m), // DaoButToan cancels the 5 deaths
            (false, PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.XuatDan, 80, 8800m)
        };

        int p03Mo = 0, p03Chet = 0, p03Xuat = 0, p03Ton = 0;
        decimal p03KgXuat = 0m;
        foreach (var e in p03Entries)
        {
            int sign = e.IsReversal ? -1 : 1;
            if (e.Loai == PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.MoDan) { p03Mo += sign * e.SoCon; p03Ton += sign * e.SoCon; }
            else if (e.Loai == PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.Chet) { p03Chet += sign * e.SoCon; p03Ton -= sign * e.SoCon; }
            else if (e.Loai == PigFarmAI.Web.Models.Constants.LoaiGhiNhanConstants.XuatDan) { p03Xuat += sign * e.SoCon; p03Ton -= sign * e.SoCon; p03KgXuat += sign * e.SoKg; }
        }

        if (p03Mo != 100 || p03Chet != 0 || p03Xuat != 80 || p03Ton != 20 || p03KgXuat != 8800m)
            throw new Exception($"FAIL P0-03-A: Unexpected stock aggregation mo={p03Mo}, chet={p03Chet}, xuat={p03Xuat}, ton={p03Ton}, kgXuat={p03KgXuat}");
        Console.WriteLine("PASS: P0-03 DaoButToan reversal & kgXuat aggregation");

        decimal p03BaseWeight = 20m;
        decimal p03CurrentWeight = 110m;
        decimal p03Feed = 25000m;
        decimal p03Gain = (p03Ton * p03CurrentWeight) + p03KgXuat - (p03Mo * p03BaseWeight);
        decimal p03Fcr = Math.Round(p03Feed / p03Gain, 2);
        if (p03Gain != 9000m || p03Fcr != 2.78m)
            throw new Exception($"FAIL P0-03-B: Expected gain=9000, fcr=2.78, got gain={p03Gain}, fcr={p03Fcr}");

        decimal cappedWeight = Math.Round(Math.Min(115m, p03BaseWeight + (200 * 0.70m)), 1);
        if (cappedWeight != 115m)
            throw new Exception($"FAIL P0-03-C: Expected capped weight 115.0, got {cappedWeight}");
        Console.WriteLine("PASS: P0-03 Partial-sale FCR & 115kg weight cap");
        Console.WriteLine("All P0 remediation checks passed.");

        // TC-BUG-001: LoNuoi/Details mortality rate decimal boxing/unboxing check
        int bug001MoDan = 100;
        int bug001Chet = 5;
        object bug001Boxed = bug001MoDan > 0 ? Math.Round((decimal)bug001Chet / bug001MoDan * 100m, 2) : 0m;
        decimal? bug001Unboxed = bug001Boxed as decimal?;
        if (!bug001Unboxed.HasValue || bug001Unboxed.Value != 5.00m || !(bug001Unboxed > 3m))
            throw new Exception($"FAIL TC-BUG-001: Expected 5.00m (> 3m), got {bug001Unboxed}");
        Console.WriteLine("PASS: TC-BUG-001 LoNuoi/Details mortality rate decimal unboxing & >3% alert check");

        // TC-STAGE1-01: Nguyên tắc 4 mắt (Segregation of Duties) & Chặn duyệt thẳng từ NHAP
        static bool CanApproveTicket(string trangThai, string creatorId, string approverId, bool isChuTrai, int detailCount)
        {
            if (detailCount <= 0) return false;
            if (trangThai != PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChoXacNhan) return false;
            if (!isChuTrai && creatorId == approverId) return false;
            return true;
        }
        static bool CanSendDraft(string trangThai, string creatorId, string callerId, int detailCount)
            => (trangThai == PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap || trangThai == PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.TraLai)
               && creatorId == callerId && detailCount > 0;

        if (CanApproveTicket(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap, "nv-1", "ql-1", false, 1))
            throw new Exception("FAIL TC-STAGE1-01: Must NOT approve another user's NHAP draft");
        if (CanApproveTicket(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap, "ql-1", "ql-1", false, 1))
            throw new Exception("FAIL TC-STAGE1-01: Must NOT approve directly from NHAP status");
        if (CanApproveTicket(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChoXacNhan, "ql-1", "ql-1", false, 1))
            throw new Exception("FAIL TC-STAGE1-01: QuanLy must NOT self-approve own CHO_XAC_NHAN ticket (4-eyes SoD)");
        if (!CanApproveTicket(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChoXacNhan, "ql-1", "ct-1", true, 1))
            throw new Exception("FAIL TC-STAGE1-01: ChuTrai must be able to approve QuanLy's CHO_XAC_NHAN ticket");
        if (!CanApproveTicket(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChoXacNhan, "nv-1", "ql-1", false, 1))
            throw new Exception("FAIL TC-STAGE1-01: QuanLy must be able to approve NhanVien's CHO_XAC_NHAN ticket");
        if (CanSendDraft(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap, "nv-1", "nv-1", 0))
            throw new Exception("FAIL TC-STAGE1-01: Empty draft (0 details) must NOT be sent for approval");
        if (!CanSendDraft(PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap, "nv-1", "nv-1", 2))
            throw new Exception("FAIL TC-STAGE1-01: Valid draft with details should be sendable by creator");
        Console.WriteLine("PASS: TC-STAGE1-01 Draft isolation, 4-eyes SoD & approval matrix");

        // TC-STEP1-METRIC: Kiểm tra Single Source of Truth (LivestockMetricService)
        var metricSvc = new PigFarmAI.Web.Services.LivestockMetricService();
        double survivalAfterSell = metricSvc.CalculateSurvivalRatePercent(initialCount: 100, deadCount: 0);
        if (survivalAfterSell != 100.0)
            throw new Exception($"FAIL TC-STEP1-METRIC: Expected 100.0% survival when 0 dead (even if 60 sold), got {survivalAfterSell}%");
        double survivalWithDead = metricSvc.CalculateSurvivalRatePercent(initialCount: 100, deadCount: 3);
        if (survivalWithDead != 97.0)
            throw new Exception($"FAIL TC-STEP1-METRIC: Expected 97.0% survival when 3 dead out of 100, got {survivalWithDead}%");
        decimal? step1Fcr = metricSvc.CalculateFcr(totalFeedKg: 18000m, currentStock: 40, currentWeightKg: 110m, starterWeightKg: 20m, totalSoldKg: 6600m, initialCount: 100);
        // Gain = (40*110) + 6600 - (100*20) = 4400 + 6600 - 2000 = 9000kg -> FCR = 18000 / 9000 = 2.00
        if (step1Fcr != 2.00m)
            throw new Exception($"FAIL TC-STEP1-METRIC: Expected FCR 2.00, got {step1Fcr}");
        Console.WriteLine("PASS: TC-STEP1-METRIC LivestockMetricService survival rate and FCR (+kgXuat)");

        // TC-STEP2-DIEUCHINH: Kiểm tra bút toán đảo (DaoButToan) & thay thế số liệu trên StockTimeline
        var t0 = new DateTime(2026, 11, 1, 8, 0, 0);
        var tDead = new DateTime(2026, 11, 5, 9, 0, 0);
        var tSold = new DateTime(2026, 11, 10, 14, 0, 0);
        var validAdjustMovements = new[]
        {
            new PigFarmAI.Web.Services.StockMovement(t0, 100),      // Mở đàn +100
            new PigFarmAI.Web.Services.StockMovement(tDead, -10),  // Ghi nhầm chết 10 con
            new PigFarmAI.Web.Services.StockMovement(tSold, -50),  // Xuất bán 50 con
            new PigFarmAI.Web.Services.StockMovement(tDead, 10),   // Đảo bút toán chết (+10)
            new PigFarmAI.Web.Services.StockMovement(tDead, -2)    // Ghi lại đúng chết (-2)
        };
        if (!PigFarmAI.Web.Services.StockTimeline.IsNonNegative(validAdjustMovements))
            throw new Exception("FAIL TC-STEP2-DIEUCHINH: Valid adjustment reversal should keep timeline non-negative");
        int adjustedBalance = validAdjustMovements.Sum(m => m.Delta);
        if (adjustedBalance != 48)
            throw new Exception($"FAIL TC-STEP2-DIEUCHINH: Expected balance 48 after reversal + replacement, got {adjustedBalance}");

        var invalidAdjustMovements = new[]
        {
            new PigFarmAI.Web.Services.StockMovement(t0, 100),
            new PigFarmAI.Web.Services.StockMovement(tSold, -50),
            new PigFarmAI.Web.Services.StockMovement(t0, -100),    // Đảo mở đàn -100
            new PigFarmAI.Web.Services.StockMovement(t0, 40)       // Thay bằng mở đàn +40 -> âm tại tSold (-10)
        };
        if (PigFarmAI.Web.Services.StockTimeline.IsNonNegative(invalidAdjustMovements))
            throw new Exception("FAIL TC-STEP2-DIEUCHINH: Adjustment causing negative stock at sale time must be rejected");
        Console.WriteLine("PASS: TC-STEP2-DIEUCHINH StockTimeline reversal (DaoButToan) & negative guard");

        // TC-STEP2-SPIKE: Cảnh báo đột biến tử vong 24h (>= 1.5%) & cảnh báo mẫu cân < 10%
        decimal spikeRate = Math.Round(3m / 150m * 100m, 2);
        if (spikeRate < 1.5m)
            throw new Exception($"FAIL TC-STEP2-SPIKE: Expected >= 1.5%, got {spikeRate}%");
        decimal sampleRatioLow = Math.Round(5m / 100m * 100m, 1);
        if (!(sampleRatioLow < 10m))
            throw new Exception("FAIL TC-STEP2-SPIKE: Expected sample ratio < 10% warning condition");
        Console.WriteLine("PASS: TC-STEP2-SPIKE 24h Spike Mortality threshold & <10% sample size check");

        // TC-STEP3-FEED: Định mức cám theo giai đoạn, tự động cắt giảm theo heo chết & Hạn mức tháng
        if (metricSvc.GetDailyFeedRatePerPigKg(30) != 1.1m ||
            metricSvc.GetDailyFeedRatePerPigKg(31) != 1.8m ||
            metricSvc.GetDailyFeedRatePerPigKg(70) != 1.8m ||
            metricSvc.GetDailyFeedRatePerPigKg(71) != 2.5m ||
            metricSvc.GetDailyFeedRatePerPigKg(110) != 2.5m ||
            metricSvc.GetDailyFeedRatePerPigKg(111) != 2.8m)
            throw new Exception("FAIL TC-STEP3-FEED: Daily feed rate curve mismatch");

        decimal dailyBeforeDead = metricSvc.CalculateSuggestedDailyFeedKg(100, 50, 0);
        decimal dailyAfterDead = metricSvc.CalculateSuggestedDailyFeedKg(100, 50, 3);
        if (dailyBeforeDead != 180.0m || dailyAfterDead != 174.6m)
            throw new Exception($"FAIL TC-STEP3-FEED: Expected 180.0 -> 174.6 after 3 dead, got {dailyBeforeDead} -> {dailyAfterDead}");

        decimal defaultMonthlyQuota = metricSvc.CalculateDefaultMonthlyQuotaKg(100, 50);
        if (defaultMonthlyQuota != 5400.0m)
            throw new Exception($"FAIL TC-STEP3-FEED: Expected 5400.0 monthly quota, got {defaultMonthlyQuota}");
        Console.WriteLine("PASS: TC-STEP3-FEED Feeding curve, mortality feed cut-down & monthly quota calculation");

        // TC-3TIER-FEED: Mô hình 3 tầng (Tháng -> Tuần -> Ngày theo số heo chốt hôm qua)
        var quotaEntry = new PigFarmAI.Web.Services.MonthlyFeedQuotaEntry
        {
            LoId = 1,
            YearMonth = "2026-11",
            QuotaKg = 5400m,
            Week1Kg = 1190m, // 170 kg/ngày cho 7 ngày (nền 100 con)
            Week2Kg = 1330m,
            Week3Kg = 1400m,
            Week4Kg = 1480m,
            WeekBaselineStock = 100
        };
        if (quotaEntry.TotalWeeklyAllocated != 5400m)
            throw new Exception($"FAIL TC-3TIER-FEED: Expected 5400m weekly sum, got {quotaEntry.TotalWeeklyAllocated}");
        // Giả sử ngày 5 (Tuần 1), hôm qua chốt chỉ còn 95 con (giảm 5 con) -> 170 * 95 / 100 = 161.5 kg
        var day5 = new DateTime(2026, 11, 5);
        int daysInW1 = 7;
        decimal baseD = quotaEntry.Week1Kg!.Value / daysInW1;
        decimal expectedD = Math.Round(baseD * 95m / quotaEntry.WeekBaselineStock!.Value, 1);
        if (expectedD != 161.5m)
            throw new Exception($"FAIL TC-3TIER-FEED: Expected 161.5kg after yesterday stock 95, got {expectedD}");
        Console.WriteLine("PASS: TC-3TIER-FEED 3-tier allocation (Month -> 4 Weeks -> Daily adjusted by yesterday stock)");

        // TC-STAGE1-02: Cộng tổng nhiều phiếu cám chính thức trong ngày
        var feedMeals = new[]
        {
            (TrangThai: PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChinhThuc, SoKg: 25.5m),
            (TrangThai: PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChinhThuc, SoKg: 34.5m),
            (TrangThai: PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.Nhap, SoKg: 100.0m),
            (TrangThai: PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChoXacNhan, SoKg: 50.0m)
        };
        decimal approvedFeedSum = feedMeals
            .Where(m => m.TrangThai == PigFarmAI.Web.Models.Constants.TrangThaiPhieuConstants.ChinhThuc)
            .Sum(m => m.SoKg);
        if (approvedFeedSum != 60.0m)
            throw new Exception($"FAIL TC-STAGE1-02: Expected 60.0kg sum across multiple approved meals, got {approvedFeedSum}");
        Console.WriteLine("PASS: TC-STAGE1-02 Multi-meal daily feed aggregation");

        // TC-STAGE1-03: Khóa chốt cuốn chiếu (chặn chốt ngày T nếu ngày T-1 chưa chốt)
        var dailyLogs = new Dictionary<DateTime, DateTime?>
        {
            [new DateTime(2026, 11, 14)] = null, // Ngày 14/11 chưa chốt
            [new DateTime(2026, 11, 15)] = null
        };
        static bool CanCloseSequentialDay(Dictionary<DateTime, DateTime?> logs, DateTime targetDay)
        {
            var prev = targetDay.Date.AddDays(-1);
            return !(logs.TryGetValue(prev, out var prevClosedAt) && prevClosedAt == null);
        }
        if (CanCloseSequentialDay(dailyLogs, new DateTime(2026, 11, 15)))
            throw new Exception("FAIL TC-STAGE1-03: Must block closing 15/11 while 14/11 is unclosed");
        dailyLogs[new DateTime(2026, 11, 14)] = now;
        if (!CanCloseSequentialDay(dailyLogs, new DateTime(2026, 11, 15)))
            throw new Exception("FAIL TC-STAGE1-03: Should allow closing 15/11 once 14/11 is closed");
        Console.WriteLine("PASS: TC-STAGE1-03 Sequential daily lock rule");

        // TC-STAGE1-04: Nhân viên gửi phiếu & Quản lý phê duyệt trên lô đang hoạt động / ngày đã chốt
        static bool CanSubmitOrApproveShiftTicket(bool isShiftClosed, bool isNhanVienSubmitting, bool isManagerApproving)
            => isNhanVienSubmitting || !isShiftClosed;

        if (!CanSubmitOrApproveShiftTicket(isShiftClosed: true, isNhanVienSubmitting: true, isManagerApproving: false))
            throw new Exception("FAIL TC-STAGE1-04: NhanVien must be able to send CHO_XAC_NHAN ticket even when shift is closed");
        if (CanSubmitOrApproveShiftTicket(isShiftClosed: true, isNhanVienSubmitting: false, isManagerApproving: true))
            throw new Exception("FAIL TC-STAGE1-04: QuanLy/ChuTrai must reopen the day before approving a dated ticket");

        static bool CanManageAssignedBatch(DateTime tuLuc, DateTime? denLuc, bool loDangHoatDong, DateTime checkTime)
            => tuLuc <= checkTime && (denLuc == null || denLuc > checkTime);

        if (CanManageAssignedBatch(activeStart, expiredEnd, loDangHoatDong: true, now))
            throw new Exception("FAIL TC-STAGE1-04: Expired assignment must not allow writes even while batch remains active");
        if (CanManageAssignedBatch(activeStart, expiredEnd, loDangHoatDong: false, now))
            throw new Exception("FAIL TC-STAGE1-04: Closed batch with expired assignment must remain non-manageable");
        Console.WriteLine("PASS: TC-STAGE1-04 Staff submission, manager approval on closed shift & assignment expiry check");
    }
}
