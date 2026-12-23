using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;
using PigFarmAI.Web.Services.Excel;

// Opt-in HTTP checks with real Identity cookies, Razor forms, antiforgery and SQL Server.
// No application connection string, SMTP credentials or external AI calls are used.
static class HttpWorkflowChecks
{
    public static async Task RunAsync(bool withBrowser = false, bool browserOnly = false, bool responsiveOnly = false, bool closuresOnly = false)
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
            var batch = new LoNuoi { MaLo = "HTTP-FLOW", Chuongs = [new Chuong { MaChuong = "HTTP-C1", TenChuong = "HTTP test barn", SucChua = 100 },
                new Chuong { MaChuong = "HTTP-C3", TenChuong = "Second HTTP test barn", SucChua = 100 }] };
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
            if (closuresOnly)
            {
                var closureBatch = new LoNuoi { MaLo = "HTTP-CLOSURE", NgayTao = DateTime.Today.AddDays(-35) };
                db.LoNuois.Add(closureBatch);
                await db.SaveChangesAsync();
                db.PhanCongs.Add(new PhanCong { LoId = closureBatch.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(-5) });
                db.NhatKyNgays.Add(new NhatKyNgay { LoId = closureBatch.LoId, Ngay = DateTime.Today });
                await db.SaveChangesAsync();
                var closurePath = $"/NhatKyNgay/LichSuChotNgay?loId={closureBatch.LoId}&state=overdue";
                var pastDay = DateTime.Today.AddDays(-2);
                var pastHtml = await owner.GetStringAsync(closurePath);
                Check(pastHtml.Contains(pastDay.ToString("dd/MM/yyyy")) &&
                    (await owner.GetStringAsync(closurePath + "&page=2")).Contains(closureBatch.NgayTao.ToString("dd/MM/yyyy")),
                    "closure history includes missing days beyond 30 records");
                Check(await db.NhatKyNgays.CountAsync(n => n.LoId == closureBatch.LoId) == 1, "closure history is read-only");
                using (var result = await Post(manager, closurePath, "/NhatKyNgay/ChotBuThuCong",
                    new { loId = closureBatch.LoId, ngay = pastDay, lyDo = "Verified past checks", confirmed = true, returnUrl = closurePath }))
                    Check(IsRedirect(result), "manager catches up an assigned missing day");
                Check(await db.NhatKyNgays.AnyAsync(n => n.LoId == closureBatch.LoId && n.Ngay == pastDay &&
                    n.ChotLuc != null && n.NguoiChotId == "manager" && n.GhiChu!.Contains("Verified past checks")),
                    "catch-up saves date, actor and reason");
                Check((await owner.GetStringAsync(closurePath.Replace("overdue", "late"))).Contains("Verified past checks"),
                    "catch-up history shows reason");
                using (var result = await Post(owner, closurePath, "/NhatKyNgay/ChotBuThuCong",
                    new { loId = closureBatch.LoId, ngay = pastDay, lyDo = "Duplicate", confirmed = true }))
                    Check(IsRedirect(result), "duplicate catch-up handled");
                Check(await db.NhatKyNgays.CountAsync(n => n.LoId == closureBatch.LoId && n.Ngay == pastDay) == 1,
                    "one journal per batch and day");
                var lockedDay = closureBatch.NgayTao.Date;
                db.KyKhoas.Add(new KyKhoa { LoId = closureBatch.LoId, NguoiKhoaId = "owner",
                    Thang = new DateTime(lockedDay.Year, lockedDay.Month, 1), LyDo = "Closure test" });
                await db.SaveChangesAsync();
                foreach (var invalidDay in new[] { lockedDay, lockedDay.AddDays(-1), DateTime.Today.AddDays(1) })
                {
                    using var rejected = await Post(owner, closurePath, "/NhatKyNgay/ChotBuThuCong",
                        new { loId = closureBatch.LoId, ngay = invalidDay, lyDo = "Should not save", confirmed = true });
                    Check(IsRedirect(rejected) && !await db.NhatKyNgays.AnyAsync(n => n.LoId == closureBatch.LoId && n.Ngay == invalidDay),
                        $"no catch-up for locked or out-of-range date {invalidDay:yyyy-MM-dd}");
                }
                using var denied = await staff.GetAsync(closurePath);
                Check(denied.StatusCode == HttpStatusCode.Forbidden || IsRedirect(denied), "unassigned staff cannot see history");
                Check((await owner.GetStringAsync("/NhatKyNgay")).Contains("LichSuChotNgay"), "journal links to closure history");
                return;
            }
            var handoverLot = new LoNuoi { MaLo = "HTTP-HANDOVER" };
            var feedUrl = $"/KeHoachCam?loId={batch.LoId}";
            var outsideFeedUrl = $"/KeHoachCam?loId={other.LoId}";
            var now = DateTime.Today;
            var week = Math.Min(4, (now.Day - 1) / 7 + 1);
            var proposalId = Guid.NewGuid();
            using (var denied = await staff.GetAsync(outsideFeedUrl))
                Check(Denied(denied), "staff cannot view another batch feed plan");
            using (var quota = await Post(owner, feedUrl, "/BaoCao/SetMonthlyFeedQuota",
                new { batch.LoId, quotaKg = 100m, returnToPlan = true }))
                Check(IsRedirect(quota), "owner sets the monthly feed quota");
            using (var proposal = await Post(staff, feedUrl, "/KeHoachCam/Propose",
                new { batch.LoId, requestId = proposalId, tuan = week, soKg = 60m, lyDo = "Changed stock" }))
                Check(IsRedirect(proposal), "staff proposes weekly feed for an assigned batch");
            Check(!await db.KeHoachCams.Where(k => k.LoId == batch.LoId).SelectMany(k => k.CacTuan).AnyAsync(),
                "pending proposal leaves the allocation unchanged");
            var otherWeek = week == 1 ? 2 : 1;
            var planId = await db.KeHoachCams.Where(k => k.LoId == batch.LoId).Select(k => k.KeHoachId).SingleAsync();
            db.Set<KeHoachCamTuan>().Add(new KeHoachCamTuan { KeHoachId = planId, TuanSo = otherWeek, SoKg = 30m });
            await db.SaveChangesAsync();
            using (var denied = await Post(staff, feedUrl, "/KeHoachCam/Review", new { id = proposalId, approve = true, soKg = 60m }))
                Check(Denied(denied), "staff cannot approve their feed proposal");
            using (var overLimit = await Post(manager, feedUrl, "/KeHoachCam/Review", new { id = proposalId, approve = true, soKg = 81m }))
                Check(IsRedirect(overLimit) && await db.DeXuatCamTuans.AsNoTracking().AnyAsync(p => p.Id == proposalId && p.XetLuc == null),
                    "approval above the monthly limit including other weeks does not close the proposal");
            using (var missing = await Post(manager, feedUrl, "/KeHoachCam/Review", new { id = proposalId, approve = true }))
                Check(missing.StatusCode == HttpStatusCode.BadRequest, "missing approved amount does not become a zero allocation");
            using (var approved = await Post(manager, feedUrl, "/KeHoachCam/Review", new { id = proposalId, approve = true, soKg = 55m }))
                Check(IsRedirect(approved) && await db.DeXuatCamTuans.AsNoTracking().AnyAsync(p =>
                    p.Id == proposalId && p.DaDuyet == true && p.SoKg == 60m && p.SoKgDuyet == 55m),
                    "manager approves the staff proposal");
            Check(await db.KeHoachCams.Where(k => k.LoId == batch.LoId).SelectMany(k => k.CacTuan)
                .AnyAsync(w => w.TuanSo == week && w.SoKg == 55m), "approved proposal updates the selected week");
            var zeroProposalId = Guid.NewGuid();
            using (var proposed = await Post(staff, feedUrl, "/KeHoachCam/Propose",
                new { batch.LoId, requestId = zeroProposalId, tuan = week, soKg = 0m, lyDo = "Zero allocation" }))
                Check(IsRedirect(proposed), "staff can propose an explicit zero allocation");
            using (var approved = await Post(manager, feedUrl, "/KeHoachCam/Review", new { id = zeroProposalId, approve = true, soKg = 0m }))
                Check(IsRedirect(approved) && await db.DeXuatCamTuans.AsNoTracking().AnyAsync(p =>
                    p.Id == zeroProposalId && p.DaDuyet == true && p.SoKgDuyet == 0m), "manager can approve an explicit zero allocation");
            var savedWeeks = await db.Set<KeHoachCamTuan>().AsNoTracking().Where(w => w.KeHoachId == planId)
                .ToDictionaryAsync(w => w.TuanSo, w => w.SoKg);
            Check(savedWeeks.Count == 2 && savedWeeks.GetValueOrDefault(week, -1) == 0m && savedWeeks.GetValueOrDefault(otherWeek, -1) == 30m,
                "review changes only the selected week and keeps unallocated weeks absent");
            var quotaService = new FeedQuotaService(db);
            var planAfterReview = await quotaService.GetMonthlyQuotaAsync(batch.LoId, now.Year, now.Month);
            var monthStart = new DateTime(now.Year, now.Month, 1);
            var absentWeek = Enumerable.Range(1, 4).First(w => !savedWeeks.ContainsKey(w));
            var zeroCommand = quotaService.ComputeDailyCommand(planAfterReview, now, 100, 20m);
            var absentCommand = quotaService.ComputeDailyCommand(planAfterReview, monthStart.AddDays(7 * (absentWeek - 1)), 100, 20m);
            var positiveCommand = quotaService.ComputeDailyCommand(planAfterReview, monthStart.AddDays(7 * (otherWeek - 1)), 100, 20m);
            Check(zeroCommand == (0m, true, week, 0m) && absentCommand == (20m, false, absentWeek, 0m) &&
                  positiveCommand.IsFromWeeklyPlan && positiveCommand.DailyCommandKg > 0 && positiveCommand.WeekBudgetKg == 30m,
                "daily commands distinguish zero, unallocated and positive weeks");
            var replacement = new ApplicationUser { UserName = "replacement-manager", HoTen = "Replacement manager" };
            IdentityOk(await users.CreateAsync(replacement));
            IdentityOk(await users.AddToRoleAsync(replacement, AppRoles.QuanLy));
            db.LoNuois.Add(handoverLot);
            var oldAssignment = new PhanCong { LoNuoi = handoverLot, NguoiDungId = "manager", TuLuc = DateTime.Now.AddDays(-1) };
            var handoverJournal = new NhatKyNgay { LoNuoi = handoverLot, Ngay = DateTime.Today };
            db.PhanCongs.Add(oldAssignment);
            db.NhatKyNgays.Add(handoverJournal);
            await db.SaveChangesAsync();
            using var replacementManager = Client(baseUri);
            using (var result = await Post(replacementManager, "/Identity/Account/Login", "/Identity/Account/Login", new { Input = "unused" },
                new() { ["Input.Email"] = replacement.Email!, ["Input.Password"] = password }))
                Check(IsRedirect(result), "replacement manager logs in before handover permission checks");
            using (var result = await Post(manager, "/NhatKyNgay", "/NhatKyNgay/XacNhanKiemTra",
                new { nhatKyId = handoverJournal.NhatKyId, loaiKiemTra = "CHET" }))
                Check(IsRedirect(result), "currently assigned manager can update the daily journal before handover");
            using (var denied = await Post(admin, "/PhanCong", "/PhanCong/Handover",
                new { oldPhanCongId = oldAssignment.PhanCongId, newNguoiDungId = replacement.Id }))
                Check(Denied(denied), "admin cannot hand over an assignment");
            using (var denied = await Post(staff, "/PhanCong", "/PhanCong/Handover",
                new { oldPhanCongId = oldAssignment.PhanCongId, newNguoiDungId = replacement.Id }))
                Check(Denied(denied), "staff cannot hand over an assignment");
            using (var page = await owner.GetAsync("/PhanCong"))
                Check(page.IsSuccessStatusCode && (await page.Content.ReadAsStringAsync()).Contains("action=\"/PhanCong/Handover\""),
                    "handover form targets the registered action");
            using (var result = await Post(owner, "/PhanCong", "/PhanCong/Handover",
                new { oldPhanCongId = oldAssignment.PhanCongId, newNguoiDungId = replacement.Id }))
                Check(IsRedirect(result), "owner submits the handover form");
            var closedAssignment = await db.PhanCongs.AsNoTracking().SingleAsync(p => p.PhanCongId == oldAssignment.PhanCongId);
            var newAssignment = await db.PhanCongs.AsNoTracking()
                .SingleAsync(p => p.LoId == handoverLot.LoId && p.NguoiDungId == replacement.Id);
            Check(closedAssignment.DenLuc == newAssignment.TuLuc && newAssignment.DenLuc == null,
                "handover ends and starts assignments at the same instant");
            using (var denied = await Post(manager, "/NhatKyNgay", "/NhatKyNgay/XacNhanKiemTra",
                new { nhatKyId = handoverJournal.NhatKyId, loaiKiemTra = "QUANSAT" }))
                Check(Denied(denied), "previous manager cannot update the journal after handover");
            using (var result = await Post(replacementManager, "/NhatKyNgay", "/NhatKyNgay/XacNhanKiemTra",
                new { nhatKyId = handoverJournal.NhatKyId, loaiKiemTra = "QUANSAT" }))
                Check(IsRedirect(result), "replacement manager can update the journal after handover");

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
                var nextLink = Regex.Match(html, "<a[^>]*href=\"([^\"]+)\"[^>]*>(?:Trang sau|Sau →)</a>");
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
            using (var result = await staff.GetAsync($"/TroLyAI/History?scope=MOT_LO&loId={other.LoId}"))
                Check(Denied(result), "AI history denies a batch outside staff assignment");
            using (var result = await admin.GetAsync("/TroLyAI/History?scope=CHUNG"))
                Check(Denied(result), "admin cannot read private conversation history");
            using (var result = await owner.PostAsync("/TroLyAI/ClearHistory?scope=CHUNG", null))
                Check(result.StatusCode == HttpStatusCode.BadRequest, "clearing history requires an antiforgery token");
            using (var result = await staff.GetAsync("/Admin/FirstTimeSetup"))
                Check(result.StatusCode == HttpStatusCode.NotFound, "web bootstrap page has been removed");
            using (var result = await staff.GetAsync("/Admin/Activity?kind=ai")) Check(Denied(result), "staff cannot access AI usage");
            using (var result = await staff.GetAsync("/Admin/Activity")) Check(Denied(result), "staff cannot access login audit");
            Check(await db.LoginAuditEvents.AnyAsync(e => e.UserId == "owner" && e.Result == "SUCCESS")
                && await db.LoginAuditEvents.AnyAsync(e => e.Result == "FAILED"),
                "login audit records successful and failed attempts");
            using (var result = await admin.GetAsync("/Admin/Activity?userId=owner&result=success"))
                Check(result.IsSuccessStatusCode && (await result.Content.ReadAsStringAsync()).Contains("Nhật ký đăng nhập"),
                    "admin login audit renders with account and success filters");
            db.LoginAuditEvents.Add(new LoginAuditEvent
            {
                UserId = "owner", OccurredUtc = DateTime.UtcNow, Result = "TWO_FACTOR", Device = "Two-factor fixture"
            });
            await db.SaveChangesAsync();
            using (var pendingLogins = await admin.GetAsync("/Admin/Activity?userId=owner&result=pending"))
                Check(pendingLogins.IsSuccessStatusCode && (await pendingLogins.Content.ReadAsStringAsync()).Contains("Two-factor fixture"),
                    "two-factor outcomes are visible in the pending login filter");
            using (var failedLogins = await admin.GetAsync("/Admin/Activity?userId=owner&result=failed"))
                Check(failedLogins.IsSuccessStatusCode && !(await failedLogins.Content.ReadAsStringAsync()).Contains("Two-factor fixture"),
                    "the failed login filter excludes pending two-factor outcomes");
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
            foreach (var path in new[] { "/KiemDem/Create", $"/KiemDem/Create?loId={batch.LoId}" })
            {
                using var result = await admin.GetAsync(path);
                Check(Denied(result), "admin cannot open count form: " + path);
            }
            await CheckAdminMaintenanceAsync(db, admin, owner, staff, password);
            foreach (var route in new[] { "/PhieuNghiepVu/CreateMoLo", "/PhieuNghiepVu/CreateChamSoc", "/PhieuNghiepVu/CreateCanMau", "/PhieuNghiepVu/CreateXuatBan", "/KiemDem/Create" })
            {
                using var result = await manager.GetAsync(route + "?loId=" + other.LoId);
                Check(Denied(result), "form cannot disclose an unassigned batch: " + route);
            }
            using (var result = await owner.PostAsync("/LoNuoi/ProposeLifecycle", new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = batch.LoId.ToString() })))
                Check(result.StatusCode == HttpStatusCode.BadRequest, "POST without antiforgery is rejected");
            using (var result = await Post(staff, "/KiemDem/Create", "/KiemDem/Create", new { LoId = other.LoId, MaPhieu = "HTTP-OUTSIDE", SoThucTe = 1, PhuongPhap = "test", PhatSinhLuc = DateTime.Today, RequestKey = Guid.NewGuid() }))
                Check(Denied(result), "staff cannot write outside assigned batch");

            var readSchedule = new PhanCong { LoId = other.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(2) };
            db.PhanCongs.Add(readSchedule);
            await db.SaveChangesAsync();
            using (var result = await manager.GetAsync($"/LoNuoi/Details/{other.LoId}"))
                Check(Denied(result), "manager cannot read a batch before assignment starts");
            using (var result = await manager.GetAsync("/LoNuoi"))
                Check(result.IsSuccessStatusCode && !(await result.Content.ReadAsStringAsync()).Contains(other.MaLo),
                    "manager batch list excludes future assignments");
            readSchedule.TuLuc = DateTime.Today.AddDays(-2);
            readSchedule.DenLuc = DateTime.Today.AddDays(-1);
            await db.SaveChangesAsync();
            using (var result = await manager.GetAsync($"/LoNuoi/Details/{other.LoId}"))
                Check(result.IsSuccessStatusCode && (await result.Content.ReadAsStringAsync()).Contains(other.MaLo),
                    "manager can read batch history after assignment ends");
            db.PhanCongs.Remove(readSchedule);
            await db.SaveChangesAsync();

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

            await CheckBarnCapacityAsync(owner, db);

            var openingAt = DateTime.Today.AddDays(-10).AddHours(8);
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateMoLo", "/PhieuNghiepVu/CreateMoLo", new { LoId = batch.LoId, MaPhieu = "HTTP-OPEN", SoLuongHeo = 100, TongKhoiLuongKg = 2000, PhatSinhLuc = openingAt, RequestKey = Guid.NewGuid(), XacNhanNgay = true }))
                Check(IsRedirect(result), "opening form accepted");
            var opening = await TicketState(db, "HTTP-OPEN", TrangThaiPhieuConstants.ChinhThuc);
            using (var quickFeed = await staff.GetAsync("/PhieuNghiepVu/QuickFeed"))
                Check(quickFeed.IsSuccessStatusCode && WebUtility.HtmlDecode(await quickFeed.Content.ReadAsStringAsync())
                    .Contains("Tuần đã chốt 0 kg cám", StringComparison.Ordinal), "QuickFeed explains why an explicit zero week has no feed suggestion");
            using (var result = await Post(owner, "/BaoCao", "/BaoCao/SetMonthlyFeedQuota",
                new { loId = batch.LoId, quotaKg = 1000 }))
                Check(IsRedirect(result), "owner submits the monthly feed quota");
            using (var result = await Post(manager, "/BaoCao", "/BaoCao/SetWeeklyFeedAllocations",
                new { loId = batch.LoId, week1Kg = 100, week2Kg = 200, week3Kg = 0, week4Kg = 300 }))
                Check(IsRedirect(result), "assigned manager submits weekly feed allocations");
            var feedPlan = await db.KeHoachCams.AsNoTracking().Include(k => k.CacTuan).SingleAsync(k => k.LoId == batch.LoId);
            Check(feedPlan.QuotaKg == 1000 && feedPlan.NguoiCapNhatId == "owner" && feedPlan.NguoiPhanChiaId == "manager" &&
                feedPlan.CacTuan.OrderBy(t => t.TuanSo).Select(t => t.SoKg).SequenceEqual([100m, 200m, 0m, 300m]),
                "feed quota forms preserve weekly rows and authenticated account IDs");
            using (var result = await staff.GetAsync($"/PhieuNghiepVu?loId={batch.LoId}&loaiPhieu=MO_LO"))
                Check(result.IsSuccessStatusCode && !(await result.Content.ReadAsStringAsync()).Contains(opening.MaPhieu),
                    "staff ticket list excludes opening tickets even with a type filter");
            using (var detail = await owner.GetAsync("/PhieuNghiepVu/Details/" + opening.PhieuId))
                Check(WebUtility.HtmlDecode(await detail.Content.ReadAsStringAsync()).Contains("(10 ngày tuổi)", StringComparison.Ordinal), "ticket detail age uses opening date, not dossier creation");
            await Stock(db, batch.LoId, 100);
            var allocationBarns = batch.Chuongs.OrderBy(c => c.MaChuong).ToArray();
            var allocationRoute = $"/Chuong/PhanDan?loId={batch.LoId}";
            var firstBarnRoute = $"/Chuong/Details/{allocationBarns[0].ChuongId}";
            var secondBarnRoute = $"/Chuong/Details/{allocationBarns[1].ChuongId}";
            Check((await owner.GetStringAsync(firstBarnRoute)).Contains("Cần xác nhận phân đàn"),
                "unconfirmed multi-barn stock is not displayed as physical barn stock");
            var allocationRevision = await db.SoPhatSinhs.Where(s => s.PhieuCanCuId == opening.PhieuId).MaxAsync(s => s.ButToanId);
            var allocationFields = new Dictionary<string, string>
            {
                ["Chuongs[0].ChuongId"] = allocationBarns[0].ChuongId.ToString(CultureInfo.InvariantCulture),
                ["Chuongs[1].ChuongId"] = allocationBarns[1].ChuongId.ToString(CultureInfo.InvariantCulture),
                ["Chuongs[0].SoCon"] = "60",
                ["Chuongs[1].SoCon"] = "41"
            };
            using (var response = await Post(owner, allocationRoute, "/Chuong/PhanDan",
                new { batch.LoId, ButToanTonId = allocationRevision }, allocationFields))
                Check(response.StatusCode == HttpStatusCode.OK &&
                      WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).Contains("phải bằng tồn đàn"),
                    "allocation rejects a total that differs from the ledger");
            allocationFields["Chuongs[1].SoCon"] = "40";
            using (var response = await Post(owner, allocationRoute, "/Chuong/PhanDan",
                new { batch.LoId, ButToanTonId = allocationRevision }, allocationFields))
                Check(IsRedirect(response), "owner saves actual barn counts of 60 and 40");
            Check((await owner.GetStringAsync(firstBarnRoute)).Contains("60 / 100 con") &&
                  (await owner.GetStringAsync(secondBarnRoute)).Contains("40 / 100 con"),
                "barn details show 60/100 and 40/100 for the same batch");
            var barnIndex = await owner.GetStringAsync("/Chuong");
            Check(Regex.IsMatch(barnIndex, @"60\s*<span[^>]*>/ 100 con") &&
                  Regex.IsMatch(barnIndex, @"40\s*<span[^>]*>/ 100 con"),
                "barn list shows both physical counts separately");
            foreach (var client in new[] { owner, manager })
            {
                using var result = await client.GetAsync($"/LoNuoi/Settlement/{batch.LoId}");
                Check(result.IsSuccessStatusCode, "owner and assigned manager can view batch settlement");
            }
            using (var result = await manager.GetAsync($"/LoNuoi/Settlement/{other.LoId}"))
                Check(Denied(result), "manager cannot view settlement outside assigned scope");
            using (var result = await staff.GetAsync($"/LoNuoi/Settlement/{batch.LoId}"))
                Check(Denied(result), "staff cannot view settlement for an assigned batch");
            using (var result = await staff.GetAsync($"/LoNuoi/Details/{batch.LoId}"))
                Check(result.IsSuccessStatusCode && !(await result.Content.ReadAsStringAsync()).Contains("/LoNuoi/Settlement/"),
                    "staff can view batch details without a settlement link");
            var careData = new { LoId = batch.LoId, MaPhieu = "HTTP-CARE", SoConChet = 2, PhatSinhLuc = openingAt.AddDays(1), RequestKey = Guid.NewGuid(), BieuHienQuanSat = "Test observation", NguyenNhanChet = "Test mortality observation" };
            using (var result = await Post(staff, "/PhieuNghiepVu/CreateChamSoc?loId=" + batch.LoId, "/PhieuNghiepVu/CreateChamSoc",
                careData, extra: new Dictionary<string, string> { ["submitAction"] = "draft" }))
                Check(IsRedirect(result), "staff saves a draft care ticket");
            var care = await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.Nhap);
            var careUrl = $"/PhieuNghiepVu/Details/{care.PhieuId}";
            var uploadUrl = $"/PhieuNghiepVu/UploadAttachment/{care.PhieuId}";
            using (var invalid = new MultipartFormDataContent())
            {
                invalid.Add(new ByteArrayContent("<html>wrong format</html>"u8.ToArray()), "file", "wrong.png");
                using var result = await Post(staff, careUrl, uploadUrl, new { }, upload: invalid);
                Check(IsRedirect(result) && !await db.TepDinhKems.AnyAsync(t => t.PhieuId == care.PhieuId),
                    "invalid file content is rejected before persistence");
            }
            using (var oversized = new MultipartFormDataContent())
            {
                oversized.Add(new ByteArrayContent(new byte[10 * 1024 * 1024 + 1]), "file", "oversized.png");
                using var result = await Post(staff, careUrl, uploadUrl, new { }, upload: oversized);
                Check(IsRedirect(result) && !await db.TepDinhKems.AnyAsync(t => t.PhieuId == care.PhieuId),
                    "attachments larger than 10 MiB are rejected");
            }
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(png), "file", "chung-tu.png");
                using var result = await Post(staff, careUrl, uploadUrl, new { }, upload: upload);
                Check(IsRedirect(result), "staff uploads a document to their own draft");
            }
            var attachmentId = await db.TepDinhKems.Where(t => t.PhieuId == care.PhieuId).Select(t => t.TepId).SingleAsync();
            using (var detail = await manager.GetAsync(careUrl))
            {
                var html = await detail.Content.ReadAsStringAsync();
                Check(detail.IsSuccessStatusCode && html.Contains("chung-tu.png") &&
                    Regex.IsMatch(html, @"0[.,]1 KB"), "ticket details show size derived from SQL file contents");
            }
            var attachmentUrl = $"/PhieuNghiepVu/ReadAttachment/{care.PhieuId}?tepId={attachmentId}";
            using (var result = await manager.GetAsync(attachmentUrl))
                Check(result.IsSuccessStatusCode && result.Content.Headers.ContentType?.MediaType == "image/png" &&
                    result.Content.Headers.ContentDisposition?.DispositionType == "inline" &&
                    (await result.Content.ReadAsByteArrayAsync()).SequenceEqual(png),
                    "assigned manager can preview the original image bytes");
            using (var result = await owner.GetAsync(attachmentUrl + "&download=true"))
                Check(result.IsSuccessStatusCode && result.Content.Headers.ContentDisposition?.DispositionType == "attachment",
                    "owner can download the attachment");
            using (var result = await staff.GetAsync(attachmentUrl))
                Check(Denied(result), "staff cannot preview a private attachment");
            using (var result = await admin.GetAsync(attachmentUrl))
                Check(Denied(result), "admin cannot preview a livestock attachment");
            using (var result = await anonymous.GetAsync(attachmentUrl))
                Check(IsRedirect(result) && result.Headers.Location?.OriginalString.Contains("/Identity/Account/Login") == true,
                    "anonymous requests must sign in before opening private attachments");
            using (var result = await owner.GetAsync($"/PhieuNghiepVu/ReadAttachment/{opening.PhieuId}?tepId={attachmentId}"))
                Check(result.StatusCode == HttpStatusCode.NotFound, "file identifier must match the ticket");
            using (var result = await Post(staff, careUrl, $"/PhieuNghiepVu/DeleteAttachment/{care.PhieuId}", new { tepId = attachmentId }))
                Check(Denied(result), "staff cannot delete the attachment");
            using (var result = await Post(staff, careUrl, "/PhieuNghiepVu/SendForApproval", new { id = care.PhieuId }))
                Check(IsRedirect(result), "staff sends care ticket after attaching the document");
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChoXacNhan);
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(png), "file", "late.png");
                using var result = await Post(staff, careUrl, uploadUrl, new { }, upload: upload);
                Check(Denied(result), "staff cannot upload after the ticket has been submitted");
            }
            using (var result = await Post(manager, careUrl, $"/PhieuNghiepVu/DeleteAttachment/{care.PhieuId}", new { tepId = attachmentId }))
                Check(IsRedirect(result) && !await db.TepDinhKems.AnyAsync(t => t.TepId == attachmentId),
                    "assigned manager deletes the attachment");
            using (var result = await manager.GetAsync(attachmentUrl))
                Check(result.StatusCode == HttpStatusCode.NotFound, "deleted file is unavailable");
            var externalTicket = await db.PhieuNghiepVus.AsNoTracking().SingleAsync(p => p.MaPhieu == "ML-HTTP-EXCEL-NEW");
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(png), "file", "outside-assignment.png");
                using var result = await Post(owner, $"/PhieuNghiepVu/Details/{externalTicket.PhieuId}",
                    $"/PhieuNghiepVu/UploadAttachment/{externalTicket.PhieuId}", new { }, upload: upload);
                Check(IsRedirect(result), "owner attaches evidence to a ticket outside the manager's scope");
            }
            var externalFile = await db.TepDinhKems.Where(t => t.PhieuId == externalTicket.PhieuId).Select(t => t.TepId).SingleAsync();
            using (var result = await manager.GetAsync($"/PhieuNghiepVu/ReadAttachment/{externalTicket.PhieuId}?tepId={externalFile}"))
                Check(Denied(result), "manager cannot read an attachment outside the assigned scope");
            using (var result = await Post(manager, careUrl,
                $"/PhieuNghiepVu/DeleteAttachment/{externalTicket.PhieuId}", new { tepId = externalFile }))
                Check(Denied(result), "manager cannot delete an attachment outside the assigned scope");
            await Stock(db, batch.LoId, 100);
            var lateEntryRecordedAfter = DateTime.Now.AddSeconds(-1);
            var mortalityDetails = $"/PhieuNghiepVu/Details/{care.PhieuId}";
            var returnMortality = new { id = care.PhieuId, lyDo = "Please verify mortality count" };
            using (var result = await Post(manager, mortalityDetails, "/PhieuNghiepVu/Reject", returnMortality))
                Check(Denied(result), "manager cannot return a mortality ticket");
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChoXacNhan);
            using (var result = await Post(owner, mortalityDetails, "/PhieuNghiepVu/Reject", returnMortality))
                Check(IsRedirect(result), "owner returns the mortality ticket");
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.TraLai);
            using (var result = await Post(staff, $"/PhieuNghiepVu/Edit/{care.PhieuId}", "/PhieuNghiepVu/EditChamSoc", new { PhieuId = care.PhieuId, careData.LoId, careData.MaPhieu, careData.SoConChet, careData.PhatSinhLuc, careData.RequestKey, careData.BieuHienQuanSat, careData.NguyenNhanChet, submitAction = "send" })) Check(IsRedirect(result), "staff edits returned ticket and resubmits");
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChoXacNhan);
            using (var result = await Post(manager, careUrl, "/PhieuNghiepVu/Approve", new { id = care.PhieuId }))
                Check(Denied(result), "manager cannot approve a mortality ticket");
            Check(!await db.SoPhatSinhs.AnyAsync(s => s.PhieuCanCuId == care.PhieuId),
                "mortality does not post before owner approval");
            var countAt = openingAt.AddDays(4);
            var countPreviewUrl = $"/KiemDem/Preview?loId={batch.LoId}&phatSinhLuc={countAt:yyyy-MM-ddTHH:mm:ss}";
            var comparison = await staff.GetFromJsonAsync<KiemDemDoiChieu>(countPreviewUrl);
            Check(comparison?.TonSo == 100 && comparison.HaoHutChoDuyet == 2 && comparison.TonDuKien == 98 &&
                comparison.PhieuHaoHut.Single().PhieuId == care.PhieuId,
                "count preview explains two pending deaths without deducting them from the ledger");
            using (var outside = await staff.GetAsync($"/KiemDem/Preview?loId={other.LoId}&phatSinhLuc={countAt:yyyy-MM-ddTHH:mm:ss}"))
                Check(Denied(outside), "count preview denies unassigned batches");
            using (var response = await Post(staff, $"/KiemDem/Create?loId={batch.LoId}", "/KiemDem/Create",
                new { batch.LoId, MaPhieu = "HTTP-COUNT-PENDING", SoThucTe = 97, PhatSinhLuc = countAt,
                    PhuongPhap = "Count all pens", RequestKey = Guid.NewGuid() }))
                Check(IsRedirect(response), "staff submits a count with one remaining discrepancy");
            var countPending = await TicketState(db, "HTTP-COUNT-PENDING", TrangThaiPhieuConstants.ChoXacNhan);
            var countPendingDetails = $"/PhieuNghiepVu/Details/{countPending.PhieuId}";
            var pendingCountHtml = WebUtility.HtmlDecode(await manager.GetStringAsync(countPendingDetails));
            Check(pendingCountHtml.Contains("thiếu 1 con") && pendingCountHtml.Contains("HTTP-CARE (2 con)"),
                "count detail flags the unexplained head and links the existing mortality ticket");
            await Approve(owner, care.PhieuId);
            await Approve(owner, care.PhieuId);
            await TicketState(db, "HTTP-CARE", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 98);
            comparison = await staff.GetFromJsonAsync<KiemDemDoiChieu>(countPreviewUrl);
            Check(comparison?.TonSo == 98 && comparison.HaoHutChoDuyet == 0 && comparison.TonDuKien == 98,
                "approved mortality is counted in the ledger once and removed from the preview's pending total");
            Check(WebUtility.HtmlDecode(await manager.GetStringAsync(countPendingDetails)).Contains("HTTP-CARE (2 con)"),
                "submitted count retains its related ticket after mortality approval");
            using (var response = await Post(staff, countPendingDetails, "/PhieuNghiepVu/Cancel",
                new { id = countPending.PhieuId, lyDo = "The discrepancy example is superseded by the next count." }))
                Check(IsRedirect(response), "staff cancels the superseded count before recounting");
            await TicketState(db, "HTTP-COUNT-PENDING", TrangThaiPhieuConstants.Huy);
            Check((await owner.GetStringAsync(firstBarnRoute)).Contains("Cần xác nhận phân đàn"),
                "a posted mortality invalidates the previous barn allocation");
            var lateMovement = await db.SoPhatSinhs.AsNoTracking().Include(s => (s as ButToanGoc)!.ChiTiet).SingleAsync(s => s.PhieuCanCuId == care.PhieuId);
            Check(lateMovement.ChiTietNguon!.PhatSinhLuc.Date == careData.PhatSinhLuc.Date && lateMovement.GhiSoLuc >= lateEntryRecordedAfter,
                "late-entered ticket keeps its effective date and records the later posting time");
            using (var result = await Post(manager, "/PhieuNghiepVu/CreateCanMau?loId=" + batch.LoId, "/PhieuNghiepVu/CreateCanMau", new { LoId = batch.LoId, MaPhieu = "HTTP-WEIGH", SoConCanMau = 10, TongKhoiLuongMauKg = 300, PhatSinhLuc = openingAt.AddDays(3), PhuongPhap = "Sample", RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check(IsRedirect(result), "manager sends weighing ticket");
            var weighing = await TicketState(db, "HTTP-WEIGH", TrangThaiPhieuConstants.ChoXacNhan);
            await Approve(manager, weighing.PhieuId);
            await TicketState(db, "HTTP-WEIGH", TrangThaiPhieuConstants.ChoXacNhan);
            Check(true, "manager cannot self-approve even with direct-confirm form value");
            await Approve(owner, weighing.PhieuId);
            await TicketState(db, "HTTP-WEIGH", TrangThaiPhieuConstants.ChinhThuc);
            using (var result = await Post(manager, $"/PhieuNghiepVu/CreateDieuChinh?phieuGocId={care.PhieuId}", "/PhieuNghiepVu/CreateDieuChinh", new { PhieuGocId = care.PhieuId, MaPhieu = "HTTP-CORRECT", PhatSinhLuc = careData.PhatSinhLuc, SoConMoi = 3, LyDoDieuChinh = "Initial mortality correction", RequestKey = Guid.NewGuid() }))
                Check(IsRedirect(result), "manager submits correction");
            var correction = await TicketState(db, "HTTP-CORRECT", TrangThaiPhieuConstants.ChoXacNhan);
            using (var result = await Post(owner, $"/PhieuNghiepVu/Details/{correction.PhieuId}", "/PhieuNghiepVu/Reject", new { id = correction.PhieuId, lyDo = "Verify the corrected count" }))
                Check(IsRedirect(result), "owner returns correction");
            var returned = await TicketState(db, "HTTP-CORRECT", TrangThaiPhieuConstants.TraLai);
            var editUrl = $"/PhieuNghiepVu/Edit/{returned.PhieuId}";
            using (var editForm = await manager.GetAsync(editUrl))
                Check(editForm.IsSuccessStatusCode && WebUtility.HtmlDecode(await editForm.Content.ReadAsStringAsync()).Contains("Lưu và gửi lại"),
                    "manager can reopen their returned correction");
            var revision = new
            {
                PhieuDieuChinhId = returned.PhieuId, PhieuGocId = care.PhieuId,
                RowVersionBase64 = Convert.ToBase64String(returned.RowVersion!),
                MaPhieu = returned.MaPhieu, PhatSinhLuc = careData.PhatSinhLuc, SoConMoi = 1,
                LyDoDieuChinh = "Verified mortality was one pig", XacNhanNgay = true
            };
            using (var result = await Post(manager, editUrl, "/PhieuNghiepVu/CreateDieuChinh", revision))
                Check(IsRedirect(result), "manager resubmits correction");
            var resubmitted = await TicketState(db, "HTTP-CORRECT", TrangThaiPhieuConstants.ChoXacNhan);
            Check(resubmitted.PhieuId == returned.PhieuId && resubmitted.RequestKey == returned.RequestKey &&
                await db.ChiTietGhiNhans.AnyAsync(d => d.PhieuId == resubmitted.PhieuId && d.SoCon == 1),
                "resubmission updates the same correction and its replacement details");
            await Stock(db, batch.LoId, 98);
            await Approve(owner, resubmitted.PhieuId, Convert.ToBase64String(resubmitted.RowVersion!));
            await TicketState(db, "HTTP-CORRECT", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 99);
            Check(await db.ChiTietGhiNhans.AsNoTracking().AnyAsync(d => d.PhieuId == care.PhieuId && d.SoCon == 2), "correction preserves original detail");

            async Task CheckSettlementAfterCorrection()
            {
                using var result = await owner.GetAsync($"/LoNuoi/Settlement/{batch.LoId}");
                var html = WebUtility.HtmlDecode(await result.Content.ReadAsStringAsync());
                Check(result.IsSuccessStatusCode && html.Contains("Chết: 1 / 100 con"),
                    "settlement counts only the replacement mortality after a ledger reversal");
            }
            await CheckSettlementAfterCorrection();

            // Exercise a ledger reversal even if the source ticket still has its old status.
            var originalCare = db.PhieuNghiepVus.Where(p => p.PhieuId == care.PhieuId);
            await originalCare.ExecuteUpdateAsync(s => s.SetProperty(p => p.TrangThai, TrangThaiPhieuConstants.ChinhThuc));
            try
            {
                await CheckSettlementAfterCorrection();
            }
            finally
            {
                await originalCare.ExecuteUpdateAsync(s => s.SetProperty(p => p.TrangThai, TrangThaiPhieuConstants.Huy));
            }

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
                "/PhieuNghiepVu/CreateChamSoc", new { LoId = batch.LoId, MaPhieu = "HTTP-OWNER-EMPTY-CARE",
                    PhatSinhLuc = openingAt.AddDays(2), SoKgCam = 200m, BieuHienQuanSat = "Unexpected field",
                    DaKiemTraKhongChet = true, RequestKey = Guid.NewGuid(), XacNhanNgay = true, submitAction = "confirm" }))
                Check(result.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await result.Content.ReadAsStringAsync()).Contains("hạn mức cám tháng"),
                    "owner care requires monthly feed quota or mortality even when hidden fields are submitted");
            Check(!await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "HTTP-OWNER-EMPTY-CARE"),
                "empty owner care post is not persisted");
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateChamSoc?loId=" + batch.LoId,
                "/PhieuNghiepVu/CreateChamSoc", new { LoId = batch.LoId, MaPhieu = "HTTP-OWNER-CONFIRM-CARE",
                    PhatSinhLuc = openingAt.AddDays(2), HanMucCamThangKg = 1200m,
                    RequestKey = Guid.NewGuid(), XacNhanNgay = true, submitAction = "confirm" }))
                Check(IsRedirect(result), "owner directly confirms care ticket with monthly feed quota");
            await TicketState(db, "HTTP-OWNER-CONFIRM-CARE", TrangThaiPhieuConstants.ChinhThuc);
            using (var qfOwner = await owner.GetAsync("/PhieuNghiepVu/QuickFeed"))
                Check(qfOwner.StatusCode == HttpStatusCode.OK, "owner opens QuickFeed monthly allocation screen");
            using (var qfManager = await manager.GetAsync("/PhieuNghiepVu/QuickFeed"))
                Check(qfManager.StatusCode == HttpStatusCode.OK, "manager opens QuickFeed weekly allocation screen");
            using (var qfStaff = await staff.GetAsync("/PhieuNghiepVu/QuickFeed"))
                Check(qfStaff.StatusCode == HttpStatusCode.OK, "staff opens QuickFeed daily allocation screen");
            using (var result = await Post(manager, "/PhieuNghiepVu/CreateChamSoc?loId=" + batch.LoId,
                "/PhieuNghiepVu/CreateChamSoc", new { LoId = batch.LoId, MaPhieu = "HTTP-MGR-WEEKLY-CARE",
                    PhatSinhLuc = openingAt.AddDays(2), SoKgCamTuan = 180m,
                    RequestKey = Guid.NewGuid(), submitAction = "send" }))
                Check(IsRedirect(result), "manager submits weekly feed care ticket for owner approval");
            var mgrWeeklyTicket = await TicketState(db, "HTTP-MGR-WEEKLY-CARE", TrangThaiPhieuConstants.ChoXacNhan);
            await Approve(owner, mgrWeeklyTicket.PhieuId);
            await TicketState(db, "HTTP-MGR-WEEKLY-CARE", TrangThaiPhieuConstants.ChinhThuc);
            var approvedWeekNum = Math.Clamp((openingAt.AddDays(2).Day - 1) / 7 + 1, 1, 4);
            var approvedMonth = new DateTime(openingAt.AddDays(2).Year, openingAt.AddDays(2).Month, 1);
            var syncedWeekKg = await db.KeHoachCams.AsNoTracking()
                .Where(k => k.LoId == batch.LoId && k.Thang == approvedMonth)
                .SelectMany(k => k.CacTuan)
                .Where(t => t.TuanSo == approvedWeekNum)
                .Select(t => t.SoKg)
                .SingleOrDefaultAsync();
            Check(syncedWeekKg == 180m, $"approving manager weekly care ticket updates KeHoachCam week {approvedWeekNum} to 180 kg (got {syncedWeekKg})");
            using (var result = await Post(staff, "/PhieuNghiepVu/CreateChamSoc?loId=" + batch.LoId,
                "/PhieuNghiepVu/CreateChamSoc", new { LoId = batch.LoId, MaPhieu = "HTTP-FCR-FEED",
                    PhatSinhLuc = openingAt.AddDays(2), SoKgCam = 200m, RequestKey = Guid.NewGuid() }))
                Check(IsRedirect(result), "staff records actual feed before the final sale");
            var feedTicket = await TicketState(db, "HTTP-FCR-FEED", TrangThaiPhieuConstants.ChoXacNhan);
            var pendingFeedUrl = $"/PhieuNghiepVu/PendingApproval?loId={batch.LoId}&loaiPhieu=CHAM_SOC";
            using (var ownerQueue = await owner.GetAsync(pendingFeedUrl))
                Check(ownerQueue.IsSuccessStatusCode &&
                    !(await ownerQueue.Content.ReadAsStringAsync()).Contains(feedTicket.MaPhieu),
                    "staff feed is absent from the owner's approval queue and notifications");
            using (var managerQueue = await manager.GetAsync(pendingFeedUrl))
                Check(managerQueue.IsSuccessStatusCode &&
                    (await managerQueue.Content.ReadAsStringAsync()).Contains(feedTicket.MaPhieu),
                    "staff feed is visible in the assigned manager's approval queue");
            var feedDetails = $"/PhieuNghiepVu/Details/{feedTicket.PhieuId}";
            using (var denied = await Post(owner, feedDetails, "/PhieuNghiepVu/Approve", new { id = feedTicket.PhieuId }))
                Check(Denied(denied), "owner cannot directly approve a staff feed ticket");
            await Approve(manager, feedTicket.PhieuId);
            await TicketState(db, "HTTP-FCR-FEED", TrangThaiPhieuConstants.ChinhThuc);
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateXuatBan?loId=" + batch.LoId, "/PhieuNghiepVu/CreateXuatBan", new { LoId = batch.LoId, MaPhieu = "HTTP-SALE", SoLuongXuat = 99, TongKhoiLuongKg = 9900, PhatSinhLuc = openingAt.AddDays(5), RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check(IsRedirect(result), "owner sells remaining stock");
            await TicketState(db, "HTTP-SALE", TrangThaiPhieuConstants.ChinhThuc);
            await Stock(db, batch.LoId, 0);
            var futureBatchSchedule = new PhanCong { LoId = batch.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(2) };
            db.PhanCongs.Add(futureBatchSchedule);
            await db.SaveChangesAsync();
            var lifecyclePage = $"/LoNuoi/Details/{batch.LoId}";
            var proposalData = new { id = batch.LoId, endBatch = true, lyDo = "HTTP workflow complete" };
            using (var result = await Post(manager, lifecyclePage, "/LoNuoi/ProposeLifecycle", proposalData))
                Check(IsRedirect(result), "assigned manager proposes closure");
            var closeProposal = await db.PhieuNghiepVus.AsNoTracking().SingleAsync(p => p.LoId == batch.LoId &&
                p.LoaiPhieu == LoaiPhieuConstants.KetThucLo && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);
            var closeDecision = new { id = batch.LoId, proposalId = closeProposal.PhieuId, approve = true };
            using (var result = await Post(manager, lifecyclePage, "/LoNuoi/ReviewLifecycle", closeDecision))
                Check(Denied(result), "manager cannot approve closure");
            using (var result = await Post(owner, lifecyclePage, "/LoNuoi/ReviewLifecycle", closeDecision))
                Check(IsRedirect(result), "approval is refused while journals are unclosed");
            Check(await db.LoNuois.AnyAsync(l => l.LoId == batch.LoId && l.DangHoatDong) &&
                await db.PhieuNghiepVus.AnyAsync(p => p.PhieuId == closeProposal.PhieuId && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan),
                "unclosed journals leave the batch active and its proposal pending");
            await db.NhatKyNgays.Where(n => n.LoId == batch.LoId && n.ChotLuc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ChotLuc, DateTime.Now));
            using (var result = await Post(owner, lifecyclePage, "/LoNuoi/ReviewLifecycle", closeDecision))
                Check(IsRedirect(result), "owner approves closure");
            Check(await db.LoNuois.AsNoTracking().AnyAsync(l => l.LoId == batch.LoId && !l.DangHoatDong), "batch closure is persisted");

            Check(!await db.PhanCongs.AnyAsync(p => p.PhanCongId == futureBatchSchedule.PhanCongId),
                "batch closure cancels a scheduled assignment");
            Check(await db.PhanCongs.AnyAsync(p => p.LoId == batch.LoId && p.NguoiDungId == "manager" &&
                p.DenLuc > p.TuLuc), "batch closure keeps completed assignment history");

            using (var result = await Post(manager, lifecyclePage, "/LoNuoi/ProposeLifecycle",
                new { id = batch.LoId, endBatch = false, lyDo = "Review a closed batch" }))
                Check(IsRedirect(result), "previously assigned manager proposes reopening");
            var reopenProposal = await db.PhieuNghiepVus.AsNoTracking().SingleAsync(p => p.LoId == batch.LoId &&
                p.LoaiPhieu == LoaiPhieuConstants.MoLaiLo && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);
            using (var result = await Post(owner, lifecyclePage, "/LoNuoi/ReviewLifecycle",
                new { id = batch.LoId, proposalId = reopenProposal.PhieuId, approve = false, lyDo = "No corrections required" }))
                Check(IsRedirect(result), "owner rejects a reopening proposal");
            Check(await db.PhieuNghiepVus.AnyAsync(p => p.PhieuId == reopenProposal.PhieuId && p.TrangThai == TrangThaiPhieuConstants.Huy) &&
                await db.LoNuois.AnyAsync(l => l.LoId == batch.LoId && !l.DangHoatDong), "rejected reopening keeps the batch closed");

            using (var report = await owner.GetAsync("/BaoCao"))
            {
                var html = WebUtility.HtmlDecode(await report.Content.ReadAsStringAsync());
                Check(report.IsSuccessStatusCode && html.Contains("Cách đọc ADG và FCR") &&
                    html.Contains("g/con/ngày") && html.Contains("kg cám/kg tăng") && html.Contains("Cuối lứa"),
                    "technical report explains ADG and FCR units and shows full-cycle FCR");
            }
            var careDay = careData.PhatSinhLuc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var reportFilter = $"?trangThai=closed&loId={batch.LoId}&tuNgay={careDay}&denNgay={careDay}";
            string csvLink;
            using (var result = await manager.GetAsync("/BaoCao" + reportFilter))
            {
                var html = WebUtility.HtmlDecode(await result.Content.ReadAsStringAsync());
                Check(result.IsSuccessStatusCode && html.Contains("Tồn đàn cuối kỳ") && html.Contains("Đầu kỳ 100") &&
                    html.Contains("ExportExcel") && html.Contains("ExportPdf"), "date-filtered report shows opening and closing balances");
                csvLink = Regex.Match(html, "href=\"(/BaoCao/ExportCsv\\?[^\"]+)\"").Groups[1].Value;
                Check(csvLink.Contains("trangThai=closed") && csvLink.Contains($"loId={batch.LoId}") &&
                    csvLink.Contains($"tuNgay={careDay}") && csvLink.Contains($"denNgay={careDay}"),
                    "CSV button preserves the status, batch and date filters");
            }
            using (var result = await manager.GetAsync(csvLink))
            {
                Check(result.IsSuccessStatusCode && result.Content.Headers.ContentType?.MediaType == "text/csv" &&
                    result.Content.Headers.ContentDisposition?.FileName?.EndsWith(".csv") == true,
                    "CSV button downloads a CSV file");
                var rows = (await result.Content.ReadAsStringAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
                Check(rows.Length == 2 && rows[0].StartsWith("MaLo,Chuong,") &&
                    rows[0].Contains(",TonDauKyCon,MoDanCon,HeoChetCon,XuatBanCon,TonHienTaiCon,") &&
                    rows[1].Contains(batch.MaLo) && rows[1].Contains(",100,0,1,0,99,") &&
                    rows[1].Contains("Đã kết thúc") && !rows[1].Contains(other.MaLo), "CSV contains only the scoped closed batch with opening and closing balances");
            }
            using (var result = await manager.GetAsync("/BaoCao/ExportExcel" + reportFilter))
            {
                Check(result.IsSuccessStatusCode && result.Content.Headers.ContentDisposition?.FileName?.EndsWith(".xlsx") == true,
                    "filtered export is an XLSX download");
                using var archive = new ZipArchive(await result.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
                using var sheet = archive.GetEntry("xl/worksheets/sheet2.xml")!.Open();
                var xml = XDocument.Load(sheet);
                XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                var cells = xml.Descendants(ns + "c").ToDictionary(c => c.Attribute("r")!.Value);
                Check(cells["A2"].Value == batch.MaLo && !cells.ContainsKey("A3") &&
                    cells["D2"].Element(ns + "v")?.Value == "100" && cells["E2"].Element(ns + "v")?.Value == "0" &&
                    cells["F2"].Element(ns + "v")?.Value == "1" && cells["G2"].Element(ns + "v")?.Value == "0" &&
                    cells["H2"].Element(ns + "v")?.Value == "99", "XLSX has one scoped batch and correct numeric period data");
            }
            using (var result = await manager.GetAsync("/BaoCao/ExportPdf" + reportFilter))
            {
                Check(result.IsSuccessStatusCode && result.Content.Headers.ContentType?.MediaType == "application/pdf",
                    "filtered export is a PDF download");
                using var pdf = UglyToad.PdfPig.PdfDocument.Open(await result.Content.ReadAsByteArrayAsync());
                var reportText = pdf.GetPage(1).Text;
                Check(reportText.Contains("Báo cáo tổng hợp theo lô") && reportText.Contains(batch.MaLo) &&
                    !reportText.Contains(other.MaLo), "PDF contains Vietnamese report text and only the scoped batch");
            }
            using (var result = await manager.GetAsync($"/BaoCao/ExportCsv?loId={other.LoId}"))
                Check(result.IsSuccessStatusCode && !(await result.Content.ReadAsStringAsync()).Contains(other.MaLo),
                    "manager cannot export a batch outside assigned scope");
            using (var result = await staff.GetAsync("/BaoCao/ExportExcel" + reportFilter))
                Check(Denied(result), "staff cannot download the technical report");
            using (var result = await staff.GetAsync(csvLink))
                Check(Denied(result), "staff cannot download the CSV report");
            using (var result = await owner.GetAsync($"/BaoCao/ExportPdf?tuNgay={careDay}&denNgay=2000-01-01"))
                Check(result.StatusCode == HttpStatusCode.BadRequest, "inverted export date interval is rejected");

            var month = DateTime.Today.AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
            using (var result = await Post(manager, "/KhoaKy", "/KhoaKy/SetLock", new { loId = other.LoId, month, locked = true, reason = "HTTP test" })) Check(Denied(result), "manager cannot lock periods");
            var currentMonth = DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            using (var result = await Post(owner, "/KhoaKy", "/KhoaKy/SetLock", new { loId = other.LoId, month = currentMonth, locked = true, reason = "Current month test" }))
                Check(IsRedirect(result), "owner cannot lock the current, unfinished month");
            Check(!await db.KyKhoas.AnyAsync(k => k.LoId == other.LoId && k.Thang == new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)),
                "attempt to lock the current month creates no period lock");
            using (var result = await Post(owner, "/KhoaKy", "/KhoaKy/SetLock", new { loId = other.LoId, month, locked = true, reason = "HTTP test" })) Check(IsRedirect(result), "owner locks period");
            using (var result = await Post(owner, "/PhieuNghiepVu/CreateMoLo", "/PhieuNghiepVu/CreateMoLo", new { LoId = other.LoId, MaPhieu = "HTTP-LOCKED", SoLuongHeo = 10, PhatSinhLuc = DateTime.ParseExact(month + "-02", "yyyy-MM-dd", CultureInfo.InvariantCulture), RequestKey = Guid.NewGuid(), XacNhanNgay = true })) Check((int)result.StatusCode < 500, "locked period form fails without server error");
            Check(!await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "HTTP-LOCKED"), "locked period prevents HTTP write");

            var reopenData = new { id = batch.LoId, endBatch = false, lyDo = "Review the closed batch again" };
            using (var result = await Post(manager, lifecyclePage, "/LoNuoi/ProposeLifecycle", reopenData))
                Check(IsRedirect(result), "manager submits a new reopening request after rejection");
            using (var result = await Post(manager, lifecyclePage, "/LoNuoi/ProposeLifecycle", reopenData))
                Check(IsRedirect(result), "duplicate reopening submission returns safely");
            var pendingReopen = await db.PhieuNghiepVus.AsNoTracking().SingleAsync(p => p.LoId == batch.LoId &&
                p.LoaiPhieu == LoaiPhieuConstants.MoLaiLo && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

            var occupiedBarn = await db.Chuongs.SingleAsync(c => c.MaChuong == "HTTP-C1");
            var occupyingBatch = new LoNuoi { MaLo = "HTTP-BARN-OCCUPIED", Chuongs = [occupiedBarn] };
            db.LoNuois.Add(occupyingBatch);
            await db.SaveChangesAsync();
            var reopenDecision = new { id = batch.LoId, proposalId = pendingReopen.PhieuId, approve = true };
            using (var result = await Post(owner, lifecyclePage, "/LoNuoi/ReviewLifecycle", reopenDecision))
                Check(IsRedirect(result), "reopening with an occupied barn returns a validation message");
            Check(await db.LoNuois.AnyAsync(l => l.LoId == batch.LoId && !l.DangHoatDong) &&
                await db.PhieuNghiepVus.AnyAsync(p => p.PhieuId == pendingReopen.PhieuId &&
                    p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan),
                "a barn occupied after submission keeps the reopening pending and the batch closed");
            occupyingBatch.DangHoatDong = false;
            await db.SaveChangesAsync();
            using (var result = await Post(owner, lifecyclePage, "/LoNuoi/ReviewLifecycle", reopenDecision))
                Check(IsRedirect(result), "owner can approve the same pending request after the barn is available");
            Check(await db.LoNuois.AnyAsync(l => l.LoId == batch.LoId && l.DangHoatDong) &&
                await db.PhieuNghiepVus.AnyAsync(p => p.PhieuId == pendingReopen.PhieuId &&
                    p.TrangThai == TrangThaiPhieuConstants.ChinhThuc),
                "reopening reactivates the batch once all barns are available");
            await Stock(db, batch.LoId, 0);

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
            async Task<long> PostAlertMovement(string code, string ticketType, string detailType, int count)
            {
                var ticket = new PhieuNghiepVu
                {
                    MaPhieu = code, LoId = multi.LoId, NguoiLapId = "owner", LoaiPhieu = ticketType,
                    TrangThai = TrangThaiPhieuConstants.ChinhThuc, RequestKey = Guid.NewGuid()
                };
                var detail = new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = detailType, SoCon = count,
                    PhatSinhLuc = DateTime.Today.AddDays(-2), PhieuNghiepVu = ticket };
                var posting = new ButToanGoc { PhieuCanCu = ticket, ChiTiet = detail };
                db.SoPhatSinhs.Add(posting);
                await db.SaveChangesAsync();
                return posting.ButToanId;
            }
            await PostAlertMovement("HTTP-ALERT-OPEN", LoaiPhieuConstants.MoLo, LoaiGhiNhanConstants.MoDan, 100);
            var alertRevision = await PostAlertMovement("HTTP-ALERT-DEATH", LoaiPhieuConstants.ChamSoc, LoaiGhiNhanConstants.Chet, 8);
            var mortalityTitle = "Cảnh báo hao hụt cao: Lô HTTP-MULTI";
            Check(WebUtility.HtmlDecode(await owner.GetStringAsync("/")).Contains(mortalityTitle),
                "cumulative mortality is shown on the owner dashboard");
            var acknowledgement = new { loId = multi.LoId, mortalityRevision = alertRevision, ghiChu = "Reviewed the losses for this batch." };
            using (var response = await Post(staff, "/", "/Home/AcknowledgeMortalityAlert", acknowledgement))
                Check(Denied(response), "staff cannot acknowledge the cumulative alert");
            using (var response = await Post(owner, "/", "/Home/AcknowledgeMortalityAlert", acknowledgement))
                Check(IsRedirect(response), "owner acknowledges the cumulative alert");
            Check(!WebUtility.HtmlDecode(await owner.GetStringAsync("/")).Contains(mortalityTitle),
                "acknowledged cumulative mortality is hidden on reload");
            await PostAlertMovement("HTTP-ALERT-DEATH-NEXT", LoaiPhieuConstants.ChamSoc, LoaiGhiNhanConstants.Chet, 1);
            using (var response = await Post(owner, "/", "/Home/AcknowledgeMortalityAlert", acknowledgement))
                Check(IsRedirect(response), "posting an old acknowledgement returns safely");
            Check(WebUtility.HtmlDecode(await owner.GetStringAsync("/")).Contains(mortalityTitle),
                "newly posted mortality reopens the alert even when backdated");


            // Profit/Loss financial tracking (/TaiChinhLo)
            using (var deniedStaff = await staff.GetAsync("/TaiChinhLo"))
                Check(Denied(deniedStaff), "staff cannot access batch profit/loss page");
            using (var deniedAdmin = await admin.GetAsync("/TaiChinhLo"))
                Check(Denied(deniedAdmin), "admin cannot access batch profit/loss page");
            using (var deniedManager = await manager.GetAsync($"/TaiChinhLo?loId={other.LoId}"))
                Check(Denied(deniedManager), "manager cannot view profit/loss for an unassigned batch");
            using (var page = await owner.GetAsync($"/TaiChinhLo?loId={batch.LoId}"))
                Check(page.IsSuccessStatusCode && (await page.Content.ReadAsStringAsync()).Contains("headerProfitBtn"),
                    "owner sees the money icon and profit/loss page");
            using (var saveHoSo = await Post(owner, $"/TaiChinhLo?loId={batch.LoId}", "/TaiChinhLo/SaveHoSo",
                new { }, extra: new Dictionary<string, string>
                {
                    ["HoSo.LoId"] = batch.LoId.ToString(CultureInfo.InvariantCulture),
                    ["HoSo.TienGiong"] = "15000000",
                    ["HoSo.SoKgBanTuyChon"] = "1000",
                    ["HoSo.DonGiaBanKg"] = "65000",
                    ["HoSo.TienBanHeo"] = "65000000"
                }))
                Check(IsRedirect(saveHoSo), "owner saves revenue and seed cost");
            foreach (var (loai, noiDung, bao, kgBao, gia, tien) in new (string, string, string?, string?, string?, string?)[]
            {
                ("CAM", "Cam dot 1", "10", "25", "320000", null),
                ("CAM", "Cam dot 2 gia moi", "15", "25", "350000", null),
                ("CHUA_BENH", "Thuoc tri tieu chay", null, null, null, "1200000"),
                ("NHAN_CONG", "Cong nhan vien cham soc", null, null, null, "2500000"),
                ("KHAC", "Dien nuoc sat trung", null, null, null, "550000")
            })
            {
                var fields = new Dictionary<string, string>
                {
                    ["NewExpense.LoId"] = batch.LoId.ToString(CultureInfo.InvariantCulture),
                    ["NewExpense.LoaiChiPhi"] = loai,
                    ["NewExpense.NgayPhatSinh"] = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["NewExpense.NoiDung"] = noiDung
                };
                if (bao != null) fields["NewExpense.SoLuongBao"] = bao;
                if (kgBao != null) fields["NewExpense.KgMoiBao"] = kgBao;
                if (gia != null) fields["NewExpense.DonGia"] = gia;
                if (tien != null) fields["NewExpense.ThanhTien"] = tien;
                using var addResp = await Post(owner, $"/TaiChinhLo?loId={batch.LoId}", "/TaiChinhLo/AddExpense", new { }, extra: fields);
                Check(IsRedirect(addResp), $"owner adds {loai} expense ({noiDung})");
            }
            var expenses = await db.KhoanChiPhiLos.AsNoTracking().Where(k => k.LoId == batch.LoId).ToListAsync();
            Check(expenses.Count == 5 && expenses.Sum(e => e.ThanhTien) == 12700000m,
                "variable-price feed bags and all other expenses persist with exact totals");
            using (var summary = await owner.GetAsync($"/TaiChinhLo?loId={batch.LoId}"))
            {
                var html = WebUtility.HtmlDecode(await summary.Content.ReadAsStringAsync());
                // Revenue 65,000,000 - (Seed 15,000,000 + Expenses 12,700,000) = +37,300,000
                Check(summary.IsSuccessStatusCode && (html.Contains("37,300,000") || html.Contains("37.300.000")),
                    "profit/loss summary calculates exact net profit");
            }
            var toDelete = expenses.First(e => e.LoaiChiPhi == "KHAC");
            using (var delResp = await Post(owner, $"/TaiChinhLo?loId={batch.LoId}", "/TaiChinhLo/DeleteExpense", new { id = toDelete.ChiPhiId }))
                Check(IsRedirect(delResp), "owner deletes an expense item");
            Check(!await db.KhoanChiPhiLos.AnyAsync(k => k.ChiPhiId == toDelete.ChiPhiId), "deleted expense is removed");


            if (withBrowser)
            {
                foreach (var id in new[] { "manager", "staff" })
                    db.PhanCongs.Add(new PhanCong { LoId = other.LoId, NguoiDungId = id, TuLuc = DateTime.Today.AddDays(-60) });
                await db.SaveChangesAsync();
                var browserBatch = new LoNuoi { MaLo = "BROWSER-FLOW", Chuongs = [new Chuong
                    { MaChuong = "BROWSER-C1", TenChuong = "Browser barn", SucChua = 200 }] };
                db.LoNuois.Add(browserBatch);
                foreach (var id in new[] { "manager", "staff" })
                    db.PhanCongs.Add(new PhanCong { LoNuoi = browserBatch, NguoiDungId = id, TuLuc = DateTime.Today.AddDays(-60) });
                await db.SaveChangesAsync();
                await BrowserWorkflowChecks.RunAsync(baseUri, password, browserBatch.LoId, db);
            }
            // Revocation must apply to a cookie that was issued before the status change.
            db.ChangeTracker.Clear();
            var futureStaffSchedule = new PhanCong { LoId = other.LoId, NguoiDungId = "staff", TuLuc = DateTime.Today.AddDays(2) };
            var futureManagerSchedule = new PhanCong { LoId = other.LoId, NguoiDungId = "manager", TuLuc = DateTime.Today.AddDays(2) };
            db.PhanCongs.AddRange(futureStaffSchedule, futureManagerSchedule);
            await db.SaveChangesAsync();
            using (var result = await Post(admin, "/Admin/Users", "/Admin/ToggleUserStatus", new { userId = "staff", active = false }))
                Check(IsRedirect(result) && await db.Users.AnyAsync(u => u.Id == "staff" && !u.DangHoatDong),
                    "locking an account with a future assignment succeeds");
            Check(!await db.PhanCongs.AnyAsync(p => p.PhanCongId == futureStaffSchedule.PhanCongId),
                "locking an account cancels its scheduled assignment");
            var lockedStamp = await db.Users.Where(u => u.Id == "staff").Select(u => u.SecurityStamp).SingleAsync();
            using (var result = await Post(admin, "/Admin/Users", "/Admin/ToggleUserStatus", new { userId = "staff", active = false }))
                Check(IsRedirect(result) && await db.Users.AnyAsync(u => u.Id == "staff" && !u.DangHoatDong && u.SecurityStamp == lockedStamp),
                    "repeated account lock preserves the locked state and security stamp");
            using (var result = await Post(admin, "/Admin/Users", "/Admin/DeleteUser", new { userId = "staff", confirm = true }))
                Check(result.StatusCode == HttpStatusCode.Conflict &&
                    await db.Users.AnyAsync(u => u.Id == "staff"), "archived staff with history cannot be deleted");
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
    private static async Task CheckBarnCapacityAsync(HttpClient owner, ApplicationDbContext db)
    {
        const string barns = "/Chuong";
        const string updateLimit = barns + "/UpdateFarmCapacity";
        var originalLimit = await db.CauHinhHeThongs.Select(c => c.SucChuaTongTrai).SingleAsync();
        var occupiedCapacity = await db.Chuongs.Where(c => c.DangHoatDong).SumAsync(c => c.SucChua);
        foreach (var code in new[] { "HTTP-CAPACITY-A", "HTTP-CAPACITY-B" })
        {
            using var result = await Post(owner, barns + "/Create", barns + "/Create",
                new { MaChuong = code, TenChuong = code, SucChua = 50, DangHoatDong = false });
            Check(IsRedirect(result), "owner can create an inactive barn");
        }

        var candidates = await db.Chuongs.AsNoTracking().Where(c => c.MaChuong.StartsWith("HTTP-CAPACITY-")).ToListAsync();
        Check(candidates.Count == 2 && candidates.All(c => !c.DangHoatDong), "candidate barns start inactive");
        using (var result = await Post(owner, barns, updateLimit, new { farmTotalCapacity = occupiedCapacity + 50 }))
            Check(IsRedirect(result), "owner sets capacity with space for one candidate");

        const string importPage = "/LoNuoi/NhapExcel";
        const string importBarn = "HTTP-CAPACITY-IMPORT";
        var workbook = SimpleXlsxWriter.Build([
            new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.DataSheetName,
                [LoNuoiExcelTemplate.Headers, new object?[] { "HTTP-IMPORT-LIMIT", importBarn,
                    DateTime.Today.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), 10, 200m }], [18, 18, 16, 14, 16]),
            new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.NewBarnSheetName,
                [LoNuoiExcelTemplate.NewBarnHeaders, new object?[] { importBarn, "Capacity import", 50 }], [18, 24, 14])]);
        using var upload = new MultipartFormDataContent();
        upload.Add(new ByteArrayContent(workbook), "file", "capacity.xlsx");
        using var preview = await Post(owner, importPage, "/LoNuoi/PreviewExcel", new { }, upload: upload);
        var tokenText = Regex.Match(await preview.Content.ReadAsStringAsync(), "name=\"token\" value=\"([^\"]+)\"").Groups[1].Value;
        Check(Guid.TryParse(tokenText, out var token), "Excel preview accepts a new barn while capacity is available");

        var activations = await Task.WhenAll(candidates.Select(c =>
            Post(owner, barns, $"{barns}/ToggleStatus/{c.ChuongId}", new { active = true })));
        foreach (var response in activations)
        {
            using (response) Check(IsRedirect(response), "concurrent barn activation completes without a server error");
        }
        var active = await db.Chuongs.AsNoTracking().SingleAsync(c => c.MaChuong.StartsWith("HTTP-CAPACITY-") && c.DangHoatDong);
        Check(await db.Chuongs.Where(c => c.DangHoatDong).SumAsync(c => c.SucChua) == occupiedCapacity + 50,
            "two concurrent activations use only the remaining farm capacity");
        using (var result = await Post(owner, $"{importPage}?token={token}", "/LoNuoi/ConfirmImportExcel", new { token, xacNhanNgay = false }))
            Check(IsRedirect(result) && !await db.Chuongs.AnyAsync(c => c.MaChuong == importBarn) &&
                !await db.LoNuois.AnyAsync(l => l.MaLo == "HTTP-IMPORT-LIMIT"), "Excel confirmation rechecks farm capacity after preview");

        using (var result = await Post(owner, barns + "/Create", barns + "/Create",
            new { MaChuong = "HTTP-CAPACITY-OVER", TenChuong = "Over capacity", SucChua = 1, DangHoatDong = true }))
            Check(result.StatusCode == HttpStatusCode.OK && !await db.Chuongs.AnyAsync(c => c.MaChuong == "HTTP-CAPACITY-OVER"),
                "create rejects an active barn above capacity");
        using (var result = await Post(owner, $"{barns}/Edit/{active.ChuongId}", $"{barns}/Edit/{active.ChuongId}",
            new { active.ChuongId, active.MaChuong, active.TenChuong, SucChua = 51, DangHoatDong = true }))
            Check(result.StatusCode == HttpStatusCode.OK && await db.Chuongs.AnyAsync(c => c.ChuongId == active.ChuongId && c.SucChua == 50),
                "edit rejects an increase above capacity");
        using (var result = await Post(owner, barns, updateLimit, new { farmTotalCapacity = occupiedCapacity }))
            Check(IsRedirect(result) && await db.CauHinhHeThongs.AnyAsync(c => c.SucChuaTongTrai == occupiedCapacity + 50),
                "lowering the limit below active capacity preserves the previous limit");

        var statusRoute = $"{barns}/ToggleStatus/{active.ChuongId}";
        using (var result = await Post(owner, barns, statusRoute, new { }))
            Check(result.StatusCode == HttpStatusCode.BadRequest, "barn status requires an explicit target");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var result = await Post(owner, barns, statusRoute, new { active = false });
            Check(IsRedirect(result) && await db.Chuongs.AnyAsync(c => c.ChuongId == active.ChuongId && !c.DangHoatDong),
                "repeated deactivation leaves the barn inactive");
        }
        using (var result = await Post(owner, barns, updateLimit, new { farmTotalCapacity = originalLimit }))
            Check(IsRedirect(result), "owner restores the original farm capacity");
    }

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
    private static async Task CheckAdminMaintenanceAsync(ApplicationDbContext db, HttpClient admin, HttpClient owner,
        HttpClient staff, string testPassword)
    {
        foreach (var path in new[] { "/Admin/EditUser?userId=staff", "/Admin/DeleteUser?userId=staff", "/Admin/Settings" })
        {
            using var nonAdmin = await owner.GetAsync(path);
            Check(Denied(nonAdmin), "farm owner cannot access " + path);
        }
        using (var response = await Post(admin, "/Admin/Users", "/Admin/CreateUser",
            new { UserName = "http-maintenance", HoTen = "HTTP maintenance", Email = "http-maintenance@checks.invalid",
                Password = testPassword, Role = AppRoles.NhanVien }))
            Check(IsRedirect(response), "admin provisions a temporary account for maintenance");
        var created = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == "http-maintenance");
        var editPage = $"/Admin/EditUser?userId={created.Id}";
        var updated = new
        {
            UserId = created.Id, created.ConcurrencyStamp, HoTen = "Hồ sơ đã cập nhật",
            Email = "http-updated@checks.invalid", PhoneNumber = "+84901234567"
        };
        using (var response = await Post(admin, editPage, "/Admin/EditUser", updated))
            Check(IsRedirect(response), "admin saves account profile changes");
        var current = await db.Users.AsNoTracking().SingleAsync(u => u.Id == created.Id);
        Check(current.UserName == created.UserName && current.HoTen == updated.HoTen &&
            current.Email == updated.Email && current.PhoneNumber == updated.PhoneNumber && !current.EmailConfirmed,
            "profile changes persist and the new email needs verification");
        Check(await db.UserRoles.AnyAsync(r => r.UserId == created.Id &&
            db.Roles.Any(role => role.Id == r.RoleId && role.Name == AppRoles.NhanVien)),
            "editing a profile preserves its role");
        using (var response = await Post(admin, editPage, "/Admin/EditUser",
            new { updated.UserId, updated.ConcurrencyStamp, HoTen = "Stale edit", updated.Email, updated.PhoneNumber }))
            Check(IsRedirect(response) && await db.Users.AnyAsync(u => u.Id == created.Id && u.HoTen == updated.HoTen),
                "stale profile changes do not overwrite newer edits");
        using (var response = await Post(admin, editPage, "/Admin/EditUser",
            new { updated.UserId, current.ConcurrencyStamp, updated.HoTen, Email = "admin@checks.invalid", updated.PhoneNumber }))
            Check(response.IsSuccessStatusCode && await db.Users.AnyAsync(u => u.Id == created.Id && u.Email == updated.Email),
                "duplicate email cannot overwrite an account");
        using (var response = await Post(admin, "/Admin/Users", "/Admin/DeleteUser", new { userId = created.Id, confirm = true }))
            Check(response.StatusCode == HttpStatusCode.Conflict, "active account cannot be deleted");
        using (var response = await Post(admin, "/Admin/Users", "/Admin/DeleteUser", new { userId = "admin", confirm = true }))
            Check(response.StatusCode == HttpStatusCode.Conflict, "admin cannot delete the current account");
        using (var response = await Post(admin, "/Admin/Users", "/Admin/ToggleUserStatus", new { userId = created.Id, active = false }))
            Check(IsRedirect(response) && await db.Users.AnyAsync(u => u.Id == created.Id && !u.DangHoatDong), "unused account is locked");
        var deletePage = $"/Admin/DeleteUser?userId={created.Id}";
        using (var response = await Post(admin, deletePage, "/Admin/DeleteUser", new { userId = created.Id, confirm = false }))
            Check(response.StatusCode == HttpStatusCode.BadRequest, "delete action needs explicit confirmation");
        using (var response = await Post(admin, deletePage, "/Admin/DeleteUser", new { userId = created.Id, confirm = true }))
            Check(IsRedirect(response) && !await db.Users.AnyAsync(u => u.Id == created.Id), "admin deletes an unused locked account");
        Check(await db.LichSuXuLys.AnyAsync(l => l.HanhDong == "SUA_TAI_KHOAN" && l.NguoiDungId == "admin") &&
              await db.LichSuXuLys.AnyAsync(l => l.HanhDong == "XOA_TAI_KHOAN" && l.NguoiDungId == "admin"),
            "profile and deletion actions are audited");

        const string settings = "/Admin/Settings";
        var disabled = new { Revision = Guid.Empty, AiEnabled = false, ModelOverride = "gpt-4.1-test" };
        using (var response = await Post(admin, settings, settings, disabled))
            Check(IsRedirect(response), "admin saves the AI settings");
        var config = await db.CauHinhHeThongs.AsNoTracking().SingleAsync();
        Check(!config.BatTroLyAI && config.MoHinhAI == disabled.ModelOverride, "AI switch and model override persist");
        using (var dashboard = await admin.GetAsync("/Admin"))
            Check(dashboard.IsSuccessStatusCode && (await dashboard.Content.ReadAsStringAsync()).Contains(disabled.ModelOverride),
                "admin dashboard displays the saved model");
        using (var denied = await Post(staff, "/TroLyAI", settings,
            new { Revision = config.PhienBan, AiEnabled = true, ModelOverride = "unauthorized" }))
            Check(Denied(denied), "staff cannot modify system settings");
        using (var page = await owner.GetAsync("/TroLyAI"))
        {
            var html = await page.Content.ReadAsStringAsync();
            Check(page.IsSuccessStatusCode && WebUtility.HtmlDecode(html).Contains("Hỏi đáp AI đang tắt"),
                "AI page reflects the disabled setting");
            using var request = new HttpRequestMessage(HttpMethod.Post, "/TroLyAI/Ask")
            {
                Content = JsonContent.Create(new { message = "Synthetic admin configuration check", scope = "CHUNG" })
            };
            var tokenInput = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*>").Value;
            request.Headers.Add("RequestVerificationToken", WebUtility.HtmlDecode(Regex.Match(tokenInput, "\\bvalue=\"([^\"]*)\"").Groups[1].Value));
            using var answer = await owner.SendAsync(request);
            Check(answer.StatusCode == HttpStatusCode.ServiceUnavailable, "disabled settings block AI questions in the backend");
        }
        using (var history = await owner.GetAsync("/TroLyAI/History?scope=CHUNG"))
            Check(history.IsSuccessStatusCode, "turning off questions still permits history reads");
        using (var response = await Post(admin, settings, settings, new { disabled.Revision, AiEnabled = true }))
            Check(IsRedirect(response) && await db.CauHinhHeThongs.AnyAsync(s => !s.BatTroLyAI), "stale settings form cannot overwrite a newer version");
        using (var response = await Post(admin, settings, settings, new { Revision = config.PhienBan, AiEnabled = true, ModelOverride = "sk-fake-test" }))
            Check(response.IsSuccessStatusCode && !await db.CauHinhHeThongs.AnyAsync(s => s.BatTroLyAI), "key-shaped input is not saved as a model name");
        using (var response = await Post(admin, settings, settings, new { Revision = config.PhienBan, AiEnabled = true, ModelOverride = "" }))
            Check(IsRedirect(response) && await db.CauHinhHeThongs.AnyAsync(s => s.BatTroLyAI && s.MoHinhAI == null),
                "admin restores the configured default model");
        Check(await db.LichSuXuLys.AnyAsync(l => l.HanhDong == "CAP_NHAT_CAU_HINH" && l.NguoiDungId == "admin"),
            "saving system settings is audited");
    }

    private static async Task Approve(HttpClient client, long id, string? rowVersionBase64 = null)
    {
        using var response = await Post(client, $"/PhieuNghiepVu/Details/{id}", "/PhieuNghiepVu/Approve", new { id, rowVersionBase64 });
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
