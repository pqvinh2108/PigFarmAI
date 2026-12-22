using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;
using static Microsoft.Playwright.Assertions;

static class BrowserWorkflowChecks
{
    public static async Task RunAsync(Uri baseUri, string password, long loId, ApplicationDbContext db, bool layoutOnly = false)
    {
        var output = Path.GetFullPath(Path.Combine("artifacts", "browser-checks", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(output);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "msedge", Headless = true });
        var contexts = new List<IBrowserContext>();
        var errors = new List<string>();
        var pages = new Dictionary<string, IPage>();
        var states = new Dictionary<string, string>();
        IBrowserContext? activeContext = null;
        IPage? activePage = null;
        string? activeRole = null;
        async Task<IPage> Session(string role)
        {
            if (activeRole == role && activePage != null) return activePage;
            if (activeContext != null)
            {
                states[activeRole!] = await activeContext.StorageStateAsync();
                await activeContext.CloseAsync();
            }
            activeContext = await browser.NewContextAsync(new()
            {
                BaseURL = baseUri.ToString(),
                ViewportSize = new() { Width = 1440, Height = 900 },
                StorageState = states.GetValueOrDefault(role)
            });
            contexts.Add(activeContext);
            await activeContext.RouteAsync("**/*", route =>
                new Uri(route.Request.Url).Host == baseUri.Host ? route.ContinueAsync() : route.AbortAsync());
            activePage = await activeContext.NewPageAsync();
            activePage.PageError += (_, error) => errors.Add(role + ": " + error);
            activeRole = role;
            pages[role] = activePage;
            return activePage;
        }
        try
        {
            foreach (var role in new[] { "owner", "manager", "staff", "admin" })
            {
                // Keep one browser context alive at a time on development laptops.
                var page = await Session(role);
                var landing = role == "admin" ? "/Admin/Users" : "/LoNuoi";
                await page.GotoAsync("/Identity/Account/Login?returnUrl=" + Uri.EscapeDataString(landing));
                await page.Locator("#Login_Email").FillAsync(role + "@checks.invalid");
                await page.Locator("#Login_Password").FillAsync(password);
                await page.Locator(".auth-panel-signin button[type=submit]").ClickAsync();
                await page.WaitForURLAsync(url => !url.Contains("/Identity/Account/Login", StringComparison.Ordinal), new() { Timeout = 20000 });
                Pass(role + " signs in through browser");
                if (role == "owner")
                {
                    await page.GotoAsync("/Identity/Account/Manage/VerifyOtp");
                    await Expect(page.GetByLabel("Mã OTP")).ToBeVisibleAsync();
                    await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Xác thực" })).ToBeVisibleAsync();
                    await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Gửi mã OTP" })).ToBeVisibleAsync();
                    await Expect(page.Locator("input[autocomplete='one-time-code'][inputmode='numeric'][maxlength='6']")).ToHaveCountAsync(1);
                    Pass("OTP verification form renders with mobile one-time-code input and resend action");
                }
                if (role == "admin")
                {
                    await page.GotoAsync("/");
                    await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Admin/Users"));
                }
            }
            if (!layoutOnly)
            {
                var adminPage = await Session("admin");
                await adminPage.GotoAsync("/Admin/Users");
                await adminPage.GetByRole(AriaRole.Button, new() { Name = "Thêm tài khoản" }).ClickAsync();
                var newUser = adminPage.Locator("#createUserModal");
                await newUser.Locator("[name='UserName']").FillAsync("browser-maintenance");
                await newUser.Locator("[name='HoTen']").FillAsync("Browser maintenance");
                await newUser.Locator("[name='Email']").FillAsync("browser-maintenance@checks.invalid");
                await newUser.Locator("[name='Password']").FillAsync(password);
                await Submit(adminPage, "/CreateUser");
                var targetRow = adminPage.Locator("#tableUsers tbody tr").Filter(new() { HasText = "browser-maintenance@checks.invalid" });
                await targetRow.GetByRole(AriaRole.Link, new() { Name = "Sửa hồ sơ browser-maintenance" }).ClickAsync();
                await adminPage.GetByLabel("Họ và tên").FillAsync("Hồ sơ kiểm thử Edge");
                await adminPage.GetByLabel("Số điện thoại").FillAsync("+84901234567");
                await Submit(adminPage, "/EditUser");
                await Expect(adminPage.GetByText("Hồ sơ kiểm thử Edge", new() { Exact = true })).ToBeVisibleAsync();
                adminPage.Dialog += AcceptDialog;
                try { await targetRow.GetByRole(AriaRole.Button, new() { Name = "Khóa tài khoản", Exact = true }).ClickAsync(); }
                finally { adminPage.Dialog -= AcceptDialog; }
                await targetRow.GetByRole(AriaRole.Link, new() { Name = "Xóa tài khoản browser-maintenance" }).ClickAsync();
                await Expect(adminPage.GetByText("Thao tác này sẽ xóa vĩnh viễn tài khoản", new() { Exact = false })).ToBeVisibleAsync();
                await Submit(adminPage, "/DeleteUser");
                await Expect(adminPage.GetByText("Đã xóa tài khoản.", new() { Exact = true })).ToBeVisibleAsync();
                await Expect(targetRow).ToHaveCountAsync(0);
                await adminPage.GotoAsync("/Admin/Settings");
                await adminPage.GetByLabel("Bật hỏi đáp AI").UncheckAsync();
                await adminPage.Locator("#ModelOverride").FillAsync("gpt-4.1-edge-check");
                await Submit(adminPage, "/Settings");
                await Expect(adminPage.Locator("#ModelOverride")).ToHaveValueAsync("gpt-4.1-edge-check");
                var aiOwner = await Session("owner");
                await aiOwner.GotoAsync("/TroLyAI");
                await Expect(aiOwner.GetByText("Quản trị viên đã tắt hỏi đáp AI.", new() { Exact = false })).ToBeVisibleAsync();
                adminPage = await Session("admin");
                await adminPage.GotoAsync("/Admin/Settings");
                await adminPage.GetByLabel("Bật hỏi đáp AI").CheckAsync();
                await adminPage.Locator("#ModelOverride").FillAsync("");
                await Submit(adminPage, "/Settings");
                await Expect(adminPage.GetByLabel("Bật hỏi đáp AI")).ToBeCheckedAsync();
                Pass("admin edits and deletes an unused account and changes persisted AI settings");

                var owner = await Session("owner");
                var at = DateTime.Today.AddDays(-8).AddHours(8);
                await owner.GotoAsync("/PhieuNghiepVu/CreateMoLo?loId=" + loId);
                await Fill(owner, "MaPhieu", "BROWSER-OPEN");
                await Fill(owner, "SoLuongHeo", "100");
                await Fill(owner, "TongKhoiLuongKg", "2000");
                await Fill(owner, "PhatSinhLuc", Time(at));
                await owner.GetByRole(AriaRole.Button, new() { Name = "Xác nhận mở đàn" }).ClickAsync();
                if (await owner.Locator("#openingReview").IsHiddenAsync())
                {
                    var validation = await owner.EvaluateAsync<string>("""() => JSON.stringify({ native: document.querySelector('#openingForm').checkValidity(), jquery: window.jQuery?.('#openingForm').valid(), invalid: [...document.querySelectorAll('#openingForm :invalid')].map(e => ({name:e.name, value:e.value, message:e.validationMessage})) })""");
                    throw new InvalidOperationException("Opening review did not open. Validation state: " + validation);
                }
                await Expect(owner.Locator("#openingReview")).ToBeVisibleAsync();
                await owner.Locator("#openingReview").GetByRole(AriaRole.Button, new() { Name = "Xác nhận và ghi sổ" }).ClickAsync();
                await owner.WaitForLoadStateAsync();
                var openingId = await State(db, "BROWSER-OPEN", "CHINH_THUC");
                await Expect(owner.GetByText("Tồn đàn hiện tại: 100 con (8 ngày tuổi)", new() { Exact = true })).ToBeVisibleAsync();
                var carePath = "/PhieuNghiepVu/CreateChamSoc?loId=" + loId;
                var feedPath = "/KeHoachCam?loId=" + loId;
                await owner.GotoAsync(feedPath);
                await Expect(owner.GetByRole(AriaRole.Heading, new() { Name = "Phân bổ cám tuần" })).ToHaveCountAsync(0);
                await owner.GotoAsync(carePath);
                await Expect(owner.Locator("[data-ai-ocr-ticket], [name='BieuHienQuanSat'], #inputSoKgCam, #inputSoKgCamTuan")).ToHaveCountAsync(0);
                await Expect(owner.GetByRole(AriaRole.Link, new() { Name = "Xem kế hoạch và đề xuất cám" })).ToHaveCountAsync(0);
                await Expect(owner.GetByRole(AriaRole.Link, new() { Name = "Phân bổ cám tuần" })).ToHaveCountAsync(0);
                await Expect(owner.Locator("#careOwnerMortalityBody")).ToBeVisibleAsync();
                await Expect(owner.Locator("#careMortalityTotalBadge")).ToContainTextAsync("0 con đã duyệt");
                await Expect(owner.Locator("#inputSoConChet")).ToBeVisibleAsync();
                await Expect(owner.Locator("button[value='confirm']")).ToBeVisibleAsync();
                await owner.Locator("#careFillMonthlyFeed").ClickAsync();
                var initialMonthlySuggestion = decimal.Parse(await owner.Locator("#inputHanMucCamThangKg").InputValueAsync(), CultureInfo.InvariantCulture);
                if (initialMonthlySuggestion <= 0) throw new InvalidOperationException("Expected a monthly feed suggestion for an opened batch.");
                await owner.Locator("#inputHanMucCamThangKg").FillAsync("120");
                await owner.Locator("[name='MaPhieu']").FillAsync("BROWSER-OWNER-CARE");
                await Submit(owner, "/CreateChamSoc", "button[value='confirm']");
                await Expect(owner).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/PhieuNghiepVu/Details/"));
                await State(db, "BROWSER-OWNER-CARE", "CHINH_THUC");

                var feedStaff = await Session("staff");
                await feedStaff.GotoAsync(carePath);
                await Expect(feedStaff.Locator("[data-ai-ocr-ticket]")).ToHaveCountAsync(0);
                await Expect(feedStaff.GetByRole(AriaRole.Link, new() { Name = "Xem kế hoạch và đề xuất cám" })).ToHaveCountAsync(0);
                await Expect(feedStaff.Locator("#btnSmartFillChamSoc")).ToBeVisibleAsync();
                await Expect(feedStaff.Locator("[name='BieuHienQuanSat']")).ToBeVisibleAsync();
                await feedStaff.GotoAsync(feedPath);
                await Expect(feedStaff.Locator("#monthlyKg")).ToHaveCountAsync(0);
                await Expect(feedStaff.GetByLabel("Tuần 1 (kg)", new() { Exact = true })).ToBeVisibleAsync();
                await Expect(feedStaff.GetByLabel("Tuần 1 (kg)", new() { Exact = true })).Not.ToBeEditableAsync();
                await feedStaff.Locator("#proposalKg").FillAsync("75");
                await feedStaff.Locator("#proposalReason").FillAsync("Điều chỉnh theo tồn đàn thực tế.");
                await Submit(feedStaff, "/Propose");
                await Expect(feedStaff.GetByText("Chờ xét", new() { Exact = false })).ToBeVisibleAsync();

                var feedManager = await Session("manager");
                await feedManager.GotoAsync(carePath);
                await Expect(feedManager.Locator("[data-ai-ocr-ticket], #inputSoKgCam")).ToHaveCountAsync(0);
                await Expect(feedManager.Locator("#inputSoKgCamTuan")).ToBeVisibleAsync();
                await Expect(feedManager.Locator("#careFillWeeklyFeed")).ToBeVisibleAsync();
                await Expect(feedManager.GetByRole(AriaRole.Link, new() { Name = "Phân bổ cám tuần" })).ToHaveCountAsync(0);
                await feedManager.GotoAsync(feedPath);
                await Expect(feedManager.Locator("#monthlyKg, #proposalKg")).ToHaveCountAsync(0);
                await feedManager.GetByLabel("Lượng cám chốt cho tuần (kg)").FillAsync("70");
                await feedManager.GetByRole(AriaRole.Button, new() { Name = "Duyệt và áp dụng" }).ClickAsync();
                await Expect(feedManager.GetByText("Đã áp dụng", new() { Exact = false })).ToBeVisibleAsync();
                var proposal = await db.DeXuatCamTuans.AsNoTracking().SingleAsync(p => p.LoId == loId);
                if (proposal.SoKg != 75m || proposal.SoKgDuyet != 70m ||
                    !await db.KeHoachCams.Where(k => k.LoId == loId).SelectMany(k => k.CacTuan)
                        .AnyAsync(w => w.TuanSo == proposal.Tuan && w.SoKg == 70m))
                    throw new InvalidOperationException("Weekly feed approval did not persist the approved amount.");
                await feedManager.GotoAsync(feedPath);
                await Expect(feedManager.GetByRole(AriaRole.Button, new() { Name = "Duyệt và áp dụng" })).ToHaveCountAsync(0);
                Pass("owner, staff and manager use their care and feed forms, and review persists the adjusted weekly allocation");
                owner = await Session("owner");
                string HistoryKey(string scopeIds) => Convert.ToHexString(
                    SHA256.HashData(Encoding.UTF8.GetBytes($"{AppRoles.ChuTrai}:{scopeIds}")));
                var batchCode = await db.LoNuois.Where(l => l.LoId == loId).Select(l => l.MaLo).SingleAsync();
                db.LichSuHoiDapAIs.AddRange(
                    new LichSuHoiDapAI { NguoiDungId = "owner", PhamVi = "CHUNG", KhoaQuyen = HistoryKey(""),
                        CauHoi = "Câu hỏi chung đã lưu", TraLoi = "Câu trả lời chung đã lưu", TaoLuc = DateTimeOffset.UtcNow },
                    new LichSuHoiDapAI { NguoiDungId = "owner", PhamVi = "MOT_LO", LoId = loId,
                        KhoaQuyen = HistoryKey(loId.ToString(CultureInfo.InvariantCulture)), CauHoi = "Tồn đàn của lô?",
                        TraLoi = "Lịch sử xác nhận 100 con.", TaoLuc = DateTimeOffset.UtcNow,
                        CacNguon = [new NguonHoiDapAI { LoId = loId, MaLoKhiTraLoi = batchCode, Ngay = at.Date,
                            Nguon = "Mở đàn", PhieuId = openingId, MaPhieuKhiTraLoi = "BROWSER-OPEN",
                            TrangThaiPhieuKhiTraLoi = "Chính thức", TrangThaiNhatKyKhiTraLoi = "Chưa có nhật ký" }] });
                await db.SaveChangesAsync();
                await owner.GotoAsync("/TroLyAI");
                var aiPage = owner.Locator("[data-ai-root='page']");
                var versionedLogo = new System.Text.RegularExpressions.Regex(@"/images/brand/pigfarmai-emblem\.png\?v=.+");
                await Expect(aiPage).ToHaveAttributeAsync("data-logo-url", versionedLogo);
                await Expect(owner.Locator("#scopeRole")).ToBeCheckedAsync();
                await owner.Locator("label[for='scopeChung']").ClickAsync();
                await Expect(aiPage.GetByText("Câu trả lời chung đã lưu", new() { Exact = true })).ToBeVisibleAsync();
                await owner.Locator("label[for='scopeMotLo']").ClickAsync();
                await owner.Locator("#aiSelectedLoId").SelectOptionAsync(loId.ToString(CultureInfo.InvariantCulture));
                await Expect(aiPage.GetByText("Lịch sử xác nhận 100 con.", new() { Exact = true })).ToBeVisibleAsync();
                await aiPage.GetByText("Nguồn số liệu tiêu biểu", new() { Exact = true }).ClickAsync();
                await Expect(aiPage.GetByRole(AriaRole.Link, new() { Name = "BROWSER-OPEN" }))
                    .ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex($@"/PhieuNghiepVu/Details\?id={openingId}$"));
                await Expect(aiPage.GetByText("Một số ngày trong nguồn chưa chốt", new() { Exact = false })).ToBeVisibleAsync();
                await owner.GotoAsync("/");
                await Expect(owner.Locator("#aiChatbotToggle img.ai-brand-logo")).ToHaveAttributeAsync("src", versionedLogo);
                await owner.Locator("#aiChatbotToggle").ClickAsync();
                var widget = owner.Locator("#aiChatbotPanel");
                await Expect(widget.Locator("#wScopeRole")).ToBeCheckedAsync();
                await widget.Locator("label[for='wScopeChung']").ClickAsync();
                await Expect(widget.GetByText("Câu trả lời chung đã lưu", new() { Exact = true })).ToBeVisibleAsync();
                await Expect(widget.Locator(".ai-bubble-avatar img.ai-brand-logo").First).ToHaveAttributeAsync("src", versionedLogo);
                if (await widget.Locator(".ai-bubble-avatar img.ai-brand-logo").First.EvaluateAsync<int>("image => image.decode().then(() => image.naturalWidth)") != 256)
                    throw new InvalidOperationException("The chatbot emblem did not load.");
                owner.Dialog += AcceptDialog;
                try { await widget.GetByRole(AriaRole.Button, new() { Name = "Xóa lịch sử chat" }).ClickAsync(); }
                finally { owner.Dialog -= AcceptDialog; }
                await Expect(widget.GetByText("Câu trả lời chung đã lưu", new() { Exact = true })).ToHaveCountAsync(0);
                if (await db.LichSuHoiDapAIs.AnyAsync(h => h.NguoiDungId == "owner" && h.PhamVi == "CHUNG") ||
                    !await db.LichSuHoiDapAIs.AnyAsync(h => h.NguoiDungId == "owner" && h.PhamVi == "MOT_LO" && h.LoId == loId))
                    throw new InvalidOperationException("Clearing widget history must remove only the selected server conversation.");
                Pass("AI page and widget share server history, render verified sources and clear only the selected scope");
                await owner.GotoAsync("/");
                await Expect(owner.Locator("#mainContent")).ToBeVisibleAsync();
                Pass("owner dashboard renders with an opened batch");

                // Server-side validation: syntactically valid fields, but more deaths than stock.
                var staff = await Session("staff");
                await staff.GotoAsync("/");
                await Expect(staff.Locator("#mainContent")).ToBeVisibleAsync();
                Pass("staff dashboard renders with assigned stock");
                await staff.GotoAsync("/PhieuNghiepVu/CreateChamSoc?loId=" + loId + "&mode=feed");
                var feedInput = staff.Locator("#inputSoKgCam");
                var fillFeed = staff.Locator("#btnSmartFillChamSoc");
                await fillFeed.ClickAsync();
                var initialFeed = decimal.Parse(await feedInput.InputValueAsync(), CultureInfo.InvariantCulture);
                await Fill(staff, "SoConChet", "3");
                await Expect(staff.Locator("#smartFeedHint")).ToContainTextAsync("97 con (tạm trừ 3 con vừa nhập)");
                await Expect(feedInput).ToHaveValueAsync(initialFeed.ToString(CultureInfo.InvariantCulture));
                await fillFeed.ClickAsync();
                if (decimal.Parse(await feedInput.InputValueAsync(), CultureInfo.InvariantCulture) >= initialFeed)
                    throw new InvalidOperationException("New mortality did not reduce the daily feed suggestion.");
                await feedInput.FillAsync("");
                await Fill(staff, "MaPhieu", "BROWSER-INVALID");
                await Fill(staff, "PhatSinhLuc", Time(at.AddDays(1)));
                await Fill(staff, "SoConChet", "101");
                await Fill(staff, "NguyenNhanChet", "Test observation");
                await Submit(staff, "CreateChamSoc", "button[value=send]");
                if (await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "BROWSER-INVALID")) throw new Exception("Invalid care persisted.");
                await Expect(staff.Locator("[data-valmsg-summary=true], .validation-summary-errors").First).ToBeVisibleAsync();
                Pass("invalid care redisplays errors without storing a ticket");
                await Fill(staff, "MaPhieu", "BROWSER-CARE"); await Fill(staff, "SoConChet", "2");
                await Submit(staff, "CreateChamSoc", "button[value=send]");
                var careId = await State(db, "BROWSER-CARE", "CHO_XAC_NHAN");
                var manager = await Session("manager");
                await manager.GotoAsync("/");
                await Expect(manager.Locator("#mainContent")).ToBeVisibleAsync();
                Pass("manager dashboard renders with assigned stock");
                await manager.GotoAsync("/PhieuNghiepVu/Details/" + careId);
                await Expect(manager.Locator("form[action*='/Reject']")).ToHaveCountAsync(0);
                await State(db, "BROWSER-CARE", "CHO_XAC_NHAN");
                owner = await Session("owner");
                await owner.GotoAsync("/PhieuNghiepVu/Details/" + careId);
                // Open the actual return modal, rather than bypassing JavaScript with a POST.
                var rejectForm = owner.Locator("form[action*='/Reject']");
                var modalId = await rejectForm.EvaluateAsync<string>("form => form.closest('.modal').id");
                await owner.Locator($"[data-bs-target='#{modalId}']").ClickAsync();
                await rejectForm.Locator("[name=lyDo]").FillAsync("Verify mortality count");
                await rejectForm.Locator("button[type=submit]").ClickAsync();
                await State(db, "BROWSER-CARE", "TRA_LAI");
                staff = await Session("staff");
                await staff.GotoAsync("/PhieuNghiepVu/Edit/" + careId);
                await Submit(staff, "EditChamSoc", "button[value=send]");
                await State(db, "BROWSER-CARE", "CHO_XAC_NHAN");
                manager = await Session("manager");
                await manager.GotoAsync("/PhieuNghiepVu/Details/" + careId);
                await Expect(manager.Locator("#approveTicketForm")).ToHaveCountAsync(0);
                owner = await Session("owner");
                await owner.GotoAsync("/PhieuNghiepVu/Details/" + careId);
                var mortalityCount = owner.GetByLabel("Số heo chết (con)", new() { Exact = true });
                await Expect(mortalityCount).ToHaveValueAsync("2");
                await Expect(mortalityCount).Not.ToBeEditableAsync();
                await Expect(owner.GetByLabel("Lý do", new() { Exact = true })).Not.ToBeEditableAsync();
                await Approve(owner, careId);
                await State(db, "BROWSER-CARE", "CHINH_THUC");
                await owner.GotoAsync(carePath);
                await Expect(owner.Locator("#careMortalityTotalBadge")).ToContainTextAsync("2 con đã duyệt");
                await Expect(owner.Locator("#inputHanMucCamThangKg")).ToHaveValueAsync("120");
                await owner.Locator("#careFillMonthlyFeed").ClickAsync();
                var updatedSuggestion = decimal.Parse(await owner.Locator("#inputHanMucCamThangKg").InputValueAsync(), CultureInfo.InvariantCulture);
                if (updatedSuggestion >= initialMonthlySuggestion)
                    throw new InvalidOperationException("Approved mortality did not reduce the monthly feed suggestion.");

                manager = await Session("manager");
                await manager.GotoAsync("/PhieuNghiepVu/CreateCanMau?loId=" + loId);
                await Fill(manager, "MaPhieu", "BROWSER-WEIGH");
                await Fill(manager, "PhatSinhLuc", Time(at.AddDays(2)));
                await Fill(manager, "SoConCanMau", "10"); await Fill(manager, "TongKhoiLuongMauKg", "300");
                await Submit(manager, "CreateCanMau", "button[value=send]");
                var weighId = await State(db, "BROWSER-WEIGH", "CHO_XAC_NHAN");
                await manager.GotoAsync("/PhieuNghiepVu/Details/" + weighId);
                await Expect(manager.Locator("form[action*='/Approve']")).ToHaveCountAsync(0);
                Pass("manager cannot see self-approval action");
                owner = await Session("owner");
                await Approve(owner, weighId);
                await State(db, "BROWSER-WEIGH", "CHINH_THUC");

                await owner.GotoAsync("/PhieuNghiepVu/CreateDieuChinh?phieuGocId=" + careId);
                var correctionCode = await owner.Locator("[name=MaPhieu]").InputValueAsync();
                await Fill(owner, "SoConMoi", "1");
                await Fill(owner, "LyDoDieuChinh", "Verified one pig instead of two");
                await SubmitWithConfirmation(owner, "CreateDieuChinh", "button[name='XacNhanNgay'][value='true']");
                await State(db, correctionCode, "CHINH_THUC");
                if (await new SoPhatSinhService(db).GetCurrentStockAsync(loId) != 99) throw new Exception("Browser correction stock is incorrect.");

                staff = await Session("staff");
                await staff.GotoAsync("/KiemDem/Create?loId=" + loId);
                await Fill(staff, "MaPhieu", "BROWSER-COUNT");
                await Fill(staff, "PhatSinhLuc", Time(at.AddDays(3)));
                await Fill(staff, "SoThucTe", "98");
                await Expect(staff.Locator("[data-count-message]")).ToContainTextAsync("Còn thiếu 1 con");
                await Fill(staff, "SoThucTe", "99");
                await Expect(staff.Locator("[data-count-message]")).ToContainTextAsync("Số đếm khớp tồn sổ");
                await Fill(staff, "PhuongPhap", "Count each pen");
                await Submit(staff, "/KiemDem/Create");
                var countId = await State(db, "BROWSER-COUNT", "CHO_XAC_NHAN");
                manager = await Session("manager");
                await Approve(manager, countId);
                await State(db, "BROWSER-COUNT", "CHINH_THUC");
                if (await db.SoPhatSinhs.AnyAsync(s => s.PhieuCanCuId == countId)) throw new Exception("Physical count changed stock.");
                await manager.GotoAsync("/KiemDem");
                await Submit(manager, "/Reconcile", "button:has-text('BROWSER-COUNT')");

                owner = await Session("owner");
                await owner.GotoAsync("/PhieuNghiepVu/CreateXuatBan?loId=" + loId);
                await Fill(owner, "MaPhieu", "BROWSER-SALE");
                await Fill(owner, "PhatSinhLuc", Time(at.AddDays(4)));
                await Fill(owner, "SoLuongXuat", "99"); await Fill(owner, "TongKhoiLuongKg", "9900");
                await SubmitWithConfirmation(owner, "CreateXuatBan", "button[name='XacNhanNgay'][value='true']");
                var saleId = await State(db, "BROWSER-SALE", "CHINH_THUC");
                await owner.GotoAsync("/PhieuNghiepVu/Details/" + saleId);
                await owner.GetByLabel("Tệp chứng từ").SetInputFilesAsync(new FilePayload
                {
                    Name = "chung-tu-ban.png",
                    MimeType = "image/png",
                    Buffer = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aXioAAAAASUVORK5CYII=")
                });
                await Submit(owner, "/UploadAttachment");
                await Expect(owner.GetByText("chung-tu-ban.png", new() { Exact = true })).ToBeVisibleAsync();
                await Expect(owner.GetByRole(AriaRole.Link, new() { Name = "Tải xuống chung-tu-ban.png" })).ToBeVisibleAsync();
                await SubmitWithConfirmation(owner, "/DeleteAttachment", "button[type=submit]");
                await Expect(owner.GetByText("chung-tu-ban.png", new() { Exact = true })).ToHaveCountAsync(0);
                Pass("owner uploads and deletes a private sale attachment from the ticket page");
                if (await new SoPhatSinhService(db).GetCurrentStockAsync(loId) != 0) throw new Exception("Browser sale stock is not zero.");
                await db.NhatKyNgays.Where(n => n.LoId == loId && n.ChotLuc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ChotLuc, DateTime.Now));
                manager = await Session("manager");
                await manager.GotoAsync("/LoNuoi/Details/" + loId);
                await manager.Locator("#lifecycleReason").FillAsync("All pigs sold; browser test complete");
                await Submit(manager, "/ProposeLifecycle");
                owner = await Session("owner");
                await owner.GotoAsync("/LoNuoi/Details/" + loId);
                await Submit(owner, "/ReviewLifecycle", "button[value='true']");
                if (!await db.LoNuois.AsNoTracking().AnyAsync(l => l.LoId == loId && !l.DangHoatDong)) throw new Exception("Browser closure was not persisted.");
                Pass("manager proposes closure and owner approves it");
                manager = await Session("manager");
                await manager.GotoAsync("/LoNuoi/Details/" + loId);
                await manager.Locator("#lifecycleReason").FillAsync("Review records from the closed batch");
                await Submit(manager, "/ProposeLifecycle");
                owner = await Session("owner");
                await owner.GotoAsync("/LoNuoi/Details/" + loId);
                await Submit(owner, "/ReviewLifecycle", "button[value='true']");
                if (!await db.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong) ||
                    await new SoPhatSinhService(db).GetCurrentStockAsync(loId) != 0)
                    throw new Exception("Browser reopening must reactivate the batch without adding stock.");
                Pass("manager proposes reopening and owner approves it without adding stock");
                await owner.GotoAsync("/BaoCao");
                await owner.GetByLabel("Từ ngày").FillAsync(at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                await owner.GetByLabel("Đến ngày").FillAsync(at.AddDays(4).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                await owner.Locator("#reportBatch").SelectOptionAsync(loId.ToString(CultureInfo.InvariantCulture));
                await Expect(owner.GetByText("Tồn đàn cuối kỳ", new() { Exact = true })).ToBeVisibleAsync();
                foreach (var (label, name) in new[] { ("Xuất Excel", "bao-cao.xlsx"), ("Xuất PDF", "bao-cao.pdf"), ("Xuất CSV", "bao-cao.csv") })
                {
                    var download = await owner.RunAndWaitForDownloadAsync(async () =>
                        await owner.GetByRole(AriaRole.Link, new() { Name = label }).ClickAsync());
                    await download.SaveAsAsync(Path.Combine(output, name));
                }
                Pass("report filters update results and Excel/PDF/CSV download links");
            }

            foreach (var role in new[] { "owner", "manager", "staff", "admin" })
            {
                var page = await Session(role);
                await page.GotoAsync(role == "admin" ? "/Admin/Users" : "/LoNuoi");
                await page.ScreenshotAsync(new() { Path = Path.Combine(output, role + "-desktop.png"), FullPage = true, Animations = ScreenshotAnimations.Disabled });
                await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
                // Include a desktop-collapsed -> mobile transition, not just an empty resize.
                await page.Locator("#sidebarToggle").ClickAsync();
                await page.SetViewportSizeAsync(390, 844);
                await Expect(page.Locator(".app-main")).ToHaveCSSAsync("margin-left", "0px");
                var main = await page.Locator("#mainContent").BoundingBoxAsync();
                if (main == null || main.X > 20 || main.Width < 350) throw new Exception(role + " mobile content is squeezed by sidebar.");
                await Expect(page.Locator("#sidebarToggle")).ToHaveAttributeAsync("aria-expanded", "false");
                await page.Locator("#sidebarToggle").ClickAsync();
                await Expect(page.Locator("#sidebarToggle")).ToHaveAttributeAsync("aria-expanded", "true");
                await page.Keyboard.PressAsync("Escape");
                await Expect(page.Locator("#sidebarToggle")).ToHaveAttributeAsync("aria-expanded", "false");
                await Expect(page.Locator("#appSidebar")).ToHaveAttributeAsync("aria-hidden", "true");
                await page.ScreenshotAsync(new() { Path = Path.Combine(output, role + "-mobile.png"), FullPage = true, Animations = ScreenshotAnimations.Disabled });
                var overflow = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > window.innerWidth + 1");
                if (overflow) throw new Exception(role + " page overflows mobile viewport; see screenshots.");
                Pass(role + " desktop/mobile page fits viewport");
                if (layoutOnly && role != "admin")
                {
                    var bell = page.Locator("#notifBellBtn");
                    var panel = page.Locator("#notifDropdownMenu");
                    await bell.ClickAsync();
                    await Expect(panel).ToBeVisibleAsync();
                    await Expect(panel).ToHaveCSSAsync("backdrop-filter", "blur(18px) saturate(1.25)");
                    var bounds = await panel.BoundingBoxAsync();
                    if (bounds == null || bounds.X < -1 || bounds.X + bounds.Width > 391)
                        throw new InvalidOperationException($"{role} notification panel overflows the mobile viewport.");
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, role + "-notifications-mobile.png"), Animations = ScreenshotAnimations.Disabled });
                    await page.Keyboard.PressAsync("Escape");
                    await Expect(panel).ToBeHiddenAsync();
                }
                if (layoutOnly)
                {
                    var menuPaths = await page.Locator("#appSidebar .sidebar-nav a[href]")
                        .EvaluateAllAsync<string[]>("links => [...new Set(links.map(link => link.getAttribute('href')))].filter(path => path.startsWith('/') && !path.startsWith('//'))");
                    foreach (var path in menuPaths)
                    {
                        var response = await activeContext!.APIRequest.GetAsync(path);
                        if (!response.Ok || !(await response.TextAsync()).Contains("/css/farm-visual.css", StringComparison.Ordinal))
                            throw new InvalidOperationException($"{role} menu page {path} did not load the shared visual stylesheet ({response.Status}).");
                    }
                    Pass($"{role} menu loads the shared visual stylesheet on {menuPaths.Length} routes");
                    var theme = await activeContext!.APIRequest.GetAsync("/css/farm-visual.css");
                    if (!theme.Ok || !(await theme.TextAsync()).Contains("--field-forest", StringComparison.Ordinal))
                        throw new InvalidOperationException("Shared visual stylesheet was not served.");
                }
                if (role == "owner" && layoutOnly)
                {
                    await page.GotoAsync("/");
                    await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tổng quan toàn trại" })).ToBeVisibleAsync();
                    await Expect(page.Locator(".owner-metrics .owner-metric")).ToHaveCountAsync(4);
                    await Expect(page.Locator("#dashboardCapacityFallback")).ToBeVisibleAsync();
                    var dashboardOverflow = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > window.innerWidth + 1");
                    if (dashboardOverflow) throw new Exception("Owner dashboard overflows mobile viewport.");
                    var copilot = page.GetByRole(AriaRole.Region, new() { Name = "PigFarmAI", Exact = true });
                    var farmMetricsQuestion = "FCR và ADG toàn trại đang ở mức nào?";
                    await Expect(copilot.GetByRole(AriaRole.Link)).ToHaveCountAsync(4);
                    await copilot.ScrollIntoViewIfNeededAsync();
                    await copilot.ScreenshotAsync(new() { Path = Path.Combine(output, "owner-copilot-mobile.png"), Animations = ScreenshotAnimations.Disabled });
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "owner-dashboard-mobile.png"), Animations = ScreenshotAnimations.Disabled });
                    await page.SetViewportSizeAsync(1440, 960);
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "owner-dashboard-desktop.png"), Animations = ScreenshotAnimations.Disabled });
                    await copilot.ScreenshotAsync(new() { Path = Path.Combine(output, "owner-copilot-desktop.png"), Animations = ScreenshotAnimations.Disabled });
                    await copilot.GetByRole(AriaRole.Link, new() { Name = farmMetricsQuestion }).ClickAsync();
                    await Expect(page.Locator("[data-initial-prompt]")).ToHaveAttributeAsync("data-initial-prompt", farmMetricsQuestion);
                    Pass("owner dashboard Copilot opens the selected question on the assistant page");
                    Pass("owner dashboard renders metrics and chart fallback on desktop and mobile");
                }
                else if (role == "admin" && layoutOnly)
                {
                    await page.GotoAsync("/Admin");
                    await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tổng quan quản trị" })).ToBeVisibleAsync();
                    await Expect(page.Locator(".admin-metrics .admin-metric")).ToHaveCountAsync(4);
                    foreach (var (route, name, file) in new[]
                    {
                        ("/Admin", "Tổng quan quản trị", "admin-overview"),
                        ("/Admin/Activity", "Nhật ký đăng nhập", "admin-logins"),
                        ("/Admin/Activity?kind=ai", "Thống kê sử dụng AI", "admin-ai")
                    })
                    {
                        await page.GotoAsync(route);
                        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = name })).ToBeVisibleAsync();
                        if (await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > window.innerWidth + 1"))
                            throw new Exception(name + " overflows mobile viewport.");
                        await page.ScreenshotAsync(new() { Path = Path.Combine(output, file + "-mobile.png"), Animations = ScreenshotAnimations.Disabled });
                    }
                    await page.SetViewportSizeAsync(1440, 960);
                    await page.GotoAsync("/Admin");
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "admin-overview-desktop.png"), Animations = ScreenshotAnimations.Disabled });
                    Pass("admin overview, login audit and AI statistics fit the mobile viewport");
                }
                else if (role == "staff" && layoutOnly)
                {
                    await page.GotoAsync("/");
                    var banner = page.Locator(".role-hero-staff");
                    await Expect(banner).ToBeVisibleAsync();
                    await Expect(banner.Locator("img")).ToHaveJSPropertyAsync("complete", true);
                    if (await banner.Locator("img").EvaluateAsync<int>("img => img.naturalWidth") == 0)
                        throw new InvalidOperationException("Staff dashboard banner image did not load.");
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "staff-dashboard-mobile.png"), Animations = ScreenshotAnimations.Disabled });
                    await page.SetViewportSizeAsync(1440, 960);
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "staff-dashboard-desktop.png"), Animations = ScreenshotAnimations.Disabled });
                    Pass("staff dashboard loads its distinct farm banner");
                }
                else if (role == "manager" && layoutOnly)
                {
                    await page.GotoAsync("/");
                    await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bàn Làm Việc Quản Lý Vận Hành Ca Trực." })).ToBeVisibleAsync();
                    await Expect(page.Locator("table a.fw-bold[href^='/LoNuoi/Details/']")).ToHaveTextAsync("HTTP-FLOW");
                    await Expect(page.Locator(".owner-overview")).ToHaveCountAsync(0);
                    var dashboardOverflow = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > window.innerWidth + 1");
                    if (dashboardOverflow) throw new Exception("Manager dashboard overflows mobile viewport.");
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "manager-dashboard-mobile.png"), Animations = ScreenshotAnimations.Disabled });
                    await page.SetViewportSizeAsync(1440, 960);
                    await page.ScreenshotAsync(new() { Path = Path.Combine(output, "manager-dashboard-desktop.png"), Animations = ScreenshotAnimations.Disabled });
                    Pass("manager dashboard fits desktop and mobile and shows current assignments");
                }
            }
            if (errors.Count > 0) throw new Exception("Browser JavaScript errors: " + string.Join("; ", errors));
            Pass("browser workflow has no unhandled JavaScript errors");
            Console.WriteLine("Browser screenshots: " + output);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Browser workflow failed before capture: " + error);
            if (errors.Count > 0) Console.Error.WriteLine("Browser page errors:\n" + string.Join("\n", errors));
            foreach (var (role, page) in pages)
                if (!page.IsClosed)
                {
                    try { await page.ScreenshotAsync(new() { Path = Path.Combine(output, role + "-failure.png"), FullPage = true, Timeout = 5000 }); }
                    catch (Exception captureError) { Console.Error.WriteLine("Could not capture " + role + ": " + captureError.Message); }
                }
            Console.Error.WriteLine("Browser failure screenshots: " + output);
            throw;
        }
        finally { foreach (var context in contexts) await context.CloseAsync(); }
    }

    private static string Time(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
    private static Task Fill(IPage page, string name, string value) => page.Locator($"[name='{name}']").FillAsync(value);
    private static async Task Submit(IPage page, string action, string button = "button[type=submit]")
    {
        await page.Locator($"form[action*='{action}'] {button}:visible").First.ClickAsync();
        await page.WaitForLoadStateAsync();
    }
    private static async Task SubmitWithConfirmation(IPage page, string action, string button)
    {
        page.Dialog += AcceptDialog;
        try { await Submit(page, action, button); }
        finally { page.Dialog -= AcceptDialog; }
    }
    private static async Task Approve(IPage page, long id)
    {
        await page.GotoAsync("/PhieuNghiepVu/Details/" + id);
        page.Dialog += AcceptDialog;
        try
        {
            await page.Locator("#approveTicketForm button[type=submit]").ClickAsync();
            await page.WaitForLoadStateAsync();
        }
        finally { page.Dialog -= AcceptDialog; }
    }
    private static async void AcceptDialog(object? sender, IDialog dialog) => await dialog.AcceptAsync();
    private static async Task<long> State(ApplicationDbContext db, string code, string state)
    {
        var ticket = await db.PhieuNghiepVus.AsNoTracking().SingleOrDefaultAsync(p => p.MaPhieu == code);
        if (ticket?.TrangThai != state) throw new Exception($"Browser ticket {code}: expected {state}, got {ticket?.TrangThai ?? "missing"}.");
        Pass(code + " = " + state); return ticket.PhieuId;
    }
    private static void Pass(string message) => Console.WriteLine("PASS BROWSER: " + message);
}
