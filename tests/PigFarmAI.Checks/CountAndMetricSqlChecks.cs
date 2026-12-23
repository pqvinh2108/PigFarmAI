using System.Security.Claims;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PigFarmAI.Web.Controllers;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

static class CountAndMetricSqlChecks
{
    public static async Task RunAsync(IServiceProvider provider, ClaimsPrincipal owner, ClaimsPrincipal manager, ClaimsPrincipal staff,
        long countLoId, DateTime countAt, long metricLoId)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var auth = sp.GetRequiredService<ILivestockAuthorizationService>();
        var ledger = sp.GetRequiredService<ISoPhatSinhService>();
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var metrics = new LivestockMetricService();
        var quotas = new NoQuotas();
        T Attach<T>(T controller, ClaimsPrincipal principal) where T : Controller
        {
            controller.ControllerContext = new()
            {
                HttpContext = new DefaultHttpContext { User = principal },
                RouteData = new RouteData()
            };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new TempProvider());
            return controller;
        }
        foreach (var id in new[] { "manager", "staff" }) db.PhanCongs.Add(new()
        { LoId = countLoId, NguoiDungId = id, TuLuc = DateTime.Now.AddDays(-1) });
        await db.SaveChangesAsync();
        var counts = Attach(new KiemDemController(db, auth, ledger), staff);
        var current = await ledger.GetStockAtTimeAsync(countLoId, countAt);
        var create = await counts.Create(new KiemDemCreateViewModel { LoId = countLoId, MaPhieu = "COUNT-DIFF", SoThucTe = current - 1,
            PhatSinhLuc = countAt, PhuongPhap = "Đếm trực tiếp từng ô" }, default);
        Check(create is RedirectToActionResult, "staff submits count");
        var ticket = await db.PhieuNghiepVus.Include(p => p.ChiTietGhiNhans).SingleAsync(p => p.MaPhieu == "COUNT-DIFF");
        var notifications = new FailingNotifications(db);
        var approver = Attach(new PhieuNghiepVuController(db, users, ledger, auth, metrics, quotas, notifications), manager);
        approver.Url = new TicketUrlHelper(approver.ControllerContext);
        await approver.Approve(ticket.PhieuId, Convert.ToBase64String(ticket.RowVersion!));
        Check(notifications.Attempts == 1 && !notifications.HadActiveTransaction && approver.TempData.ContainsKey("SuccessMessage"),
            "single approval publishes after the transaction and succeeds if publishing fails");
        Check(ticket.TrangThai == "CHINH_THUC", "assigned manager approves staff count");
        var row = ticket.ChiTietGhiNhans.Single();
        Check(row.SoSachTaiKiemDem == current && row.SoCon == current - 1 && row.DoiChieuLuc == null, "approval snapshots book without overwriting actual");
        Check(await ledger.GetStockAtTimeAsync(countLoId, countAt) == current, "count does not change ledger balance");
        Check(!await db.SoPhatSinhs.AnyAsync(s => s.PhieuCanCuId == ticket.PhieuId), "count emits no stock movement");
        Check(await StockReconciliation.HasUnresolvedAsync(db, ledger, countLoId), "count mismatch remains unresolved");
        var managerCounts = Attach(new KiemDemController(db, auth, ledger), manager);
        await managerCounts.Reconcile(ticket.PhieuId, default);
        Check(row.DoiChieuLuc == null, "mismatched count cannot be marked reconciled");
        var missing = new PhieuNghiepVu { MaPhieu = "COUNT-MISSING-MOVEMENT", LoId = countLoId, NguoiLapId = "owner",
            LoaiPhieu = "CHAM_SOC", TrangThai = "CHINH_THUC", ChiTietGhiNhans = new List<ChiTietGhiNhan>
            { new() { STT = 1, LoaiGhiNhan = "CHET", SoCon = 1, PhatSinhLuc = countAt.AddMinutes(-1), NoiDung = "Bổ sung chứng từ còn thiếu" } } };
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            db.PhieuNghiepVus.Add(missing); await db.SaveChangesAsync();
            Check((await ledger.PostApprovedPhieuAsync(missing.PhieuId, "owner")).Success, "valid missing movement posts");
            await tx.CommitAsync();
        }
        await managerCounts.Reconcile(ticket.PhieuId, default);
        Check(row.DoiChieuLuc != null && !await StockReconciliation.HasUnresolvedAsync(db, ledger, countLoId), "reconcile succeeds after ledger evidence matches");
        var ownerApprover = Attach(new PhieuNghiepVuController(db, users, ledger, auth, metrics, quotas), owner);
        var balanceBeforeCountFix = await ledger.GetCurrentStockAsync(countLoId);
        async Task<long> CorrectCount(long sourceId, int actual, string code)
        {
            var form = (ViewResult)await ownerApprover.CreateDieuChinh(sourceId);
            var input = (DieuChinhCreateViewModel)form.Model!;
            Check(input.LoaiPhieuGoc == "KIEM_DEM", "count correction form resolves original kind");
            input.MaPhieu = code; input.SoConMoi = actual; input.SoKgMoi = null;
            input.LyDoDieuChinh = "Sửa số kiểm đếm nhập nhầm"; input.XacNhanNgay = true;
            await ownerApprover.CreateDieuChinh(input);
            var request = await db.PhieuNghiepVus.SingleAsync(p => p.MaPhieu == code);
            Check(request.TrangThai == "CHINH_THUC", "owner approves count correction");
            return request.PhieuId;
        }
        var firstCountFix = await CorrectCount(ticket.PhieuId, current - 2, "COUNT-FIX-1");
        Check(await StockReconciliation.HasUnresolvedAsync(db, ledger, countLoId), "correcting count to a mismatch keeps it unresolved");
        await CorrectCount(firstCountFix, current - 1, "COUNT-FIX-2");
        Check(await ledger.GetCurrentStockAsync(countLoId) == balanceBeforeCountFix, "chained count correction never changes stock");
        Check(!await StockReconciliation.HasUnresolvedAsync(db, ledger, countLoId), "corrected count is reconciled when book matches");        var staffApprover = Attach(new PhieuNghiepVuController(db, users, ledger, auth, metrics, quotas), staff);
        Check(await staffApprover.Approve(ticket.PhieuId, null) is ForbidResult, "staff cannot approve counts");

        await counts.Create(new KiemDemCreateViewModel { LoId = countLoId, MaPhieu = "COUNT-BATCH", SoThucTe = current - 1,
            PhatSinhLuc = countAt.AddMinutes(1), PhuongPhap = "Đếm lại từng ô" }, default);
        var batchTicketId = await db.PhieuNghiepVus.Where(p => p.MaPhieu == "COUNT-BATCH").Select(p => p.PhieuId).SingleAsync();
        var invalidCount = new PhieuNghiepVu
        {
            MaPhieu = "COUNT-BATCH-INVALID", LoId = countLoId, NguoiLapId = "staff",
            LoaiPhieu = "KIEM_DEM", TrangThai = "CHO_XAC_NHAN",
            ChiTietGhiNhans = [new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "QUAN_SAT", PhatSinhLuc = countAt }]
        };
        db.PhieuNghiepVus.Add(invalidCount);
        await db.SaveChangesAsync();
        approver.TempData.Clear();
        await approver.BatchApprove([invalidCount.PhieuId, batchTicketId]);
        Check(await db.PhieuNghiepVus.AnyAsync(p => p.PhieuId == invalidCount.PhieuId && p.TrangThai == "CHO_XAC_NHAN" && p.XacNhanLuc == null),
            "posting failure rolls back the approval before processing the next ticket");
        Check(notifications.Attempts == 2 && !notifications.HadActiveTransaction && approver.TempData.ContainsKey("SuccessMessage"),
            "batch approval publishes after the transaction and succeeds if publishing fails");
        Check(await db.PhieuNghiepVus.AnyAsync(p => p.PhieuId == batchTicketId && p.TrangThai == "CHINH_THUC"),
            "batch approval persists when publishing fails");
        Console.WriteLine("PASS: SQL single and batch approval commit before notification and survive publishing failure");

        var report = Attach(new BaoCaoController(db, auth, metrics, quotas, ledger), owner);
        var reportView = (ViewResult)await report.Index("all");
        var baselineReport = (BaoCaoTongHopViewModel)reportView.Model!;
        var item = baselineReport.Items.Single(i => i.LoId == metricLoId);
        var details = Attach(new LoNuoiController(db, users, auth, ledger, null!, metrics), owner);
        Check(await details.Details(metricLoId) is ViewResult, "batch detail loads");
        var home = Attach(new HomeController(db, auth, metrics, quotas, users, NullLogger<HomeController>.Instance), owner);
        var homeView = (ViewResult)await home.Index(ledger);
        var dashboard = (DashboardViewModel)homeView.Model!;
        Check(dashboard.HasRealData, "dashboard query succeeds");
        var homeItem = dashboard.ActiveBatches.Single(i => i.LoId == metricLoId);
        Check(item.SoNgayNuoi == 20 && (int)details.ViewBag.SoNgayNuoi == 20 && homeItem.SoNgayNuoi == 20, "report/detail/dashboard share actual opening date");
        Check(item.AdgGramNgay == 1000 && (decimal?)details.ViewBag.AdgAverage == 1000, "report/detail share full-period measured ADG");
        Check(item.Fcr == (decimal?)details.ViewBag.FcrEstimated, $"report/detail share FCR after corrections (report={item.Fcr}, detail={details.ViewBag.FcrEstimated})");
        Check(item.Fcr == 0.11m && item.FcrThrough == item.NgayCanMauGanNhat && !item.FcrIsFinal,
            "report FCR uses corrected stock at the sample and excludes sales made after it");
        db.PhieuNghiepVus.Add(new PhieuNghiepVu
        {
            MaPhieu = "FCR-FEED-AFTER-SAMPLE", LoId = metricLoId, NguoiLapId = "owner",
            LoaiPhieu = "CHAM_SOC", TrangThai = "CHINH_THUC",
            ChiTietGhiNhans = [new ChiTietGhiNhan
            {
                STT = 1, LoaiGhiNhan = "CAM", SoKg = 45m,
                PhatSinhLuc = item.FcrThrough!.Value.AddMinutes(30)
            }]
        });

        var noOpening = new LoNuoi { MaLo = "LEGACY-FEED-NO-OPENING", DangHoatDong = false };
        noOpening.Chuongs.Add(await db.Chuongs.FirstAsync());
        db.LoNuois.Add(noOpening);
        await db.SaveChangesAsync();
        db.PhieuNghiepVus.Add(new PhieuNghiepVu
        {
            MaPhieu = "FCR-LEGACY-FEED", LoId = noOpening.LoId, NguoiLapId = "owner",
            LoaiPhieu = "CHAM_SOC", TrangThai = "CHINH_THUC",
            ChiTietGhiNhans = [new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAM", SoKg = 123m }]
        });
        await db.SaveChangesAsync();
        var updatedReport = (BaoCaoTongHopViewModel)((ViewResult)await report.Index("all")).Model!;
        Check(updatedReport.TongCamKg == baselineReport.TongCamKg + 168m, "total feed still includes late feed and lô without gain");
        Check(baselineReport.FcrBinhQuanToanTrai.HasValue &&
            updatedReport.FcrBinhQuanToanTrai == baselineReport.FcrBinhQuanToanTrai &&
            updatedReport.TongCamTinhFcrKg == baselineReport.TongCamTinhFcrKg &&
            updatedReport.SoLoTinhFcr == baselineReport.SoLoTinhFcr,
            "farm FCR excludes late feed and feed from lô without a valid FCR");

        var earlyWeigh = new PhieuNghiepVu
        {
            MaPhieu = "CAN-MAU-BEFORE-OPENING", LoId = countLoId, NguoiLapId = "owner",
            LoaiPhieu = "CAN_MAU", TrangThai = "CHINH_THUC",
            ChiTietGhiNhans = [new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAN_MAU", SoCon = 5, SoKg = 250m, PhatSinhLuc = countAt.AddDays(-30) }]
        };
        var validWeigh = new PhieuNghiepVu
        {
            MaPhieu = "CAN-MAU-VALID", LoId = countLoId, NguoiLapId = "owner",
            LoaiPhieu = "CAN_MAU", TrangThai = "CHINH_THUC",
            ChiTietGhiNhans = [new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAN_MAU", SoCon = 5, SoKg = 260m, PhatSinhLuc = countAt }]
        };
        db.PhieuNghiepVus.AddRange(earlyWeigh, validWeigh);
        await db.SaveChangesAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            var (earlyOk, _) = await ledger.PostApprovedPhieuAsync(earlyWeigh.PhieuId, "owner");
            Check(!earlyOk, "sample weighing before opening date must be rejected");
            var (validOk, validErr) = await ledger.PostApprovedPhieuAsync(validWeigh.PhieuId, "owner");
            Check(validOk, validErr ?? "valid sample weighing after opening date must succeed");
            await tx.CommitAsync();
        }

        Console.WriteLine("PASS: SQL count submission/approval/no balance overwrite/reconciliation and dashboard-report-detail metric consistency");
    }
    private static void Check(bool ok, string message) { if (!ok) throw new Exception("FAIL count/metrics SQL: " + message); }
    private sealed class TicketUrlHelper(ActionContext context) : UrlHelper(context)
    {
        public override string Action(UrlActionContext actionContext) => "/PhieuNghiepVu/Details";
    }
    private sealed class FailingNotifications(ApplicationDbContext db) : IRealtimeNotificationService
    {
        public int Attempts { get; private set; }
        public bool HadActiveTransaction { get; private set; }

        public (Guid SubscriptionId, ChannelReader<RealtimeNotificationEvent> Reader) Subscribe(string userId, string role) => throw new NotSupportedException();
        public void Unsubscribe(Guid subscriptionId) => throw new NotSupportedException();

        public void Publish(RealtimeNotificationEvent notification)
        {
            Attempts++;
            HadActiveTransaction |= db.Database.CurrentTransaction != null;
            throw new InvalidOperationException("Simulated notification publishing failure.");
        }
    }
    private sealed class TempProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
    private sealed class NoQuotas : IFeedQuotaService
    {
        public Task<MonthlyFeedQuotaEntry?> GetMonthlyQuotaAsync(long loId, int year, int month) => Task.FromResult<MonthlyFeedQuotaEntry?>(null);
        public Task<Dictionary<long, MonthlyFeedQuotaEntry>> GetAllQuotasForMonthAsync(int year, int month) => Task.FromResult(new Dictionary<long, MonthlyFeedQuotaEntry>());
        public Task SetMonthlyQuotaAsync(long loId, int year, int month, decimal quotaKg, string userId, string updatedBy) => throw new NotSupportedException();
        public Task SetCurrentWeekQuotaAsync(long loId, int year, int month, int weekNumber, decimal weekKg, int baselineStock, string userId, string updatedBy) => throw new NotSupportedException();
        public Task<(bool Success, string? ErrorMessage)> SetWeeklyAllocationsAsync(long loId, int year, int month, decimal a, decimal b, decimal c, decimal d, int stock, string userId, string by) => throw new NotSupportedException();
        public Task<(bool Success, string? ErrorMessage)> SetProposedWeekAllocationAsync(long loId, DateTime month, int week, decimal kg, int baselineStock, string userId, string dividedBy) => throw new NotSupportedException();
        public (decimal DailyCommandKg, bool IsFromWeeklyPlan, int WeekNumber, decimal WeekBudgetKg) ComputeDailyCommand(MonthlyFeedQuotaEntry? e, DateTime d, int stock, decimal fallback) => (fallback, false, 1, 0);
    }
}
