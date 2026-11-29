using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PigFarmAI.Web.Controllers;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;
using PigFarmAI.Web.Services.Excel;

static class SqlRegressionChecks
{
    // Explicit opt-in only. Never read the application's connection string or use an existing database.
    public static async Task RunAsync()
    {
        var dbName = "PigFarmAI_Checks_" + Guid.NewGuid().ToString("N");
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
        {
            DataSource = @".\SQLEXPRESS", InitialCatalog = dbName, IntegratedSecurity = true,
            TrustServerCertificate = true, ConnectTimeout = 10, Pooling = true
        }.ConnectionString;
        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connection));
        services.AddIdentityCore<ApplicationUser>(o => o.Stores.MaxLengthForKeys = 128).AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<ILivestockAuthorizationService, LivestockAuthorizationService>();
        services.AddScoped<ISoPhatSinhService, SoPhatSinhService>();
        services.AddScoped<AdminTelemetryService>();
        await using var provider = services.BuildServiceProvider();
        Console.WriteLine("SQL checks: isolated database " + dbName);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<ApplicationDbContext>();
            await db.GetService<IMigrator>().MigrateAsync("20261118093920_AddMonthlyFeedQuotaTable");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO Chuongs (MaChuong, TenChuong, SucChua, DangHoatDong)
                VALUES ('LEGACY-BARN', 'Legacy barn', 100, 1);
                INSERT INTO LoNuois (MaLo, ChuongId, NgayTao, DangHoatDong)
                SELECT 'LEGACY-BATCH', ChuongId, GETDATE(), 0 FROM Chuongs WHERE MaChuong = 'LEGACY-BARN';
                """);
            await db.Database.MigrateAsync();
            var runtimeConfig = new CauHinhHeThong { MoHinhAI = "gpt-4.1-runtime-check" };
            db.CauHinhHeThongs.Add(runtimeConfig);
            await db.SaveChangesAsync();
            var aiDefaults = Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "test-key", Model = "gpt-4.1-mini" });
            var fakeTransport = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK,
                """{"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"Test answer"}]}]}""");
            using var fakeHttp = new HttpClient(fakeTransport);
            OpenAiChatService RuntimeChat() => new(fakeHttp, aiDefaults, NullLogger<OpenAiChatService>.Instance,
                new AiRuntimeSettings(db, aiDefaults));
            var configuredAnswer = await RuntimeChat().AskAsync("Test model configuration", [], default);
            using (var payload = JsonDocument.Parse(fakeTransport.Body!))
                Require(configuredAnswer.Answer == "Test answer" &&
                    payload.RootElement.GetProperty("model").GetString() == runtimeConfig.MoHinhAI,
                    "stored model is sent in the provider request");
            runtimeConfig.BatTroLyAI = false;
            await db.SaveChangesAsync();
            Require((await RuntimeChat().AskAsync("Test disabled AI", [], default)).StatusCode == 503 && fakeTransport.Calls == 1,
                "disabled AI configuration prevents a provider call");
            db.CauHinhHeThongs.Remove(runtimeConfig);
            await db.SaveChangesAsync();
            Require((await new AiRuntimeSettings(db, aiDefaults).GetAsync()).Model == aiDefaults.Value.Model,
                "missing override uses deployment model");
            Console.WriteLine("PASS: Admin runtime model override and AI switch");
            var migrated = await db.LoNuois.AsNoTracking().Include(l => l.Chuongs).SingleAsync(l => l.MaLo == "LEGACY-BATCH");
            Require(migrated.Chuongs.Single().MaChuong == "LEGACY-BARN", "migration preserves the existing barn assignment");
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in AppRoles.AllRoles) Require((await roles.CreateAsync(new IdentityRole(role))).Succeeded, "seed role");
            async Task<ClaimsPrincipal> AddUser(string id, string role)
            {
                var user = new ApplicationUser { Id = id, UserName = id, HoTen = id };
                Require((await users.CreateAsync(user)).Succeeded, "seed user");
                Require((await users.AddToRoleAsync(user, role)).Succeeded, "seed user role");
                return new ClaimsPrincipal(new ClaimsIdentity([
                    new(ClaimTypes.NameIdentifier, id), new(ClaimTypes.Name, id), new(ClaimTypes.Role, role)
                ], "sql-checks"));
            }
            var owner = await AddUser("owner", AppRoles.ChuTrai);
            var manager = await AddUser("manager", AppRoles.QuanLy);
            var staff = await AddUser("staff", AppRoles.NhanVien);
            var unassigned = await AddUser("unassigned", AppRoles.NhanVien);
            var admin = await AddUser("admin", AppRoles.Admin);
            var codeTime = new DateTime(2026, 11, 24, 10, 30, 0);
            var legacyCountCodes = new[]
            {
                "KD-17EC327AE9D0408FA1597E7CEA8DB951",
                "KD-0C195AA4B7CC4320A2AE2DAFEC4CEAEA"
            };
            var existingCountCode = "KD-20261124103000";
            foreach (var code in legacyCountCodes.Append(existingCountCode))
            {
                db.PhieuNghiepVus.Add(new PhieuNghiepVu
                {
                    LoId = migrated.LoId, NguoiLapId = "owner", MaPhieu = code,
                    LoaiPhieu = LoaiPhieuConstants.KiemDem, TaoLuc = codeTime
                });
            }
            await db.SaveChangesAsync();

            await db.GetService<IMigrator>().MigrateAsync("20261125054913_AllowMultipleBarnsPerBatch");
            await db.Database.MigrateAsync();
            var normalizedCountCodes = await db.PhieuNghiepVus.AsNoTracking()
                .Where(p => p.LoId == migrated.LoId).OrderBy(p => p.PhieuId)
                .Select(p => new { p.MaPhieu, p.MaPhieuCu }).ToListAsync();
            Require(normalizedCountCodes.Select(p => p.MaPhieu).SequenceEqual(
                ["KD-20261124103001", "KD-20261124103002", existingCountCode]),
                "legacy stock count codes become short and skip occupied timestamps");
            Require(normalizedCountCodes.Take(2).Select(p => p.MaPhieuCu).SequenceEqual(legacyCountCodes),
                "legacy stock count codes are preserved for reference");

            var now = DateTime.Now;
            var batches = Enumerable.Range(1, 4).Select(i => new LoNuoi
            {
                MaLo = "CHECK-" + i, NgayTao = DateTime.Today.AddDays(-40),
                Chuongs = [new Chuong { MaChuong = "C-" + i, TenChuong = "Test barn", SucChua = 200 }]
            }).ToList();
            db.LoNuois.AddRange(batches);
            await db.SaveChangesAsync();
            foreach (var id in new[] { "manager", "staff" })
            {
                db.PhanCongs.AddRange(
                    new() { LoId = batches[0].LoId, NguoiDungId = id, TuLuc = now.AddDays(-3) },
                    new() { LoId = batches[2].LoId, NguoiDungId = id, TuLuc = now.AddDays(-3), DenLuc = now.AddDays(-1) },
                    new() { LoId = batches[3].LoId, NguoiDungId = id, TuLuc = now.AddDays(1) });
            }
            await db.SaveChangesAsync();
            var auth = sp.GetRequiredService<ILivestockAuthorizationService>();
            foreach (var principal in new[] { manager, staff })
            {
                Require(await auth.CanManageLoAsync(principal, batches[0].LoId), "active assignment permits write");
                Require(!await auth.CanManageLoAsync(principal, batches[1].LoId), "unassigned active batch denies write");
                Require(!await auth.CanManageLoAsync(principal, batches[2].LoId), "expired assignment denies write");
                Require(!await auth.CanManageLoAsync(principal, batches[3].LoId), "future assignment denies write");
                var ids = await auth.GetPermittedLoIdsAsync(principal);
                Require(!ids.Contains(batches[1].LoId), "list excludes unassigned batch");
            }
            Require(await auth.CanAccessLoAsync(manager, batches[2].LoId), "manager retains historical read");
            Require(!await auth.CanAccessLoAsync(staff, batches[2].LoId), "staff expired read denied");
            Require((await auth.GetPermittedLoIdsAsync(unassigned)).Count == 0, "unassigned staff sees no farm data");
            Require(!await auth.CanManageLoAsync(admin, batches[0].LoId), "admin cannot manage livestock");
            var capture = new CapturingChat();
            TroLyAIController Controller(ClaimsPrincipal principal) => new(capture, auth, new LivestockMetricService(), db,
                sp.GetRequiredService<AdminTelemetryService>())
            {
                ControllerContext = new() { HttpContext = new DefaultHttpContext { User = principal } }
            };
            var denied = await Controller(staff).Ask(new() { Message = "Show data", Scope = "MOT_LO", LoId = batches[1].LoId }, default);
            Require(denied is ObjectResult { StatusCode: 403 } && capture.Calls == 0, "AI outside scope rejected without provider call");
            Require(await Controller(owner).Ask(new() { Message = "Show", Scope = "UNKNOWN" }, default) is BadRequestObjectResult, "invalid AI scope rejected");
            Require(await Controller(owner).Ask(new() { Message = "Show", Scope = "MOT_LO" }, default) is BadRequestObjectResult, "missing AI batch rejected");
            Require(await Controller(owner).Ask(new() { Message = new string('x', 2001) }, default) is BadRequestObjectResult, "oversized AI input rejected");
            var loId = batches[0].LoId;
            var openingAt = DateTime.Today.AddDays(-20).AddHours(8);
            PhieuNghiepVu Ticket(string code, string type, params ChiTietGhiNhan[] details) => new()
            {
                MaPhieu = code, LoId = loId, NguoiLapId = "owner", LoaiPhieu = type,
                TrangThai = TrangThaiPhieuConstants.ChinhThuc, ChiTietGhiNhans = details
            };
            var opening = Ticket("OPEN", "MO_LO", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "MO_DAN", SoCon = 100, SoKg = 2000, PhatSinhLuc = openingAt });
            var care = Ticket("CARE", "CHAM_SOC",
                new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CHET", SoCon = 10, PhatSinhLuc = openingAt.AddDays(5) },
                new ChiTietGhiNhan { STT = 2, LoaiGhiNhan = "CAM", SoKg = 1000, PhatSinhLuc = openingAt.AddDays(5) });
            var sample = Ticket("SAMPLE", "CAN_MAU", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAN_MAU", SoCon = 10, SoKg = 300, PhatSinhLuc = openingAt.AddDays(10) });
            var sale = Ticket("SALE", "XUAT_BAN", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "XUAT_DAN", SoCon = 20, SoKg = 2000, PhatSinhLuc = openingAt.AddDays(15) });
            db.PhieuNghiepVus.AddRange(opening, care, sample, sale);
            db.NhatKyNgays.Add(new NhatKyNgay { LoId = loId, Ngay = openingAt.AddDays(10).Date, ChotLuc = now });
            await db.SaveChangesAsync();
            var ledger = sp.GetRequiredService<ISoPhatSinhService>();
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                foreach (var p in new[] { opening, care, sale }) Require((await ledger.PostApprovedPhieuAsync(p.PhieuId, "owner")).Success, "seed ledger");
                await tx.CommitAsync();
            }
            Require(await ledger.GetCurrentStockAsync(loId) == 70, "initial SQL stock");
            await Controller(owner).Ask(new() { Message = "Analyze", Scope = "MOT_LO", LoId = loId }, default);
            Require(capture.Context?.Contains("1000 g/ngày") == true, "AI ADG uses 10 measured days, not 40 dossier days or 20 current days");
            Require(capture.Context?.Contains("mở đàn: 20 ngày") == true, "AI age starts at opening");
            Require(capture.Context?.Contains("FCR đến mốc cân") == true && capture.Context.Contains(1.43m.ToString("0.00") + " kg cám/kg tăng trọng"), "AI FCR excludes the later sale and uses stock at the weighing time");
            JsonElement JsonResult(IActionResult action) => JsonSerializer.SerializeToElement(
                ((ObjectResult)action).Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var savedAi = JsonResult(await Controller(owner).History("MOT_LO", loId, default)).GetProperty("items");
            var aiSources = savedAi[0].GetProperty("sources").EnumerateArray().ToList();
            Require(savedAi[0].GetProperty("question").GetString() == "Analyze" &&
                aiSources.Any(s => s.GetProperty("maPhieu").GetString() == "SAMPLE" &&
                    s.GetProperty("nhatKy").GetString() == "Đã chốt") &&
                aiSources.Any(s => s.GetProperty("maPhieu").GetString() == "CARE" &&
                    s.GetProperty("nhatKy").GetString() == "Chưa có nhật ký"),
                "history persists verified ticket references with journal status");
            Require(JsonResult(await Controller(manager).History("MOT_LO", loId, default)).GetProperty("items").GetArrayLength() == 0 &&
                JsonResult(await Controller(owner).History("CHUNG", loId, default)).GetProperty("items").GetArrayLength() == 0,
                "AI history is isolated by account and mode");
            await Controller(owner).Ask(new() { Message = "Follow-up", Scope = "MOT_LO", LoId = loId }, default);
            Require(capture.History.Select(t => t.Content).SequenceEqual(["Analyze", "Test answer"]),
                "AI follow-up uses previous server-stored turns");
            await Controller(staff).Ask(new() { Message = "Stock", Scope = "MOT_LO", LoId = loId }, default);
            var staffHistory = JsonResult(await Controller(staff).History("MOT_LO", loId, default)).GetProperty("items");
            Require(staffHistory[0].GetProperty("sources").EnumerateArray().Any(s =>
                s.GetProperty("nguon").GetString() == "Xuất đàn" && s.GetProperty("phieuId").ValueKind == JsonValueKind.Null),
                "staff receive a ledger reference without restricted ticket identifiers");
            await Controller(staff).Ask(new() { Message = "Assigned stock", Scope = "TOAN_TRAI" }, default);
            var staffAssignment = await db.PhanCongs.SingleAsync(p => p.NguoiDungId == "staff" && p.LoId == loId);
            staffAssignment.DenLuc = now.AddSeconds(-1);
            await db.SaveChangesAsync();
            Require(await Controller(staff).History("MOT_LO", loId, default) is ObjectResult { StatusCode: 403 } &&
                JsonResult(await Controller(staff).History("TOAN_TRAI", null, default)).GetProperty("items").GetArrayLength() == 0,
                "revoking assignment blocks batch history and hides former aggregate history");
            staffAssignment.DenLuc = null;
            await db.SaveChangesAsync();
            var correction = Ticket("FIX-CARE", "DIEU_CHINH",
                new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CHET", SoCon = 2, PhatSinhLuc = openingAt.AddDays(5) },
                new ChiTietGhiNhan { STT = 2, LoaiGhiNhan = "CAM", SoKg = 100, PhatSinhLuc = openingAt.AddDays(5) });
            correction.MaNguonNgoai = "DIEUCHINH_PHIEU:" + care.PhieuId;
            db.PhieuNghiepVus.Add(correction);
            await db.SaveChangesAsync();
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                var result = await ledger.PostDieuChinhPhieuAsync(correction.PhieuId, care.PhieuId, "owner");
                Require(result.Success, "SQL correction posts: " + result.ErrorMessage);
                await tx.CommitAsync();
            }
            Require(await ledger.GetCurrentStockAsync(loId) == 78, "corrected stock is 78");
            Require(await ledger.GetStockAtTimeAsync(loId, openingAt.AddDays(6)) == 98, "historical stock reflects reversal and replacement");
            Require(care.ChiTietGhiNhans.First(d => d.LoaiGhiNhan == "CHET").SoCon == 10, "original quantities preserved");
            var feed = await db.ChiTietGhiNhans.Where(d => d.PhieuNghiepVu!.LoId == loId
                && d.PhieuNghiepVu.TrangThai == "CHINH_THUC" && d.LoaiGhiNhan == "CAM").SumAsync(d => d.SoKg);
            Require(feed == 100, "corrected feed excludes superseded source");
            var correctedAnswer = JsonResult(await Controller(owner).Ask(new() { Message = "Updated", Scope = "MOT_LO", LoId = loId }, default));
            var currentSources = correctedAnswer.GetProperty("sources").EnumerateArray().Select(s => s.GetProperty("maPhieu").GetString()).ToList();
            Require(currentSources.Contains("FIX-CARE") && !currentSources.Contains("CARE"),
                "new citations use effective replacement rather than superseded ticket");
            Require(await Controller(owner).ClearHistory("MOT_LO", loId, default) is NoContentResult &&
                JsonResult(await Controller(owner).History("MOT_LO", loId, default)).GetProperty("items").GetArrayLength() == 0 &&
                JsonResult(await Controller(staff).History("MOT_LO", loId, default)).GetProperty("items").GetArrayLength() == 1,
                "clearing history only deletes the caller's conversation");
            Console.WriteLine("PASS: AI server history, source status, substitutions and scope isolation");
            var before = await db.SoPhatSinhs.CountAsync();
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                Require(!(await ledger.PostDieuChinhPhieuAsync(correction.PhieuId, care.PhieuId, "owner")).Success, "second correction cannot reverse source twice");
                await tx.RollbackAsync();
            }
            Require(await db.SoPhatSinhs.CountAsync() == before, "duplicate attempt adds no entries");
            // Two contexts have already read the same original before either posts.
            var fixA = Ticket("SALE-A", "DIEU_CHINH", new ChiTietGhiNhan
                { STT = 1, LoaiGhiNhan = "XUAT_DAN", SoCon = 15, SoKg = 1500, PhatSinhLuc = openingAt.AddDays(15) });
            var fixB = Ticket("SALE-B", "DIEU_CHINH", new ChiTietGhiNhan
                { STT = 1, LoaiGhiNhan = "XUAT_DAN", SoCon = 10, SoKg = 1000, PhatSinhLuc = openingAt.AddDays(15) });
            fixA.TrangThai = fixB.TrangThai = "CHO_XAC_NHAN";
            fixA.MaNguonNgoai = fixB.MaNguonNgoai = "DIEUCHINH_PHIEU:" + sale.PhieuId;
            db.PhieuNghiepVus.AddRange(fixA, fixB);
            await db.SaveChangesAsync();
            await using var scopeA = provider.CreateAsyncScope();
            await using var scopeB = provider.CreateAsyncScope();
            foreach (var candidate in new[] { scopeA, scopeB })
                await candidate.ServiceProvider.GetRequiredService<ApplicationDbContext>().PhieuNghiepVus
                    .Include(p => p.ChiTietGhiNhans).SingleAsync(p => p.PhieuId == sale.PhieuId);
            async Task<bool> PostConcurrent(IServiceProvider candidate, long correctionId)
            {
                var candidateDb = candidate.GetRequiredService<ApplicationDbContext>();
                await using var tx = await candidateDb.Database.BeginTransactionAsync();
                var request = await candidateDb.PhieuNghiepVus.FindAsync(correctionId);
                request!.TrangThai = "CHINH_THUC";
                await candidateDb.SaveChangesAsync();
                var result = await candidate.GetRequiredService<ISoPhatSinhService>()
                    .PostDieuChinhPhieuAsync(correctionId, sale.PhieuId, "owner");
                if (result.Success) await tx.CommitAsync();
                else await tx.RollbackAsync();
                return result.Success;
            }
            var outcomes = await Task.WhenAll(PostConcurrent(scopeA.ServiceProvider, fixA.PhieuId),
                PostConcurrent(scopeB.ServiceProvider, fixB.PhieuId));
            Require(outcomes.Count(x => x) == 1, "only one competing correction may replace the original");
            Require(await ledger.GetCurrentStockAsync(loId) is 83 or 88, "competing correction does not double-reduce stock");
            await PrioritySqlChecks.RunAsync(provider, owner, manager, staff, loId);
            await CheckExcelOpeningWithoutBarnAsync(provider);
            Console.WriteLine("PASS: SQL concurrent corrections only apply one replacement");            Console.WriteLine("PASS: SQL migrations, live authorization, AI scope/ADG and actual correction ledger/history/feed");
        }
        finally
        {
            // Delete only the GUID-named database allocated by this invocation.
            if (!dbName.StartsWith("PigFarmAI_Checks_", StringComparison.Ordinal)
                || !Guid.TryParseExact(dbName["PigFarmAI_Checks_".Length..], "N", out _))
                throw new InvalidOperationException("Unexpected test database name; cleanup refused.");
            await using var cleanup = provider.CreateAsyncScope();
            var db = cleanup.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureDeletedAsync();
            Console.WriteLine("SQL checks: isolated database removed.");
        }
    }
    private static async Task CheckExcelOpeningWithoutBarnAsync(IServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ledger = scope.ServiceProvider.GetRequiredService<ISoPhatSinhService>();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var importer = new LoNuoiExcelImportService(db, ledger, cache, NullLogger<LoNuoiExcelImportService>.Instance);

        foreach (var postImmediately in new[] { true, false })
        {
            var code = postImmediately ? "EXCEL-NO-BARN-NOW" : "EXCEL-NO-BARN-PENDING";
            var sheet = new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.DataSheetName,
                [LoNuoiExcelTemplate.Headers.Cast<object?>().ToArray(),
                    new object?[] { code, "", DateTime.Today.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture), 80, 1600 }],
                [18, 18, 18, 18, 18]);
            using var workbook = new MemoryStream(SimpleXlsxWriter.Build([sheet]));
            var preview = await importer.PreviewAsync(workbook, "opening.xlsx", "owner");
            Require(preview.CanCommit && preview.SoLoChuaCoChuong == 1, "preview accepts a batch without barns");
            var result = await importer.CommitAsync(preview.Token, "owner", postImmediately);
            Require(result.Success && result.SoDaTao == 1, result.ErrorMessage ?? "import creates the batch");
            var ticket = await db.PhieuNghiepVus.SingleAsync(p => p.MaPhieu == $"ML-{code}");
            if (!postImmediately)
            {
                Require(await ledger.GetCurrentStockAsync(ticket.LoId) == 0, "pending Excel opening has no ledger entries");
                await using var transaction = await db.Database.BeginTransactionAsync();
                ticket.TrangThai = TrangThaiPhieuConstants.ChinhThuc;
                ticket.NguoiXacNhanId = "owner";
                ticket.XacNhanLuc = DateTime.Now;
                await db.SaveChangesAsync();
                var posted = await ledger.PostApprovedPhieuAsync(ticket.PhieuId, "owner");
                Require(posted.Success, posted.ErrorMessage ?? "approve pending Excel opening without barns");
                await transaction.CommitAsync();
            }
            Require(await ledger.GetCurrentStockAsync(ticket.LoId) == 80 && ticket.SucChuaTaiMo == null,
                "Excel posts the opening without assigning a barn or inventing capacity");
            Require(result.Items.Single().DaGhiSo == postImmediately && result.Items.Single().MaChuongDaGan == "",
                "import result reflects posting mode and actual barn assignment");
            workbook.Position = 0;
            var repeated = await importer.PreviewAsync(workbook, "opening.xlsx", "owner");
            Require(!repeated.CanCommit && repeated.SoDaTonTai == 1 && await ledger.GetCurrentStockAsync(ticket.LoId) == 80,
                "reimport skips the existing batch without increasing stock");
            Require(await importer.CancelAsync(preview.Token, "owner") != null,
                "cancellation rejects both immediately posted and later approved Excel openings");
        }

        var cancelSheet = new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.DataSheetName,
            [LoNuoiExcelTemplate.Headers.Cast<object?>().ToArray(),
                new object?[] { "EXCEL-CANCEL", "EXCEL-CANCEL-BARN", DateTime.Today.ToString("yyyy-MM-dd"), 80, 1600 }],
            [18, 18, 18, 18, 18]);
        using var cancelWorkbook = new MemoryStream(SimpleXlsxWriter.Build([cancelSheet]));
        var pending = await importer.PreviewAsync(cancelWorkbook, "cancel.xlsx", "owner");
        var imported = await importer.CommitAsync(pending.Token, "owner", false);
        Require(imported.CanCancel && imported.Items.Single().CreatedBarns.Count == 1,
            "pending import records the barn created by the import");
        Require(await importer.CancelAsync(pending.Token, "manager") != null, "another account cannot cancel this import");
        db.ChangeTracker.Clear();
        Require(await importer.CancelAsync(pending.Token, "owner") == null, "owner can cancel an untouched pending import");
        Require(!await db.LoNuois.AnyAsync(l => l.MaLo == "EXCEL-CANCEL") &&
            !await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "ML-EXCEL-CANCEL") &&
            !await db.Chuongs.AnyAsync(c => c.MaChuong == "EXCEL-CANCEL-BARN"),
            "cancellation removes the pending batch, opening ticket and auto-created barn");
    }

    private static void Require(bool value, string message) { if (!value) throw new Exception("FAIL SQL: " + message); }
    private sealed class CapturingChat : IOpenAiChatService
    {
        public bool IsConfigured => true;
        public int Calls { get; private set; }
        public string? Context { get; private set; }
        public IReadOnlyList<AiTurn> History { get; private set; } = [];
        public Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken, string? systemContext = null)
        {
            Calls++; Context = systemContext; History = history;
            return Task.FromResult(new AiResult("Test answer", null));
        }
    }
}
