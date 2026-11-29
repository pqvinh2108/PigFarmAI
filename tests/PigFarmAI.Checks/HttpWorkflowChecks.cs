using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services.Excel;

// Opt-in HTTP checks with real Identity cookies, Razor forms, antiforgery and SQL Server.
// No application connection string, SMTP credentials or external AI calls are used.
static class HttpWorkflowChecks
{
    public static async Task RunAsync(bool withBrowser = false, bool browserOnly = false, bool responsiveOnly = false)
    {
        var dbName = "PigFarmAI_HttpChecks_" + Guid.NewGuid().ToString("N");
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
        {
            DataSource = @".\SQLEXPRESS",
            InitialCatalog = dbName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Pooling = true,
            ConnectTimeout = 10
        }.ConnectionString;
        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connection));
        services.AddIdentityCore<ApplicationUser>(o => o.Stores.MaxLengthForKeys = 128)
            .AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        var tempRoot = Path.Combine(Path.GetTempPath(), dbName);
        Directory.CreateDirectory(tempRoot);
        Process? host = null;
        var hostLog = new System.Collections.Concurrent.ConcurrentQueue<string>();
        void Capture(string? line) { if (line != null) { hostLog.Enqueue(line); while (hostLog.Count > 40) hostLog.TryDequeue(out _); } }
        Console.WriteLine("HTTP checks: isolated database " + dbName);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.GetService<IRelationalDatabaseCreator>().CreateAsync();
            await CheckMissingSchemaAsync(connection, tempRoot);
            await db.Database.MigrateAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in AppRoles.AllRoles) IdentityOk(await roles.CreateAsync(new IdentityRole(role)));
            var password = "HttpChecks!" + Guid.NewGuid().ToString("N");
            foreach (var (id, role) in new[] { ("owner", AppRoles.ChuTrai), ("manager", AppRoles.QuanLy), ("staff", AppRoles.NhanVien), ("admin", AppRoles.Admin) })
            {
                // Deliberately different username and email exercises the email login contract.
                var user = new ApplicationUser { Id = id, UserName = "http-" + id, Email = id + "@checks.invalid", EmailConfirmed = id != "owner", HoTen = id };
                IdentityOk(await users.CreateAsync(user, password));
                IdentityOk(await users.AddToRoleAsync(user, role));
            }
            var batch = new LoNuoi { MaLo = "HTTP-FLOW", Chuongs = [new Chuong { MaChuong = "HTTP-C1", TenChuong = "HTTP test barn", SucChua = 60 },
                new Chuong { MaChuong = "HTTP-C3", TenChuong = "Second HTTP test barn", SucChua = 60 }] };
            var other = new LoNuoi { MaLo = "HTTP-PRIVATE", Chuongs = [new Chuong { MaChuong = "HTTP-C2", TenChuong = "Private barn", SucChua = 200 }] };
            db.LoNuois.AddRange(batch, other);
            await db.SaveChangesAsync();
            foreach (var id in new[] { "manager", "staff" })
                db.PhanCongs.Add(new PhanCong { LoId = batch.LoId, NguoiDungId = id, TuLuc = DateTime.Today.AddDays(-60) });
            await db.SaveChangesAsync();

            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            var baseUri = new Uri($"http://127.0.0.1:{port}");
            var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
            var start = new ProcessStartInfo(hostPath) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = tempRoot };
            var webAssembly = typeof(PigFarmAI.Web.Controllers.HomeController).Assembly.Location;
            start.ArgumentList.Add("exec");
            start.ArgumentList.Add("--runtimeconfig");
            start.ArgumentList.Add(Path.ChangeExtension(typeof(HttpWorkflowChecks).Assembly.Location, ".runtimeconfig.json"));
            start.ArgumentList.Add("--depsfile");
            start.ArgumentList.Add(Path.ChangeExtension(typeof(HttpWorkflowChecks).Assembly.Location, ".deps.json"));
            start.ArgumentList.Add(webAssembly);
            start.ArgumentList.Add("--contentRoot"); start.ArgumentList.Add(tempRoot);
            start.ArgumentList.Add("--urls"); start.ArgumentList.Add(baseUri.ToString());
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["DOTNET_ENVIRONMENT"] = "Development";
            start.Environment["ConnectionStrings__DefaultConnection"] = connection;
            start.Environment["SeedData__Enabled"] = "false";
            start.Environment["Authentication__RequireConfirmedEmail"] = "false";
            start.Environment["Logging__LogLevel__Default"] = "Warning";
            start.Environment["Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics"] = "Information";
            host = new Process { StartInfo = start };
            host.OutputDataReceived += (_, e) => Capture(e.Data);
            host.ErrorDataReceived += (_, e) => Capture(e.Data);
            host.Start(); host.BeginOutputReadLine(); host.BeginErrorReadLine();
            using var anonymous = Client(baseUri);
            var ready = false;
            for (var attempt = 0; attempt < 100 && !host.HasExited; attempt++)
            {
                try { using var response = await anonymous.GetAsync("/Identity/Account/Login"); ready = response.StatusCode == HttpStatusCode.OK; if (ready) break; }
                catch (HttpRequestException) { }
                await Task.Delay(200);
            }
            Check(ready, "HTTP host starts");
            if (browserOnly)
            {
                if (responsiveOnly)
                {
                    db.PhanCongs.Add(new PhanCong
                    {
                        LoId = other.LoId, NguoiDungId = "manager",
                        TuLuc = DateTime.Today.AddDays(-2), DenLuc = DateTime.Today.AddDays(-1)
                    });
                    await db.SaveChangesAsync();
                }
                await BrowserWorkflowChecks.RunAsync(baseUri, password, batch.LoId, db, layoutOnly: responsiveOnly);
                return;
            }
            using (var response = await anonymous.GetAsync("/LoNuoi"))
                Check(IsRedirect(response) && response.Headers.Location?.OriginalString.Contains("/Identity/Account/Login") == true, "anonymous request requires login");
            using var owner = Client(baseUri); using var manager = Client(baseUri);
            using var staff = Client(baseUri); using var admin = Client(baseUri);
            using (var result = await Post(owner, "/Identity/Account/Login", "/Identity/Account/Login", new { },
                new() { ["Input.Email"] = "owner@checks.invalid", ["Input.Password"] = "Incorrect-Password!" }))
                Check(result.StatusCode == HttpStatusCode.OK, "incorrect password redisplays login form");
            foreach (var (client, id) in new[] { (owner, "owner"), (manager, "manager"), (staff, "staff"), (admin, "admin") })
            {
                using var result = await Post(client, "/Identity/Account/Login", "/Identity/Account/Login", new { Input = "unused" },
                    new() { ["Input.Email"] = id + "@checks.invalid", ["Input.Password"] = password });
                Check(IsRedirect(result), id + " logs in by email using a real cookie");
            }
            const string profile = "/Identity/Account/Manage";
            var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRpgAAAAASUVORK5CYII=");
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(png), "avatarFile", "profile.png");
                using var result = await Post(owner, profile, profile + "?handler=UploadAvatar", new { }, upload: upload);
                Check(IsRedirect(result), "avatar upload saves through profile form");
            }
            using (var result = await owner.GetAsync(profile + "?handler=Avatar"))
                Check(result.IsSuccessStatusCode && result.Content.Headers.ContentType?.MediaType == "image/png" &&
                    (await result.Content.ReadAsByteArrayAsync()).SequenceEqual(png), "owner sees their saved profile image");
            using (var result = await manager.GetAsync(profile + "?handler=Avatar"))
                Check(result.StatusCode == HttpStatusCode.NotFound, "avatar endpoint serves only the current account image");
            using (var result = await owner.GetAsync(profile))
                Check((await result.Content.ReadAsStringAsync()).Contains("handler=Avatar"), "saved avatar renders in the profile");
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new StringContent("invalid image"), "avatarFile", "invalid.png");
                using var result = await Post(owner, profile, profile + "?handler=UploadAvatar", new { }, upload: upload);
                Check(IsRedirect(result), "invalid avatar returns to the profile");
            }
            using (var result = await owner.GetAsync(profile + "?handler=Avatar"))
                Check((await result.Content.ReadAsByteArrayAsync()).SequenceEqual(png), "invalid file leaves the saved avatar intact");
            using (var result = await Post(owner, profile, profile + "?handler=RemoveAvatar", new { }))
                Check(IsRedirect(result), "profile avatar removal succeeds");
            using (var result = await owner.GetAsync(profile + "?handler=Avatar"))
                Check(result.StatusCode == HttpStatusCode.NotFound, "removed avatar returns to the initial fallback");

            foreach (var (client, path) in new[] { (owner, "/LoNuoi"), (manager, "/PhieuNghiepVu"), (staff, "/KiemDem"),
                (admin, "/Admin/Users"), (admin, "/Admin") })
            {
                using var result = await client.GetAsync(path);
                Check(result.StatusCode == HttpStatusCode.OK, "authorized page renders: " + path);
            }
            db.LoNuois.AddRange(Enumerable.Range(1, 101).Select(i => new LoNuoi
            {
                MaLo = $"HTTP-PAGE-{i:00}",
                NgayTao = DateTime.Today.AddDays(-i),
                DangHoatDong = false,
                Chuongs = other.Chuongs.ToList()
            }));
            await db.SaveChangesAsync();
            var catalogTimer = Stopwatch.StartNew();
            using (var firstPage = await owner.GetAsync("/LoNuoi?q=HTTP-PAGE&status=closed"))
            {
                var html = await firstPage.Content.ReadAsStringAsync();
                Check(firstPage.IsSuccessStatusCode && html.Contains("HTTP-PAGE-10") && !html.Contains("HTTP-PAGE-11"),
                    "batch catalog filters and limits the first page to 10 rows");
                var nextLink = Regex.Match(html, "<a[^>]*href=\"([^\"]+)\"[^>]*>Trang sau</a>");
                Check(nextLink.Success, "batch catalog renders a next-page link");
                using var secondPage = await owner.GetAsync(WebUtility.HtmlDecode(nextLink.Groups[1].Value));
                var nextHtml = await secondPage.Content.ReadAsStringAsync();
                Check(secondPage.IsSuccessStatusCode && nextHtml.Contains("HTTP-PAGE-11") && !nextHtml.Contains("HTTP-PAGE-10"),
                    "batch paging links preserve filters");
            }
            catalogTimer.Stop();
            Console.WriteLine($"INFO HTTP catalog: 101 matching rows, first two pages rendered in {catalogTimer.ElapsedMilliseconds} ms.");
            using (var barnSearch = await manager.GetAsync("/LoNuoi?q=Second%20HTTP%20test%20barn"))
            {
                var html = await barnSearch.Content.ReadAsStringAsync();
                Check(barnSearch.IsSuccessStatusCode && html.Contains("HTTP-FLOW") && !html.Contains("HTTP-PRIVATE"),
                    "batch catalog searches every assigned barn within permissions");
            }

            using (var asset = await owner.GetAsync("/css/site.css"))
                Check(asset.StatusCode == HttpStatusCode.OK && !asset.Headers.Contains("Set-Cookie"), "public static asset does not renew or validate identity cookie");
            using (var result = await staff.GetAsync("/Admin/Users")) Check(Denied(result), "staff cannot access admin users");
            using (var result = await staff.GetAsync("/Admin/Activity?kind=ai")) Check(Denied(result), "staff cannot access AI usage");
            using (var result = await staff.GetAsync("/Admin/Activity")) Check(Denied(result), "staff cannot access login audit");
            Check(await db.LoginAuditEvents.AnyAsync(e => e.UserId == "owner" && e.Succeeded)
                && await db.LoginAuditEvents.AnyAsync(e => !e.Succeeded),
                "login audit records successful and failed attempts");
            using (var result = await admin.GetAsync("/Admin/Activity?userId=owner&result=success"))
                Check(result.IsSuccessStatusCode && (await result.Content.ReadAsStringAsync()).Contains("Nhật ký đăng nhập"),
                    "admin login audit renders with account and success filters");
            db.AiUsageEvents.Add(new AiUsageEvent
            {
                UserId = "owner", OccurredUtc = DateTime.UtcNow, StatusCode = 200,
                Model = "http-check-model", InputTokens = 12, OutputTokens = 5, TotalTokens = 17
            });
            await db.SaveChangesAsync();
            using (var result = await admin.GetAsync("/Admin/Activity?kind=ai&userId=owner&result=success"))
                Check(result.IsSuccessStatusCode && (await result.Content.ReadAsStringAsync()).Contains("http-check-model"),
                    "admin AI usage renders reported tokens with account and success filters");
            using (var result = await admin.GetAsync("/KiemDem")) Check(Denied(result), "admin cannot access livestock counts");
            foreach (var route in new[] { "/PhieuNghiepVu/CreateMoLo", "/PhieuNghiepVu/CreateChamSoc", "/PhieuNghiepVu/CreateCanMau", "/PhieuNghiepVu/CreateXuatBan", "/KiemDem/Create" })
            {
                using var result = await manager.GetAsync(route + "?loId=" + other.LoId);
                Check(Denied(result), "form cannot disclose an unassigned batch: " + route);
            }
            using (var result = await owner.PostAsync("/LoNuoi/CloseBatch", new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = batch.LoId.ToString() })))
                Check(result.StatusCode == HttpStatusCode.BadRequest, "POST without antiforgery is rejected");
            using (var result = await Post(staff, "/KiemDem/Create", "/KiemDem/Create", new { LoId = other.LoId, MaPhieu = "HTTP-OUTSIDE", SoThucTe = 1, PhuongPhap = "test", PhatSinhLuc = DateTime.Today, RequestKey = Guid.NewGuid() }))
                Check(Denied(result), "staff cannot write outside assigned batch");

            var freeBarns = new[]
            {
                new Chuong { MaChuong = "HTTP-FREE1", TenChuong = "Free barn 1", SucChua = 60 },
                new Chuong { MaChuong = "HTTP-FREE2", TenChuong = "Free barn 2", SucChua = 60 },
                new Chuong { MaChuong = "HTTP-EXCEL-BARN", TenChuong = "Excel import test barn", SucChua = 30 }
            };
            db.Chuongs.AddRange(freeBarns);
            await db.SaveChangesAsync();
            var selection = new Dictionary<string, string>
            {
                ["ChuongIds[0]"] = freeBarns[0].ChuongId.ToString(CultureInfo.InvariantCulture),
                ["ChuongIds[1]"] = freeBarns[1].ChuongId.ToString(CultureInfo.InvariantCulture)
            };
            using (var result = await Post(owner, "/LoNuoi/Create", "/LoNuoi/Create", new { MaLo = "HTTP-MULTI", DangHoatDong = true }, selection))
                Check(IsRedirect(result), "batch form accepts two available barns");
            var multi = await db.LoNuois.AsNoTracking().Include(l => l.Chuongs).SingleAsync(l => l.MaLo == "HTTP-MULTI");
            Check(multi.Chuongs.Count == 2 && multi.TongSucChua == 120, "batch saves both barn assignments");
            using (var result = await Post(owner, "/LoNuoi/Create", "/LoNuoi/Create", new { MaLo = "HTTP-CONFLICT", DangHoatDong = true }, selection))
                Check(result.StatusCode == HttpStatusCode.OK, "batch form rejects barns occupied by an active batch");
            Check(!await db.LoNuois.AnyAsync(l => l.MaLo == "HTTP-CONFLICT"), "conflicting batch is not persisted");

            // Exercise Excel import through real authenticated HTTP forms, antiforgery and SQL.
            var sampleDate = DateTime.Today.AddDays(-3).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var excelBytes = BuildImportWorkbook(
                ["HTTP-EXCEL-NEW", "HTTP-EXCEL-BARN", sampleDate, 10, 200m, "Test supplier", "valid row"],
                ["HTTP-MULTI", "HTTP-EXCEL-BARN", sampleDate, 5, 100m, "Test supplier", "existing MaLo must be skipped"],
                ["HTTP-EXCEL-OVER", "HTTP-EXCEL-BARN", sampleDate, 31, 620m, "Test supplier", "over capacity"]);
            var excelImportToken = Guid.Empty;
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(excelBytes), "file", "http-import.xlsx");
                using var preview = await Post(owner, "/LoNuoi/NhapExcel", "/LoNuoi/PreviewExcel", new { }, upload: upload);
                var html = await preview.Content.ReadAsStringAsync();
                Check(preview.StatusCode == HttpStatusCode.OK && html.Contains("1 lô hợp lệ") && html.Contains("1 lô đã có") && html.Contains("1 dòng lỗi"),
                    "Excel HTTP preview classifies valid, existing and over-capacity rows");
                var token = Regex.Match(html, "name=\"token\" value=\"([^\"]+)\"").Groups[1].Value;
                Check(Guid.TryParse(token, out _), "Excel HTTP preview returns a session token");
                excelImportToken = Guid.Parse(token);
                using var commit = await Post(owner, $"/LoNuoi/NhapExcel?token={token}", "/LoNuoi/ConfirmImportExcel",
                    new { token, xacNhanNgay = false });
                Check(IsRedirect(commit), "Excel HTTP confirmation returns the result page");
            }
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent([1, 2, 3]), "file", "not-excel.xls");
                using var invalidExtension = await Post(owner, "/LoNuoi/NhapExcel", "/LoNuoi/PreviewExcel", new { }, upload: upload);
                Check(IsRedirect(invalidExtension), "Excel HTTP rejects non-xlsx files before parsing");
            }
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(new byte[10 * 1024 * 1024 + 1]), "file", "too-large.xlsx");
                using var oversized = await Post(owner, "/LoNuoi/NhapExcel", "/LoNuoi/PreviewExcel", new { }, upload: upload);
                Check(IsRedirect(oversized), "Excel HTTP rejects files larger than 10 MB");
            }
            using (var repeatedCommit = await Post(owner, $"/LoNuoi/NhapExcel?token={excelImportToken}", "/LoNuoi/ConfirmImportExcel",
                       new { token = excelImportToken, xacNhanNgay = false }))
                Check(IsRedirect(repeatedCommit), "repeated Excel confirmation returns the saved result");
            Check(await db.LoNuois.AnyAsync(l => l.MaLo == "HTTP-EXCEL-NEW") &&
                  !await db.LoNuois.AnyAsync(l => l.MaLo == "HTTP-EXCEL-OVER"),
                "Excel import persists valid rows and skips invalid rows");
            Check(await db.LoNuois.CountAsync(l => l.MaLo == "HTTP-MULTI") == 1,
                "Excel import does not duplicate an existing batch");
            Check(await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "ML-HTTP-EXCEL-NEW" && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan),
                "Excel import creates an opening ticket awaiting approval");

            var openingAt = DateTime.Today.AddDays(-10).AddHours(8);
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateMoLo", "/PhieuNghiepVu/CreateMoLo", new { LoId = batch.LoId, MaPhieu = "HTTP-OPEN", SoLuongHeo = 100, TongKhoiLuongKg = 2000, PhatSinhLuc = openingAt, RequestKey = Guid.NewGuid(), XacNhanNgay = true }))
                Check(IsRedirect(result), "opening form accepted");
            var opening = await TicketState(db, "HTTP-OPEN", TrangThaiPhieuConstants.ChinhThuc);
            using (var detail = await owner.GetAsync("/PhieuNghiepVu/Details/" + opening.PhieuId))
                Check(WebUtility.HtmlDecode(await detail.Content.ReadAsStringAsync()).Contains("(10 ngày tuổi)", StringComparison.Ordinal), "ticket detail age uses opening date, not dossier creation");
            await Stock(db, batch.LoId, 100);
            var careData = new { LoId = batch.LoId, MaPhieu = "HTTP-CARE", SoConChet = 2, PhatSinhLuc = openingAt.AddDays(1), RequestKey = Guid.NewGuid(), BieuHienQuanSat = "Test observation", NguyenNhanChet = "Test mortality observation" };
            using (var result = await Post(staff, "/PhieuNghiepVu/CreateChamSoc?loId=" + batch.LoId, "/PhieuNghiepVu/CreateChamSoc", careData))
                Check(IsRedirect(result), "staff sends care ticket");
            var care = await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChoXacNhan);
            await Stock(db, batch.LoId, 100);
            var lateEntryRecordedAfter = DateTime.Now.AddSeconds(-1);
            using (var result = await Post(manager, $"/PhieuNghiepVu/Details/{care.PhieuId}", "/PhieuNghiepVu/Reject", new { id = care.PhieuId, lyDo = "Please verify mortality count" })) Check(IsRedirect(result), "manager returns ticket");
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.TraLai);
            using (var result = await Post(staff, $"/PhieuNghiepVu/Edit/{care.PhieuId}", "/PhieuNghiepVu/EditChamSoc", new { PhieuId = care.PhieuId, careData.LoId, careData.MaPhieu, careData.SoConChet, careData.PhatSinhLuc, careData.RequestKey, careData.BieuHienQuanSat, careData.NguyenNhanChet, submitAction = "send" })) Check(IsRedirect(result), "staff edits returned ticket and resubmits");
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChoXacNhan);
            await Approve(manager, care.PhieuId);
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 98);
            var lateMovement = await db.SoPhatSinhs.AsNoTracking().Include(s => s.ChiTietNguon).SingleAsync(s => s.PhieuCanCuId == care.PhieuId);
            Check(lateMovement.ChiTietNguon!.PhatSinhLuc.Date == careData.PhatSinhLuc.Date && lateMovement.GhiSoLuc >= lateEntryRecordedAfter,
                "late-entered ticket keeps its effective date and records the later posting time");
            using (var result = await Post(manager, "/PhieuNghiepVu/CreateCanMau?loId=" + batch.LoId, "/PhieuNghiepVu/CreateCanMau", new { LoId = batch.LoId, MaPhieu = "HTTP-WEIGH", SoConCanMau = 10, TongKhoiLuongMauKg = 300, PhatSinhLuc = openingAt.AddDays(3), PhuongPhap = "Sample", RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check(IsRedirect(result), "manager sends weighing ticket");
            var weighing = await TicketState(db, "HTTP-WEIGH", TrangThaiPhieuConstants.ChoXacNhan);
            await Approve(manager, weighing.PhieuId);
            await TicketState(db, "HTTP-WEIGH", TrangThaiPhieuConstants.ChoXacNhan);
            Check(true, "manager cannot self-approve even with direct-confirm form value");
            await Approve(owner, weighing.PhieuId);
            await TicketState(db, "HTTP-WEIGH", TrangThaiPhieuConstants.ChinhThuc);
            using (var result = await Post(owner, $"/PhieuNghiepVu/CreateDieuChinh?phieuGocId={care.PhieuId}", "/PhieuNghiepVu/CreateDieuChinh", new { PhieuGocId = care.PhieuId, MaPhieu = "HTTP-CORRECT", PhatSinhLuc = careData.PhatSinhLuc, SoConMoi = 1, LyDoDieuChinh = "Verified mortality was one pig", RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check(IsRedirect(result), "owner submits correction");
            await TicketState(db, "HTTP-CORRECT", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 99);
            Check(await db.ChiTietGhiNhans.AsNoTracking().AnyAsync(d => d.PhieuId == care.PhieuId && d.SoCon == 2), "correction preserves original detail");

            using (var history = await owner.GetAsync($"/NhatKyNgay?tab=approvals&loId={batch.LoId}"))
            {
                var html = WebUtility.HtmlDecode(await history.Content.ReadAsStringAsync());
                Check(history.IsSuccessStatusCode && html.Contains("Lịch sử duyệt phiếu") &&
                    Regex.IsMatch(html, @"HTTP-CARE</a>.*?Đã hủy", RegexOptions.Singleline),
                    "owner sees prior approval even after the ticket was replaced");
            }
            using (var filtered = await owner.GetAsync($"/NhatKyNgay?tab=approvals&loId={batch.LoId}&approval.TicketType=DIEU_CHINH"))
            {
                var html = await filtered.Content.ReadAsStringAsync();
                Check(filtered.IsSuccessStatusCode && html.Contains("HTTP-CORRECT") && !html.Contains("HTTP-CARE"),
                    "approval history filters by ticket type");
            }
            using (var history = await manager.GetAsync("/NhatKyNgay?tab=approvals"))
                Check(Denied(history), "manager cannot open owner approval history");

            using (var result = await Post(staff, "/KiemDem/Create", "/KiemDem/Create", new { LoId = batch.LoId, MaPhieu = "HTTP-COUNT", SoThucTe = 99, PhatSinhLuc = openingAt.AddDays(4), PhuongPhap = "Count all pens", RequestKey = Guid.NewGuid() })) Check(IsRedirect(result), "staff submits physical count");
            var count = await TicketState(db, "HTTP-COUNT", TrangThaiPhieuConstants.ChoXacNhan);
            await Approve(manager, count.PhieuId);
            await TicketState(db, "HTTP-COUNT", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 99);
            Check(!await db.SoPhatSinhs.AnyAsync(s => s.PhieuCanCuId == count.PhieuId), "count creates no stock entries");
            using (var result = await Post(manager, "/KiemDem", "/KiemDem/Reconcile", new { id = count.PhieuId })) Check(IsRedirect(result), "manager reconciles matching count");
            Check(await db.ChiTietGhiNhans.AnyAsync(d => d.PhieuId == count.PhieuId && d.DoiChieuLuc != null), "reconciliation is persisted");
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateChamSoc?loId=" + batch.LoId,
                "/PhieuNghiepVu/CreateChamSoc", new { LoId = batch.LoId, MaPhieu = "HTTP-FCR-FEED",
                    PhatSinhLuc = openingAt.AddDays(2), SoKgCam = 200m, RequestKey = Guid.NewGuid(), XacNhanNgay = true }))
                Check(IsRedirect(result), "owner records feed before the final sale");
            await TicketState(db, "HTTP-FCR-FEED", TrangThaiPhieuConstants.ChinhThuc);
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateXuatBan?loId=" + batch.LoId, "/PhieuNghiepVu/CreateXuatBan", new { LoId = batch.LoId, MaPhieu = "HTTP-SALE", SoLuongXuat = 99, TongKhoiLuongKg = 9900, PhatSinhLuc = openingAt.AddDays(5), RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check(IsRedirect(result), "owner sells remaining stock");
            await TicketState(db, "HTTP-SALE", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 0);
            var futureBatchSchedule = new PhanCong { LoId = batch.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(2) };
            db.PhanCongs.Add(futureBatchSchedule);
            await db.SaveChangesAsync();
            using (var result = await Post(owner, $"/LoNuoi/Details/{batch.LoId}", "/LoNuoi/CloseBatch", new { id = batch.LoId, lyDo = "HTTP workflow complete" })) Check(IsRedirect(result), "owner closes batch");
            Check(await db.LoNuois.AsNoTracking().AnyAsync(l => l.LoId == batch.LoId && !l.DangHoatDong), "batch closure is persisted");

            Check(!await db.PhanCongs.AnyAsync(p => p.PhanCongId == futureBatchSchedule.PhanCongId),
                "batch closure cancels a scheduled assignment");
            Check(await db.PhanCongs.AnyAsync(p => p.LoId == batch.LoId && p.NguoiDungId == "manager" &&
                p.DenLuc > p.TuLuc), "batch closure keeps completed assignment history");

            using (var report = await owner.GetAsync("/BaoCao"))
            {
                var html = WebUtility.HtmlDecode(await report.Content.ReadAsStringAsync());
                Check(report.IsSuccessStatusCode && html.Contains("Cách đọc ADG và FCR") &&
                    html.Contains("g/con/ngày") && html.Contains("kg cám/kg tăng") && html.Contains("Cuối lứa"),
                    "technical report explains ADG and FCR units and shows full-cycle FCR");
            }

            var month = DateTime.Today.AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
            using (var result = await Post(manager, "/KhoaKy", "/KhoaKy/SetLock", new { loId = other.LoId, month, locked = true, reason = "HTTP test" })) Check(Denied(result), "manager cannot lock periods");
            using (var result = await Post(owner, "/KhoaKy", "/KhoaKy/SetLock", new { loId = other.LoId, month, locked = true, reason = "HTTP test" })) Check(IsRedirect(result), "owner locks period");
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateMoLo", "/PhieuNghiepVu/CreateMoLo", new { LoId = other.LoId, MaPhieu = "HTTP-LOCKED", SoLuongHeo = 10, PhatSinhLuc = DateTime.ParseExact(month + "-02", "yyyy-MM-dd", CultureInfo.InvariantCulture), RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check((int)result.StatusCode < 500, "locked period form fails without server error");
            Check(!await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "HTTP-LOCKED"), "locked period prevents HTTP write");

            // Day-close route enforces complete checks; a manager cannot reopen after 48 hours.
            var dayBatch = new LoNuoi { MaLo = "HTTP-DAY-CLOSE", Chuongs = [new Chuong { MaChuong = "HTTP-DAY-BARN", TenChuong = "Day close test", SucChua = 20 }] };
            db.LoNuois.Add(dayBatch);
            await db.SaveChangesAsync();
            db.PhanCongs.Add(new PhanCong { LoId = dayBatch.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(-5) });
            var todayJournal = new NhatKyNgay { LoId = dayBatch.LoId, Ngay = DateTime.Today };
            db.NhatKyNgays.Add(todayJournal);
            await db.SaveChangesAsync();
            using (var result = await Post(owner, $"/NhatKyNgay?loId={dayBatch.LoId}", "/NhatKyNgay/ChotNgay", new { id = todayJournal.NhatKyId }))
                Check(IsRedirect(result), "incomplete day-close request returns safely");
            Check(await db.NhatKyNgays.AnyAsync(n => n.NhatKyId == todayJournal.NhatKyId && n.ChotLuc == null),
                "day cannot close until feed, mortality and observation checks are complete");
            todayJournal.DaKiemTraCam = todayJournal.DaKiemTraChet = todayJournal.DaKiemTraQuanSat = true;
            await db.SaveChangesAsync();
            using (var result = await Post(owner, $"/NhatKyNgay?loId={dayBatch.LoId}", "/NhatKyNgay/ChotNgay", new { id = todayJournal.NhatKyId }))
                Check(IsRedirect(result), "owner closes a complete day");
            todayJournal.ChotLuc = DateTime.Now.AddHours(-49);
            await db.SaveChangesAsync();
            using (var result = await Post(manager, $"/NhatKyNgay?loId={dayBatch.LoId}", "/NhatKyNgay/BoChotNgay", new { id = todayJournal.NhatKyId, lyDo = "late correction" }))
                Check(IsRedirect(result), "manager reopen attempt after 48 hours returns safely");
            Check((await db.NhatKyNgays.AsNoTracking().SingleAsync(n => n.NhatKyId == todayJournal.NhatKyId)).ChotLuc != null,
                "manager cannot reopen a day closed more than 48 hours");
            using (var result = await Post(owner, $"/NhatKyNgay?loId={dayBatch.LoId}", "/NhatKyNgay/BoChotNgay", new { id = todayJournal.NhatKyId, lyDo = "Owner approved late correction" }))
                Check(IsRedirect(result), "owner reopens a day after 48 hours with a reason");
            Check(await db.NhatKyNgays.AsNoTracking().AnyAsync(n => n.NhatKyId == todayJournal.NhatKyId && n.ChotLuc == null) &&
                  await db.LichSuXuLys.AnyAsync(a => a.HanhDong == "BO_CHOT_NGAY"),
                "reopening persists and is audited");
            if (withBrowser)
            {
                foreach (var id in new[] { "manager", "staff" })
                    db.PhanCongs.Add(new PhanCong { LoId = other.LoId, NguoiDungId = id, TuLuc = DateTime.Today.AddDays(-60) });
                await db.SaveChangesAsync();
                await BrowserWorkflowChecks.RunAsync(baseUri, password, other.LoId, db);
            }
            // Revocation must apply to a cookie that was issued before the status change.
            db.ChangeTracker.Clear();
            var futureStaffSchedule = new PhanCong { LoId = other.LoId, NguoiDungId = "staff", TuLuc = DateTime.Today.AddDays(2) };
            var futureManagerSchedule = new PhanCong { LoId = other.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(2) };
            db.PhanCongs.AddRange(futureStaffSchedule, futureManagerSchedule);
            await db.SaveChangesAsync();
            using (var result = await Post(admin, "/Admin/Users", "/Admin/ToggleUserStatus", new { userId = "staff" }))
                Check(IsRedirect(result) && await db.Users.AnyAsync(u => u.Id == "staff" && !u.DangHoatDong),
                    "locking an account with a future assignment succeeds");
            Check(!await db.PhanCongs.AnyAsync(p => p.PhanCongId == futureStaffSchedule.PhanCongId),
                "locking an account cancels its scheduled assignment");
            using (var result = await Post(admin, "/Admin/Users", "/Admin/AssignRole", new { userId = "manager", roleName = AppRoles.Admin }))
                Check(IsRedirect(result) && !await db.PhanCongs.AnyAsync(p => p.PhanCongId == futureManagerSchedule.PhanCongId),
                    "changing an account to Admin cancels its scheduled assignment");
            using (var result = await staff.GetAsync("/KiemDem")) Check(IsRedirect(result) && result.Headers.Location?.OriginalString.Contains("/Identity/Account/Login") == true, "disabled user loses existing cookie access");
            Console.WriteLine(withBrowser
                ? "All HTTP and browser workflow checks passed (real cookies/antiforgery/SQL/Edge; no external AI provider)."
                : "All HTTP workflow checks passed (real cookies/antiforgery/SQL; no browser or AI provider).");
        }
        catch
        {
            Console.Error.WriteLine("HTTP host diagnostics:\n" + string.Join('\n', hostLog));
            throw;
        }
        finally
        {
            if (host is { HasExited: false }) { host.Kill(entireProcessTree: true); await host.WaitForExitAsync(); }
            host?.Dispose();
            if (!Guid.TryParseExact(dbName["PigFarmAI_HttpChecks_".Length..], "N", out _)) throw new InvalidOperationException("Refusing unexpected cleanup target.");
            await using var cleanup = provider.CreateAsyncScope();
            await cleanup.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
            var cleanupPath = Path.GetFullPath(tempRoot);
            var tempBase = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
            if (!string.Equals(Path.GetDirectoryName(cleanupPath), tempBase, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetFileName(cleanupPath), dbName, StringComparison.Ordinal))
                throw new InvalidOperationException("Refusing cleanup outside this test's temporary directory.");
            Directory.Delete(tempRoot, recursive: true);
            Console.WriteLine("HTTP checks: isolated database and host files removed.");
        }
    }

    private static HttpClient Client(Uri uri) => new(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() }) { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(20) };
    private static byte[] BuildImportWorkbook(params object?[][] rows)
    {
        var sheetRows = new List<IReadOnlyList<object?>>
        {
            LoNuoiExcelTemplate.Headers.Select(h => (object?)h).ToArray()
        };
        sheetRows.AddRange(rows.Select(row => (IReadOnlyList<object?>)row));
        return SimpleXlsxWriter.Build([new SimpleXlsxWriter.SheetSpec(
            LoNuoiExcelTemplate.DataSheetName, sheetRows, [18, 18, 16, 14, 16, 22, 26])]);
    }
    private static async Task CheckMissingSchemaAsync(string connection, string tempRoot)
    {
        var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        var start = new ProcessStartInfo(hostPath) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = tempRoot };
        foreach (var argument in new[] { "exec", "--runtimeconfig", Path.ChangeExtension(typeof(HttpWorkflowChecks).Assembly.Location, ".runtimeconfig.json"), "--depsfile", Path.ChangeExtension(typeof(HttpWorkflowChecks).Assembly.Location, ".deps.json"), typeof(PigFarmAI.Web.Controllers.HomeController).Assembly.Location, "--contentRoot", tempRoot, "--urls", "http://127.0.0.1:0" })
            start.ArgumentList.Add(argument);
        start.Environment["ConnectionStrings__DefaultConnection"] = connection;
        start.Environment["SeedData__Enabled"] = "false";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        using var process = Process.Start(start) ?? throw new Exception("Schema guard host failed to launch.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            await process.WaitForExitAsync(deadline.Token);
            var output = await stdout + await stderr;
            var givesInstructions = output.Contains("dotnet ef database update --project src/PigFarmAI.Web", StringComparison.Ordinal)
                && output.Contains("20261117175940_AddStockCountReconciliation", StringComparison.Ordinal);
            if (!givesInstructions) Console.Error.WriteLine("Schema guard diagnostics: " + output);
            Check(process.ExitCode != 0 && givesInstructions, "startup refuses missing schema with migration instructions");
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
        }
    }
    private static bool IsRedirect(HttpResponseMessage r) => r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.SeeOther;
    private static bool Denied(HttpResponseMessage r) => r.StatusCode == HttpStatusCode.Forbidden || (IsRedirect(r) && r.Headers.Location?.OriginalString.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) == true);
    private static void Check(bool value, string name) { if (!value) throw new Exception("FAIL HTTP: " + name); Console.WriteLine("PASS HTTP: " + name); }
    private static void IdentityOk(IdentityResult result) { if (!result.Succeeded) throw new Exception(string.Join("; ", result.Errors.Select(e => e.Description))); }
    private static async Task<HttpResponseMessage> Post(HttpClient client, string formPage, string target, object values, Dictionary<string, string>? extra = null, MultipartFormDataContent? upload = null)
    {
        using var page = await client.GetAsync(formPage);
        Check(page.StatusCode == HttpStatusCode.OK, "form renders " + formPage);
        var html = await page.Content.ReadAsStringAsync();
        var token = Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase)
            .Select(m => m.Value).FirstOrDefault(input => input.Contains("name=\"__RequestVerificationToken\"", StringComparison.Ordinal));
        if (token == null) throw new Exception("Missing antiforgery input on " + formPage);
        var data = values.GetType().GetProperties().Where(p => p.GetValue(values) != null).ToDictionary(p => p.Name, p =>
            p.GetValue(values) is DateTime date ? date.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : Convert.ToString(p.GetValue(values), CultureInfo.InvariantCulture)!);
        if (extra != null) foreach (var item in extra) data[item.Key] = item.Value;
        data["__RequestVerificationToken"] = WebUtility.HtmlDecode(Regex.Match(token, "\\bvalue=\"([^\"]*)\"").Groups[1].Value);
        if (upload == null) return await client.PostAsync(target, new FormUrlEncodedContent(data));

        foreach (var item in data) upload.Add(new StringContent(item.Value), item.Key);
        return await client.PostAsync(target, upload);
    }
    private static async Task Approve(HttpClient client, long id)
    {
        using var response = await Post(client, $"/PhieuNghiepVu/Details/{id}", "/PhieuNghiepVu/Approve", new { id });
        Check(IsRedirect(response), "approve response " + id);
    }
    private static async Task<PhieuNghiepVu> TicketState(ApplicationDbContext db, string code, string expected)
    {
        var ticket = await db.PhieuNghiepVus.AsNoTracking().SingleOrDefaultAsync(p => p.MaPhieu == code);
        Check(ticket?.TrangThai == expected, code + " state = " + expected);
        return ticket!;
    }
    private static async Task Stock(ApplicationDbContext db, long loId, int expected) =>
        Check(await new PigFarmAI.Web.Services.SoPhatSinhService(db).GetCurrentStockAsync(loId) == expected, "persisted ledger stock = " + expected);
}
