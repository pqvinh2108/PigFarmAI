using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = $"{AppRoles.ChuTrai},{AppRoles.QuanLy}")]
public class BaoCaoController(
    ApplicationDbContext context,
    ILivestockAuthorizationService authorization,
    ILivestockMetricService metricService,
    IFeedQuotaService feedQuotaService,
    ISoPhatSinhService soPhatSinhService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ExportExcel(string? trangThai, long? loId = null, DateOnly? tuNgay = null, DateOnly? denNgay = null)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();
        if (!ValidateReportDates(tuNgay, denNgay)) return BadRequest("Khoảng ngày không hợp lệ.");
        var report = await BuildReportAsync(trangThai, loId, tuNgay, denNgay);
        return File(BaoCaoExport.Excel(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"BaoCao_PigFarmAI_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(string? trangThai, long? loId = null, DateOnly? tuNgay = null, DateOnly? denNgay = null)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();
        if (!ValidateReportDates(tuNgay, denNgay)) return BadRequest("Khoảng ngày không hợp lệ.");
        var report = await BuildReportAsync(trangThai, loId, tuNgay, denNgay);
        return File(BaoCaoExport.Pdf(report), "application/pdf", $"BaoCao_PigFarmAI_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? trangThai, long? loId = null, DateOnly? tuNgay = null, DateOnly? denNgay = null)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        if (!ValidateReportDates(tuNgay, denNgay))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            var permitted = await authorization.GetPermittedLoIdsAsync(User);
            return View(new BaoCaoTongHopViewModel
            {
                TrangThaiFilter = NormalizeStatus(trangThai), TuNgay = tuNgay, DenNgay = denNgay, LoIdFilter = loId,
                LoOptions = await LoadBatchOptionsAsync(context.LoNuois.AsNoTracking().Where(l => permitted.Contains(l.LoId)))
            });
        }
        var model = await BuildReportAsync(trangThai, loId, tuNgay, denNgay);
        ViewBag.ActiveManagedLoIds = User.IsInRole(AppRoles.ChuTrai)
            ? null
            : (await authorization.GetActiveManagedLoIdsAsync(User)).ToHashSet();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> SetMonthlyFeedQuota(long loId, decimal? quotaKg, bool returnToPlan = false, string? inlineMonth = null)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        var today = DateTime.Today;
        if (inlineMonth != null && inlineMonth != today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture))
            return Conflict(new { message = "Tháng kế hoạch đã thay đổi. Vui lòng tải lại trang." });

        IActionResult Finish(string message, bool saved)
        {
            if (inlineMonth != null)
                return saved ? Ok(new { message, quotaKg = Math.Round(quotaKg!.Value, 1) }) : BadRequest(new { message });
            TempData[saved ? "SuccessMessage" : "ErrorMessage"] = message;
            return returnToPlan ? RedirectToAction("Index", "KeHoachCam", new { loId }) : RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid || quotaKg is null or < 0 or > 1000000m)
            return Finish("Hạn mức cám tháng không hợp lệ.", false);

        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is not { } userId) return Challenge();
        string userName = User.Identity?.Name ?? "Chủ trại";
        if (!await context.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong)) return NotFound();
        try
        {
            await feedQuotaService.SetMonthlyQuotaAsync(loId, today.Year, today.Month, quotaKg.Value, userId, userName);
            return Finish($"Đã cập nhật hạn mức cám tháng {today:MM/yyyy} là {quotaKg:N1} kg.", true);
        }
        catch (InvalidOperationException ex)
        {
            return Finish(ex.Message, false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Finish("Kế hoạch cám vừa được thay đổi. Vui lòng kiểm tra lại hạn mức và phân bổ.", false);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.QuanLy)]
    public async Task<IActionResult> SetWeeklyFeedAllocations(long loId, decimal week1Kg, decimal week2Kg, decimal week3Kg, decimal week4Kg, bool returnToPlan = false)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await authorization.CanManageLoAsync(User, loId)) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Số kg phân bổ tuần không hợp lệ.";
            return (returnToPlan ? RedirectToAction("Index", "KeHoachCam", new { loId }) : RedirectToAction(nameof(Index)));
        }

        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is not { } userId) return Challenge();
        int baselineStock = await soPhatSinhService.GetCurrentStockAsync(loId);
        string userName = User.Identity?.Name ?? "Quản lý";
        var (ok, err) = await feedQuotaService.SetWeeklyAllocationsAsync(
            loId, DateTime.Today.Year, DateTime.Today.Month,
            week1Kg, week2Kg, week3Kg, week4Kg, baselineStock, userId, userName);

        if (ok)
        {
            TempData["SuccessMessage"] = $"Đã phân chia Quỹ cám tháng ra 4 tuần (Tổng: {(week1Kg + week2Kg + week3Kg + week4Kg):N1} kg, nền {baselineStock} con). Hệ thống sẽ tự chia ngày cho nhân viên.";
        }
        else
        {
            TempData["ErrorMessage"] = err ?? "Không thể lưu phân bổ cám 4 tuần.";
        }
        return (returnToPlan ? RedirectToAction("Index", "KeHoachCam", new { loId }) : RedirectToAction(nameof(Index)));
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(string? trangThai, long? loId = null, DateOnly? tuNgay = null, DateOnly? denNgay = null)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();

        if (!ValidateReportDates(tuNgay, denNgay)) return BadRequest("Khoảng ngày không hợp lệ.");
        var model = await BuildReportAsync(trangThai, loId, tuNgay, denNgay);
        var sb = new StringBuilder();
        sb.AppendLine("MaLo,Chuong,TrangThai,NgayTao,NgayMoDan,SoNgayNuoi,TonDauKyCon,MoDanCon,HeoChetCon,XuatBanCon,TonHienTaiCon,TyLeSongPhanTram,TongCamKg,TongXuatBanKg,TrongLuongBinhQuanXuatKg,TrongLuongGiongBQKg,TrongLuongCanMauGanNhatKg,AdgGramNgay,Fcr,DoanhThuVnd,TongChiPhiVnd,LoiNhuanVnd");

        foreach (var item in model.Items)
        {
            var chuongLabel = string.Join(" - ", new[] { item.MaChuong, item.TenChuong }.Where(s => !string.IsNullOrWhiteSpace(s)));
            sb.AppendLine(string.Join(",",
                CsvCell(item.MaLo),
                CsvCell(chuongLabel),
                CsvCell(item.DangHoatDong ? "Đang nuôi" : "Đã kết thúc"),
                CsvCell(item.NgayTao.ToString("yyyy-MM-dd")),
                CsvCell(item.NgayMoDan?.ToString("yyyy-MM-dd") ?? ""),
                item.SoNgayNuoi,
                item.TonDauKy,
                item.SoMoDan,
                item.SoChet,
                item.SoXuatBan,
                item.TonHienTai,
                item.TyLeSong.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                item.TongCamKg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                item.TongKgXuatBan.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                item.TrongLuongBinhQuanXuat.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                item.TrongLuongGiongBinhQuan.HasValue ? item.TrongLuongGiongBinhQuan.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "",
                item.KhoiLuongCanMauGanNhatKg.HasValue ? item.KhoiLuongCanMauGanNhatKg.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "",
                item.AdgGramNgay.HasValue ? item.AdgGramNgay.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "",
                item.Fcr.HasValue ? item.Fcr.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "",
                item.DoanhThu.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                item.TongChiPhi.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                item.LoiNhuan.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            ));
        }

        var bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var bytes = bom.GetBytes(sb.ToString());
        return File(bytes, "text/csv; charset=utf-8", $"BaoCao_PigFarmAI_{DateTime.Now:yyyyMMdd_HHmm}.csv");
    }

    private bool ValidateReportDates(DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (from > to || from > today || to > today)
            ModelState.AddModelError("", "Chọn khoảng ngày hợp lệ, từ ngày không sau đến ngày và không vượt quá hôm nay.");
        return ModelState.IsValid;
    }

    private async Task<BaoCaoTongHopViewModel> BuildReportAsync(string? trangThai, long? loId, DateOnly? tuNgay, DateOnly? denNgay)
    {
        var filter = NormalizeStatus(trangThai);
        var permitted = await authorization.GetPermittedLoIdsAsync(User);
        var permittedBatches = context.LoNuois.AsNoTracking().Where(l => permitted.Contains(l.LoId));
        var query = permittedBatches.Include(l => l.Chuongs).AsQueryable();

        if (loId.HasValue) query = query.Where(l => l.LoId == loId);
        if (filter == "active") query = query.Where(l => l.DangHoatDong);
        else if (filter == "closed") query = query.Where(l => !l.DangHoatDong);

        var batches = await query.OrderByDescending(l => l.DangHoatDong).ThenByDescending(l => l.NgayTao).ToListAsync();
        var loIds = batches.Select(b => b.LoId).ToList();

        var ledgerEntries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
            .Include(s => s.PhieuCanCu)
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
            .ToListAsync();

        var feedEntries = loIds.Count == 0 ? [] : await context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                     && c.PhieuNghiepVu != null
                     && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                     && loIds.Contains(c.PhieuNghiepVu.LoId))
            .Select(c => new { c.PhieuNghiepVu!.LoId, At = c.PhatSinhLuc, Kg = c.SoKg ?? 0m })
            .ToListAsync();
        var feedByLo = feedEntries.ToLookup(c => c.LoId, c => (c.At, c.Kg));

        // Số liệu tài chính theo lô (từ HoSoTaiChinhLos & KhoanChiPhiLos)
        var hoSoByLo = loIds.Count == 0
            ? new Dictionary<long, (decimal TienBan, decimal TienGiong)>()
            : (await context.HoSoTaiChinhLos.AsNoTracking()
                .Where(h => loIds.Contains(h.LoId))
                .Select(h => new { h.LoId, h.TienBanHeo, h.TienGiong })
                .ToListAsync())
                .ToDictionary(x => x.LoId, x => (TienBan: x.TienBanHeo, x.TienGiong));

        var chiPhiByLo = loIds.Count == 0
            ? new Dictionary<long, decimal>()
            : (await context.KhoanChiPhiLos.AsNoTracking()
                .Where(k => loIds.Contains(k.LoId))
                .GroupBy(k => k.LoId)
                .Select(g => new { LoId = g.Key, Tong = g.Sum(x => x.ThanhTien) })
                .ToListAsync())
                .ToDictionary(x => x.LoId, x => x.Tong);

        // Bổ sung truy vấn phiếu Cân mẫu chính thức (lấy lịch sử & cân mẫu gần nhất)
        var canMauRecords = loIds.Count == 0 ? [] : await context.ChiTietGhiNhans.AsNoTracking()
            .Include(c => c.PhieuNghiepVu)
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau
                     && c.PhieuNghiepVu != null
                     && loIds.Contains(c.PhieuNghiepVu.LoId)
                     && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .OrderBy(c => c.PhatSinhLuc)
            .ToListAsync();
        var canMauByLo = canMauRecords.GroupBy(c => c.PhieuNghiepVu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

        var entriesByLo = ledgerEntries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

        var sevenDaysAgo = DateTime.Today.AddDays(-6);
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

        var model = new BaoCaoTongHopViewModel
        {
            TrangThaiFilter = filter, LoIdFilter = loId, TuNgay = tuNgay, DenNgay = denNgay,
            LoOptions = await LoadBatchOptionsAsync(permittedBatches)
        };
        var monthQuotas = await feedQuotaService.GetAllQuotasForMonthAsync(DateTime.Today.Year, DateTime.Today.Month);
        var from = tuNgay?.ToDateTime(TimeOnly.MinValue);
        var cutoff = model.HasDateFilter ? (denNgay?.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today).AddDays(1) : (DateTime?)null;

        decimal totalFarmWeightGain = 0m;
        decimal totalEligibleFeed = 0m;
        int batchesWithFcr = 0;
        decimal totalFarmAdgAccumulated = 0m;
        int batchesWithAdg = 0;

        foreach (var batch in batches)
        {
            entriesByLo.TryGetValue(batch.LoId, out var entries);
            entries ??= [];

            // Resolve reversals before applying the cutoff, even when a correction was entered later.
            var effective = FcrPeriod.GetEffectiveLedgerDetails(entries);
            var through = effective.Where(d => !cutoff.HasValue || d.PhatSinhLuc < cutoff.Value).ToList();
            var feed = feedByLo[batch.LoId].Where(f => !cutoff.HasValue || f.At < cutoff.Value).ToList();
            if (cutoff.HasValue && batch.NgayTao >= cutoff.Value && through.Count == 0 && feed.Count == 0)
                continue;

            var opening = through.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
                .OrderBy(d => d.PhatSinhLuc).ThenBy(d => d.ChiTietId).ToList();
            var deaths = through.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).ToList();
            var sales = through.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).ToList();

            bool InPeriod(DateTime date) => !from.HasValue || date >= from.Value;
            int moDan = opening.Sum(d => d.SoCon ?? 0);
            int xuatBan = sales.Sum(d => d.SoCon ?? 0);
            int ton = moDan - deaths.Sum(d => d.SoCon ?? 0) - xuatBan;
            int moDanTrongKy = opening.Where(d => InPeriod(d.PhatSinhLuc)).Sum(d => d.SoCon ?? 0);
            int chetTrongKy = deaths.Where(d => InPeriod(d.PhatSinhLuc)).Sum(d => d.SoCon ?? 0);
            var salesTrongKy = sales.Where(d => InPeriod(d.PhatSinhLuc)).ToList();
            int xuatTrongKy = salesTrongKy.Sum(d => d.SoCon ?? 0);
            decimal kgXuat = sales.Sum(d => d.SoKg ?? 0m);
            decimal camKg = feed.Where(f => InPeriod(f.At)).Sum(f => f.Kg);

            var ngayMo = opening.FirstOrDefault()?.PhatSinhLuc;
            var asOf = cutoff?.AddDays(-1) ?? DateTime.Today;
            var openAtEnd = batch.DangHoatDong || (cutoff.HasValue && effective.Any(d => d.PhatSinhLuc >= cutoff.Value));
            var lastActivity = through.Max(d => (DateTime?)d.PhatSinhLuc);
            var endRef = openAtEnd ? asOf : (lastActivity?.Date ?? asOf);
            var startRef = (ngayMo ?? batch.NgayTao).Date;
            var soNgay = metricService.CalculateAgeInDays(startRef, endRef);

            decimal? tongKgGiong = opening.Count == 0 ? null : opening.Sum(d => d.SoKg ?? 0m);
            decimal? trongLuongGiongBinhQuan = (tongKgGiong.HasValue && moDan > 0)
                ? Math.Round(tongKgGiong.Value / moDan, 1)
                : null;
            var openingDetailId = opening.FirstOrDefault()?.ChiTietId;
            DateTime? duKienXuatBan = openingDetailId.HasValue
                ? entries.FirstOrDefault(s => s.ChiTietNguonId == openingDetailId)?.PhieuCanCu?.DuKienLuc
                : null;

            // Xử lý dữ liệu Cân mẫu
            canMauByLo.TryGetValue(batch.LoId, out var canMauList);
            canMauList = canMauList?.Where(c => !cutoff.HasValue || c.PhatSinhLuc < cutoff.Value).ToList() ?? [];
            var canMauGanNhat = canMauList.OrderByDescending(c => c.PhatSinhLuc).ThenByDescending(c => c.ChiTietId).FirstOrDefault();
            decimal? kgCanMauGanNhat = (canMauGanNhat != null && canMauGanNhat.SoKg.HasValue && canMauGanNhat.SoCon > 0)
                ? Math.Round(canMauGanNhat.SoKg.Value / canMauGanNhat.SoCon.Value, 1)
                : null;
            DateTime? ngayCanMauGanNhat = canMauGanNhat?.PhatSinhLuc;

            // Xác định trọng lượng bình quân hiện tại (thống nhất qua ILivestockMetricService)
            decimal? trongLuongHienTai = kgCanMauGanNhat;
            if (!trongLuongHienTai.HasValue)
            {
                if (openAtEnd && soNgay > 0)
                {
                    trongLuongHienTai = metricService.EstimateCurrentWeightKg(null, trongLuongGiongBinhQuan, soNgay, moDan);
                }
                else if (!openAtEnd && xuatBan > 0 && kgXuat > 0)
                {
                    trongLuongHienTai = Math.Round(kgXuat / xuatBan, 1);
                }
                else
                {
                    trongLuongHienTai = trongLuongGiongBinhQuan;
                }
            }

            // Tính toán ADG (gam/con/ngày)
            decimal? adg = null;
            if (kgCanMauGanNhat.HasValue && trongLuongGiongBinhQuan.HasValue && canMauGanNhat != null)
            {
                int daysBetween = Math.Max(1, (canMauGanNhat.PhatSinhLuc.Date - startRef).Days);
                adg = metricService.CalculateAdgGramPerDay(kgCanMauGanNhat.Value, trongLuongGiongBinhQuan.Value, daysBetween);
            }
            else if (!openAtEnd && xuatBan > 0 && soNgay > 0 && trongLuongHienTai.HasValue && trongLuongGiongBinhQuan.HasValue)
            {
                adg = metricService.CalculateAdgGramPerDay(trongLuongHienTai.Value, trongLuongGiongBinhQuan.Value, soNgay);
            }

            if (adg.HasValue)
            {
                totalFarmAdgAccumulated += adg.Value;
                batchesWithAdg++;
            }

            var fcr = FcrPeriod.CalculateFromEffectiveDetails(openAtEnd, through, feed,
                canMauList.OrderByDescending(c => c.PhatSinhLuc).ThenByDescending(c => c.ChiTietId)
                    .FirstOrDefault(c => c.SoCon > 0 && c.SoKg > 0));
            if (fcr != null)
            {
                totalFarmWeightGain += fcr.GainKg;
                totalEligibleFeed += fcr.FeedKg;
                batchesWithFcr++;
            }

            var camTuanThucTe = feed.Where(f => f.At >= sevenDaysAgo).Sum(f => f.Kg);
            var camThangDaDung = feed.Where(f => f.At >= monthStart).Sum(f => f.Kg);
            decimal camTuanDinhMuc = batch.DangHoatDong && ton > 0
                ? Math.Round(metricService.CalculateSuggestedDailyFeedKg(ton, soNgay) * 7m, 1)
                : 0m;
            decimal hanMucThang = monthQuotas.TryGetValue(batch.LoId, out var qEntry)
                ? qEntry.QuotaKg
                : metricService.CalculateDefaultMonthlyQuotaKg(ton, soNgay);

            var row = new BaoCaoLoItemViewModel
            {
                LoId = batch.LoId,
                MaLo = batch.MaLo,
                MaChuong = batch.MaCacChuong,
                TenChuong = batch.TenCacChuong,
                DangHoatDong = batch.DangHoatDong,
                NgayTao = batch.NgayTao,
                NgayMoDan = ngayMo,
                SoNgayNuoi = soNgay,
                SoMoDan = moDanTrongKy,
                SoChet = chetTrongKy,
                SoXuatBan = xuatTrongKy,
                TonHienTai = ton,
                TonDauKy = ton - moDanTrongKy + chetTrongKy + xuatTrongKy,
                SoMoDanLuyKe = moDan,
                SoXuatBanLuyKe = xuatBan,
                TongCamKg = camKg,
                TongKgXuatBan = salesTrongKy.Sum(d => d.SoKg ?? 0m),
                CamTuanThucTeKg = camTuanThucTe,
                CamTuanDinhMucKg = camTuanDinhMuc,
                HanMucCamThangKg = hanMucThang,
                CamDaDungTrongThangKg = camThangDaDung,
                Week1Kg = qEntry?.Week1Kg ?? 0m,
                Week2Kg = qEntry?.Week2Kg ?? 0m,
                Week3Kg = qEntry?.Week3Kg ?? 0m,
                Week4Kg = qEntry?.Week4Kg ?? 0m,

                // Chỉ số chuyên sâu Giai đoạn 4
                TongKgGiong = tongKgGiong,
                TrongLuongGiongBinhQuan = trongLuongGiongBinhQuan,
                KhoiLuongCanMauGanNhatKg = kgCanMauGanNhat,
                NgayCanMauGanNhat = ngayCanMauGanNhat,
                TrongLuongHienTaiBinhQuan = trongLuongHienTai,
                AdgGramNgay = adg,
                Fcr = fcr?.Value,
                FcrThrough = fcr?.Through,
                FcrIsFinal = fcr?.IsFinal == true,
                DuKienXuatBan = duKienXuatBan,
                DoanhThu = hoSoByLo.TryGetValue(batch.LoId, out var finHoSo) ? finHoSo.TienBan : 0m,
                TongChiPhi = (hoSoByLo.TryGetValue(batch.LoId, out var finHoSo2) ? finHoSo2.TienGiong : 0m)
                             + (chiPhiByLo.TryGetValue(batch.LoId, out var finChi) ? finChi : 0m)
            };
            model.Items.Add(row);

            model.TongMoDan += row.SoMoDan;
            model.TongChet += row.SoChet;
            model.TongXuatBan += row.SoXuatBan;
            model.TongTonHienTai += row.TonHienTai;
            model.TongCamKg += row.TongCamKg;
            model.TongKgXuatBan += row.TongKgXuatBan;
            model.TongDoanhThu += row.DoanhThu;
            model.TongChiPhi += row.TongChiPhi;
            if (row.HasFinancialData) model.SoLoCoTaiChinh++;
        }

        model.TongSoLo = model.Items.Count;
        model.TongKgTangTrong = totalFarmWeightGain > 0 ? totalFarmWeightGain : null;
        model.TongCamTinhFcrKg = totalEligibleFeed;
        model.SoLoTinhFcr = batchesWithFcr;
        model.SoLoTinhAdg = batchesWithAdg;
        if (batchesWithFcr > 0)
        {
            model.FcrBinhQuanToanTrai = Math.Round(totalEligibleFeed / totalFarmWeightGain, 2);
        }
        if (batchesWithAdg > 0)
        {
            model.AdgBinhQuanToanTrai = Math.Round(totalFarmAdgAccumulated / batchesWithAdg, 0);
        }

        return model;
    }

    private static string NormalizeStatus(string? value)
    {
        var status = value?.Trim().ToLowerInvariant();
        return status is "active" or "closed" ? status : "all";
    }

    private static async Task<List<(long Id, string Code)>> LoadBatchOptionsAsync(
        IQueryable<PigFarmAI.Web.Models.Entities.LoNuoi> permitted)
    {
        var rows = await permitted.OrderBy(l => l.MaLo).Select(l => new { l.LoId, l.MaLo }).ToListAsync();
        return rows.Select(l => (l.LoId, l.MaLo)).ToList();
    }

    private static string CsvCell(string? value)
    {
        var text = value ?? "";
        if (text.Length > 0 && (text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@'))
            text = "'" + text;
        if (text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        return text;
    }
}
