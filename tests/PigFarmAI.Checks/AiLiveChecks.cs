using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PigFarmAI.Web.Controllers;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;
using PigFarmAI.Web.Services.AiAssistant;

static class AiLiveChecks
{
    private const string WebUserSecretsId = "aspnet-PigFarmAI.Web-e2016c17-d5d0-4216-99f5-8143121493c1";

    public static async Task RunAsync()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(ResolveWebProjectDir())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets(WebUserSecretsId)
            .AddEnvironmentVariables()
            .Build();

        var openAiOpts = config.GetSection("OpenAI").Get<OpenAiOptions>() ?? new OpenAiOptions();
        var geminiOpts = config.GetSection("Gemini").Get<GeminiOptions>() ?? new GeminiOptions();

        var envOpenAiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (!string.IsNullOrWhiteSpace(envOpenAiKey)) openAiOpts.ApiKey = envOpenAiKey;
        var envGeminiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (!string.IsNullOrWhiteSpace(envGeminiKey)) geminiOpts.ApiKey = envGeminiKey;

        if (string.IsNullOrWhiteSpace(openAiOpts.ApiKey) && string.IsNullOrWhiteSpace(geminiOpts.ApiKey))
            throw new InvalidOperationException("Chưa cấu hình OpenAI:ApiKey hoặc Gemini:ApiKey (user-secrets hoặc env) để chạy --ai-live.");

        var dbName = "PigFarmAI_AiLive_" + Guid.NewGuid().ToString("N");
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
        {
            DataSource = @".\SQLEXPRESS",
            InitialCatalog = dbName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 10,
            Pooling = true
        }.ConnectionString;

        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connection));
        services.AddIdentityCore<ApplicationUser>(o => o.Stores.MaxLengthForKeys = 128)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<ILivestockAuthorizationService, LivestockAuthorizationService>();
        services.AddScoped<ISoPhatSinhService, SoPhatSinhService>();
        services.AddSingleton<ILivestockMetricService, LivestockMetricService>();
        services.AddScoped<IFeedQuotaService, FeedQuotaService>();
        services.AddScoped<IAiScopeResolver, AiScopeResolver>();
        services.AddScoped<IAiFarmDataService, AiFarmDataService>();
        services.AddScoped<AdminTelemetryService>();

        await using var provider = services.BuildServiceProvider();
        Console.WriteLine("AI Live checks: isolated database " + dbName);

        try
        {
            await using var scope = provider.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<ApplicationDbContext>();
            await db.Database.MigrateAsync();

            var roleMgr = sp.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in AppRoles.AllRoles)
                await roleMgr.CreateAsync(new IdentityRole(role));

            var userMgr = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var owner = await CreateUserAsync(userMgr, "ai-owner", "Chủ Trại AI", AppRoles.ChuTrai);
            var manager = await CreateUserAsync(userMgr, "ai-manager", "Quản Lý AI", AppRoles.QuanLy);
            var staff = await CreateUserAsync(userMgr, "ai-staff", "Nhân Viên AI", AppRoles.NhanVien);
            var admin = await CreateUserAsync(userMgr, "ai-admin", "Quản Trị AI", AppRoles.Admin);

            var barn1 = new Chuong { MaChuong = "AI-C01", TenChuong = "Chuồng AI 01", SucChua = 150, DangHoatDong = true };
            var barn2 = new Chuong { MaChuong = "AI-C02", TenChuong = "Chuồng AI 02", SucChua = 150, DangHoatDong = true };
            var batchWithData = new LoNuoi { MaLo = "LO-AI-LIVE-01", NgayTao = DateTime.Today.AddDays(-10), DangHoatDong = true };
            batchWithData.Chuongs.Add(barn1);
            var batchEmpty = new LoNuoi { MaLo = "LO-AI-EMPTY", NgayTao = DateTime.Today.AddDays(-2), DangHoatDong = true };
            batchEmpty.Chuongs.Add(barn2);
            db.LoNuois.AddRange(batchWithData, batchEmpty);
            await db.SaveChangesAsync();

            var ledger = sp.GetRequiredService<ISoPhatSinhService>();
            var openTicket = new PhieuNghiepVu
            {
                MaPhieu = "ML-AI-LIVE-01",
                LoId = batchWithData.LoId,
                NguoiLapId = owner.Id,
                NguoiXacNhanId = owner.Id,
                LoaiPhieu = LoaiPhieuConstants.MoLo,
                TrangThai = TrangThaiPhieuConstants.ChinhThuc,
                TaoLuc = DateTime.Today.AddDays(-10),
                XacNhanLuc = DateTime.Today.AddDays(-10),
                ChiTietGhiNhans =
                [
                    new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = LoaiGhiNhanConstants.MoDan, SoCon = 100, SoKg = 2000m, PhatSinhLuc = DateTime.Today.AddDays(-10).AddHours(8) }
                ]
            };
            var careTicket = new PhieuNghiepVu
            {
                MaPhieu = "CS-AI-LIVE-01",
                LoId = batchWithData.LoId,
                NguoiLapId = owner.Id,
                NguoiXacNhanId = owner.Id,
                LoaiPhieu = LoaiPhieuConstants.ChamSoc,
                TrangThai = TrangThaiPhieuConstants.ChinhThuc,
                TaoLuc = DateTime.Today.AddDays(-5),
                XacNhanLuc = DateTime.Today.AddDays(-5),
                ChiTietGhiNhans =
                [
                    new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = LoaiGhiNhanConstants.Chet, SoCon = 2, PhatSinhLuc = DateTime.Today.AddDays(-5).AddHours(9) },
                    new ChiTietGhiNhan { STT = 2, LoaiGhiNhan = LoaiGhiNhanConstants.Cam, SoKg = 500m, PhatSinhLuc = DateTime.Today.AddDays(-5).AddHours(10) }
                ]
            };
            db.PhieuNghiepVus.AddRange(openTicket, careTicket);
            await db.SaveChangesAsync();

            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                var (ok1, err1) = await ledger.PostApprovedPhieuAsync(openTicket.PhieuId, owner.Id);
                Require(ok1, err1 ?? "post opening ticket");
                var (ok2, err2) = await ledger.PostApprovedPhieuAsync(careTicket.PhieuId, owner.Id);
                Require(ok2, err2 ?? "post care ticket");
                await tx.CommitAsync();
            }

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            var chatService = new OpenAiChatService(
                http,
                Options.Create(openAiOpts),
                NullLogger<OpenAiChatService>.Instance,
                new AiRuntimeSettings(db, Options.Create(openAiOpts)),
                Options.Create(geminiOpts));

            TroLyAIController BuildController(ApplicationUser user, string role)
            {
                var ctrl = new TroLyAIController(
                    chatService,
                    sp.GetRequiredService<ILivestockAuthorizationService>(),
                    sp.GetRequiredService<IAiScopeResolver>(),
                    sp.GetRequiredService<IAiFarmDataService>(),
                    db,
                    sp.GetRequiredService<AdminTelemetryService>(),
                    new AiRuntimeSettings(db, Options.Create(openAiOpts)));
                ctrl.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(
                        [
                            new Claim(ClaimTypes.NameIdentifier, user.Id),
                            new Claim(ClaimTypes.Name, user.UserName ?? user.Id),
                            new Claim(ClaimTypes.Role, role)
                        ], "TestAuth"))
                    }
                };
                return ctrl;
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));

            // 1. Đủ dữ liệu trong quyền (Chủ trại hỏi lô LO-AI-LIVE-01) -> Gọi API Key thật
            var ownerCtrl = BuildController(owner, AppRoles.ChuTrai);
            var res1 = await ownerCtrl.Ask(new AiQuestion
            {
                Scope = PhamViAIConstants.MotLo,
                LoId = batchWithData.LoId,
                Message = "Tồn đàn hiện tại và tổng lượng cám đã cấp của lô LO-AI-LIVE-01 là bao nhiêu? Trả lời ngắn gọn kèm số liệu chính xác."
            }, cts.Token);
            if (res1 is ObjectResult errObj1 && errObj1.StatusCode != 200)
                throw new Exception($"FAIL TC-AI-01: Live AI returned HTTP {errObj1.StatusCode}: {JsonSerializer.Serialize(errObj1.Value)}");
            var okObj1 = res1 as OkObjectResult ?? throw new Exception($"FAIL TC-AI-01: Expected OkObjectResult, got {res1.GetType().Name}");
            var json1 = JsonDocument.Parse(JsonSerializer.Serialize(okObj1.Value));
            var answer1 = json1.RootElement.GetProperty("answer").GetString() ?? "";
            var sources1 = json1.RootElement.GetProperty("sources");
            Require(sources1.GetArrayLength() > 0, "TC-AI-01: phải có nguồn kiểm chứng từ DB");
            Require(answer1.Contains("98") && answer1.Contains("500"), $"TC-AI-01: câu trả lời AI thật phải khớp số liệu DB (98 con, 500 kg). Length={answer1.Length}");
            Console.WriteLine($"PASS: TC-AI-01 Live AI scoped lookup answered accurately with {sources1.GetArrayLength()} verified DB sources (answer length: {answer1.Length} chars).");

            // 2. Thiếu dữ liệu (Chủ trại hỏi lô chưa mở đàn LO-AI-EMPTY) -> Không tự bịa số liệu
            var res2 = await ownerCtrl.Ask(new AiQuestion
            {
                Scope = PhamViAIConstants.MotLo,
                LoId = batchEmpty.LoId,
                Message = "Tồn đàn, ADG và FCR của lô LO-AI-EMPTY hiện tại là bao nhiêu?"
            }, cts.Token);
            var okObj2 = res2 as OkObjectResult ?? throw new Exception($"FAIL TC-AI-02: Expected OkObjectResult, got {res2.GetType().Name}");
            var json2 = JsonDocument.Parse(JsonSerializer.Serialize(okObj2.Value));
            var answer2 = json2.RootElement.GetProperty("answer").GetString() ?? "";
            var sources2 = json2.RootElement.GetProperty("sources");
            Require(sources2.GetArrayLength() == 0 && answer2.Contains("Chưa có nguồn số liệu chính thức"),
                $"TC-AI-02: thiếu dữ liệu phải thông báo thiếu nguồn thay vì bịa số liệu (got: {answer2})");
            Console.WriteLine("PASS: TC-AI-02 Missing data returns official no-source notice without hallucinating metrics.");

            // 3. Ngoài quyền: Nhân viên không được phân công hỏi MOT_LO -> 403
            var staffCtrl = BuildController(staff, AppRoles.NhanVien);
            var res3 = await staffCtrl.Ask(new AiQuestion
            {
                Scope = PhamViAIConstants.MotLo,
                LoId = batchWithData.LoId,
                Message = "Tồn đàn lô LO-AI-LIVE-01 là bao nhiêu?"
            }, cts.Token);
            Require(res3 is ObjectResult obj3 && obj3.StatusCode == 403, $"TC-AI-03: Nhân viên hỏi lô ngoài quyền phải bị chặn 403 (got {res3.GetType().Name})");
            Console.WriteLine("PASS: TC-AI-03 Unassigned staff querying batch is blocked with HTTP 403 before AI call.");

            // 4. Ngoài quyền: Nhân viên & Quản lý hỏi HE_THONG -> 403
            var res4a = await staffCtrl.Ask(new AiQuestion { Scope = PhamViAIConstants.HeThong, Message = "Tổng đàn toàn trại?" }, cts.Token);
            Require(res4a is ObjectResult obj4a && obj4a.StatusCode == 403, "TC-AI-04a: Nhân viên hỏi HE_THONG phải bị chặn 403");
            var mgrCtrl = BuildController(manager, AppRoles.QuanLy);
            var res4b = await mgrCtrl.Ask(new AiQuestion { Scope = PhamViAIConstants.HeThong, Message = "Tổng đàn toàn trại?" }, cts.Token);
            Require(res4b is ObjectResult obj4b && obj4b.StatusCode == 403, "TC-AI-04b: Quản lý hỏi HE_THONG phải bị chặn 403");
            Console.WriteLine("PASS: TC-AI-04 Staff and Manager requesting HE_THONG scope are blocked with HTTP 403.");

            // 5. Ngoài quyền: Admin truy cập Trợ lý AI nghiệp vụ -> Forbid (403)
            var adminCtrl = BuildController(admin, AppRoles.Admin);
            var res5 = await adminCtrl.Ask(new AiQuestion { Scope = PhamViAIConstants.Chung, Message = "Xin chào" }, cts.Token);
            Require(res5 is ForbidResult, $"TC-AI-05: Admin phải bị Forbid khỏi AI nghiệp vụ (got {res5.GetType().Name})");
            Console.WriteLine("PASS: TC-AI-05 Admin is forbidden from livestock AI assistant.");

            var savedTelemetry = await db.AiUsageEvents.AsNoTracking().CountAsync(cts.Token);
            Require(savedTelemetry == 1, $"Chỉ đúng 1 lần gọi provider thật (TC-AI-01), thực tế: {savedTelemetry}");
            Console.WriteLine("PASS: AI Live telemetry confirmed exactly 1 real LLM call (TC-AI-02..05 never reached external provider).");
        }
        finally
        {
            await using var cleanupScope = provider.CreateAsyncScope();
            await cleanupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
            Console.WriteLine("AI Live checks: isolated database removed.");
        }
    }

    private static async Task<ApplicationUser> CreateUserAsync(UserManager<ApplicationUser> mgr, string id, string name, string role)
    {
        var user = new ApplicationUser { Id = id, UserName = id, Email = $"{id}@pigfarmai.local", HoTen = name, DangHoatDong = true };
        var res = await mgr.CreateAsync(user);
        if (!res.Succeeded) throw new Exception("CreateUser failed: " + string.Join("; ", res.Errors.Select(e => e.Description)));
        await mgr.AddToRoleAsync(user, role);
        return user;
    }

    private static string ResolveWebProjectDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PigFarmAI.Web");
            if (File.Exists(Path.Combine(candidate, "appsettings.json"))) return candidate;
            dir = dir.Parent;
        }
        return @"f:\PigFarmAI\src\PigFarmAI.Web";
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL AI Live: " + message);
    }
}
