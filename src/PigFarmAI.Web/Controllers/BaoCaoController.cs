using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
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
    public async Task<IActionResult> Index(string? trangThai)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var model = await BuildReportAsync(trangThai);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> SetMonthlyFeedQuota(long loId, decimal quotaKg)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (quotaKg < 0 || quotaKg > 1000000m)
        {
            TempData["ErrorMessage"] = "Hạn mức cám tháng không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        string userName = User.Identity?.Name ?? "Chủ trại";
        await feedQuotaService.SetMonthlyQuotaAsync(loId, DateTime.Today.Year, DateTime.Today.Month, quotaKg, userName);
        TempData["SuccessMessage"] = $"Đã cập nhật hạn mức cám tháng {DateTime.Today:MM/yyyy} là {quotaKg:N1} kg.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetWeeklyFeedAllocations(long loId, decimal week1Kg, decimal week2Kg, decimal week3Kg, decimal week4Kg)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await authorization.CanManageLoAsync(User, loId)) return Forbid();

        int baselineStock = await soPhatSinhService.GetCurrentStockAsync(loId);
        string userName = User.Identity?.Name ?? "Quản lý";
        var (ok, err) = await feedQuotaService.SetWeeklyAllocationsAsync(
            loId, DateTime.Today.Year, DateTime.Today.Month,
            week1Kg, week2Kg, week3Kg, week4Kg, baselineStock, userName);

        if (ok)
        {
            TempData["SuccessMessage"] = $"Đã phân chia Quỹ cám tháng ra 4 tuần (Tổng: {(week1Kg + week2Kg + week3Kg + week4Kg):N1} kg, nền {baselineStock} con). Hệ thống sẽ tự chia ngày cho nhân viên.";
        }
        else
        {
            TempData["ErrorMessage"] = err ?? "Không thể lưu phân bổ cám 4 tuần.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(string? trangThai)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var model = await BuildReportAsync(trangThai);
        var sb = new StringBuilder();
        sb.AppendLine("MaLo,Chuong,TrangThai,NgayTao,NgayMoDan,SoNgayNuoi,MoDanCon,HeoChetCon,XuatBanCon,TonHienTaiCon,TyLeSongPhanTram,TongCamKg,TongXuatBanKg,TrongLuongBinhQuanXuatKg,TrongLuongGiongBQKg,TrongLuongCanMauGanNhatKg,AdgGramNgay,Fcr");

        foreach (var item in model.Items)
        {
            sb.AppendLine(string.Join(",",
                CsvCell(item.MaLo),
                CsvCell($"{item.MaChuong} - {item.TenChuong}"),
                CsvCell(item.DangHoatDong ? "Đang nuôi" : "Đã kết thúc"),
                CsvCell(item.NgayTao.ToString("yyyy-MM-dd")),
                CsvCell(item.NgayMoDan?.ToString("yyyy-MM-dd") ?? ""),
                item.SoNgayNuoi,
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
                item.Fcr.HasValue ? item.Fcr.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : ""
            ));
        }

        var bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var bytes = bom.GetBytes(sb.ToString());
        return File(bytes, "text/csv; charset=utf-8", $"BaoCao_PigFarmAI_{DateTime.Now:yyyyMMdd_HHmm}.csv");
    }

    private async Task<BaoCaoTongHopViewModel> BuildReportAsync(string? trangThai)
    {
        var filter = string.IsNullOrWhiteSpace(trangThai) ? "all" : trangThai.Trim().ToLowerInvariant();
        if (filter != "active" && filter != "closed") filter = "all";

        var permitted = await authorization.GetPermittedLoIdsAsync(User);
        var query = context.LoNuois.AsNoTracking()
            .Include(l => l.Chuong)
            .Where(l => permitted.Contains(l.LoId));

        if (filter == "active") query = query.Where(l => l.DangHoatDong);
        else if (filter == "closed") query = query.Where(l => !l.DangHoatDong);

        var batches = await query.OrderByDescending(l => l.DangHoatDong).ThenByDescending(l => l.NgayTao).ToListAsync();
        var loIds = batches.Select(b => b.LoId).ToList();

        var ledgerEntries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
            .Include(s => s.PhieuCanCu)
            .Include(s => s.ChiTietNguon)
            .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)
            .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
            .ToListAsync();

        var camByLo = loIds.Count == 0
            ? new Dictionary<long, decimal>()
            : await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                         && loIds.Contains(c.PhieuNghiepVu.LoId))
                .GroupBy(c => c.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, TotalKg = g.Sum(x => x.SoKg ?? 0m) })
                .ToDictionaryAsync(x => x.LoId, x => x.TotalKg);

        // Bổ sung truy vấn phiếu Mở lô chính thức (lấy khối lượng heo giống & ngày dự kiến xuất)
        var moLoTickets = loIds.Count == 0 ? [] : await context.PhieuNghiepVus.AsNoTracking()
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => loIds.Contains(p.LoId)
                     && (p.LoaiPhieu == LoaiPhieuConstants.MoLo || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)))
                     && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .ToListAsync();
        var moLoByLo = moLoTickets.GroupBy(p => p.LoId).ToDictionary(g => g.Key, g => g.OrderBy(p => p.TaoLuc).First());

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

        var weeklyCamByLo = loIds.Count == 0
            ? new Dictionary<long, decimal>()
            : await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                         && loIds.Contains(c.PhieuNghiepVu.LoId)
                         && c.PhatSinhLuc >= sevenDaysAgo)
                .GroupBy(c => c.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, TotalKg = g.Sum(x => x.SoKg ?? 0m) })
                .ToDictionaryAsync(x => x.LoId, x => x.TotalKg);

        var monthlyCamByLo = loIds.Count == 0
            ? new Dictionary<long, decimal>()
            : await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                         && loIds.Contains(c.PhieuNghiepVu.LoId)
                         && c.PhatSinhLuc >= monthStart)
                .GroupBy(c => c.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, TotalKg = g.Sum(x => x.SoKg ?? 0m) })
                .ToDictionaryAsync(x => x.LoId, x => x.TotalKg);

        var monthQuotas = await feedQuotaService.GetAllQuotasForMonthAsync(DateTime.Today.Year, DateTime.Today.Month);
        var model = new BaoCaoTongHopViewModel { TrangThaiFilter = filter };

        decimal totalFarmWeightGain = 0m;
        decimal totalFarmAdgAccumulated = 0m;
        int batchesWithAdg = 0;

        foreach (var batch in batches)
        {
            entriesByLo.TryGetValue(batch.LoId, out var entries);
            entries ??= [];

            int moDan = 0, chet = 0, xuatBan = 0, ton = 0;
            decimal kgXuat = 0m;
            DateTime? ngayMo = null;
            DateTime? lastActivity = null;

            foreach (var s in entries)
            {
                if (s.ChiTietNguon != null)
                {
                    int soCon = s.ChiTietNguon.SoCon ?? 0;
                    switch (s.ChiTietNguon.LoaiGhiNhan)
                    {
                        case LoaiGhiNhanConstants.MoDan:
                            moDan += soCon;
                            ton += soCon;
                            if (!ngayMo.HasValue || s.ChiTietNguon.PhatSinhLuc < ngayMo.Value)
                                ngayMo = s.ChiTietNguon.PhatSinhLuc;
                            break;
                        case LoaiGhiNhanConstants.Chet:
                            chet += soCon;
                            ton -= soCon;
                            break;
                        case LoaiGhiNhanConstants.XuatDan:
                            xuatBan += soCon;
                            ton -= soCon;
                            kgXuat += s.ChiTietNguon.SoKg ?? 0m;
                            break;
                    }
                    if (!lastActivity.HasValue || s.ChiTietNguon.PhatSinhLuc > lastActivity.Value)
                        lastActivity = s.ChiTietNguon.PhatSinhLuc;
                }
                else if (s.DaoButToan?.ChiTietNguon != null)
                {
                    int soCon = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                    switch (s.DaoButToan.ChiTietNguon.LoaiGhiNhan)
                    {
                        case LoaiGhiNhanConstants.MoDan:
                            moDan -= soCon;
                            ton -= soCon;
                            break;
                        case LoaiGhiNhanConstants.Chet:
                            chet -= soCon;
                            ton += soCon;
                            break;
                        case LoaiGhiNhanConstants.XuatDan:
                            xuatBan -= soCon;
                            ton += soCon;
                            kgXuat -= s.DaoButToan.ChiTietNguon.SoKg ?? 0m;
                            break;
                    }
                }
            }

            var endRef = batch.DangHoatDong ? DateTime.Today : (lastActivity?.Date ?? DateTime.Today);
            moLoByLo.TryGetValue(batch.LoId, out var effectiveOpening);
            var effectiveOpeningAt = effectiveOpening?.ChiTietGhiNhans.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Select(d => (DateTime?)d.PhatSinhLuc).Min();
            var startRef = (effectiveOpeningAt ?? ngayMo ?? batch.NgayTao).Date;
            var soNgay = metricService.CalculateAgeInDays(startRef, endRef);
            camByLo.TryGetValue(batch.LoId, out var camKg);

            // Xử lý dữ liệu Giống & Mở lô
            moLoByLo.TryGetValue(batch.LoId, out var phieuMoLo);
            decimal? tongKgGiong = phieuMoLo?.ChiTietGhiNhans
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
                .Sum(c => c.SoKg);
            decimal? trongLuongGiongBinhQuan = (tongKgGiong.HasValue && moDan > 0)
                ? Math.Round(tongKgGiong.Value / moDan, 1)
                : null;
            DateTime? duKienXuatBan = phieuMoLo?.DuKienLuc;

            // Xử lý dữ liệu Cân mẫu
            canMauByLo.TryGetValue(batch.LoId, out var canMauList);
            canMauList ??= [];
            var canMauGanNhat = canMauList.OrderByDescending(c => c.PhatSinhLuc).FirstOrDefault();
            decimal? kgCanMauGanNhat = (canMauGanNhat != null && canMauGanNhat.SoKg.HasValue && canMauGanNhat.SoCon > 0)
                ? Math.Round(canMauGanNhat.SoKg.Value / canMauGanNhat.SoCon.Value, 1)
                : null;
            DateTime? ngayCanMauGanNhat = canMauGanNhat?.PhatSinhLuc;

            // Xác định trọng lượng bình quân hiện tại (thống nhất qua ILivestockMetricService)
            decimal? trongLuongHienTai = kgCanMauGanNhat;
            if (!trongLuongHienTai.HasValue)
            {
                if (batch.DangHoatDong && soNgay > 0)
                {
                    trongLuongHienTai = metricService.EstimateCurrentWeightKg(null, trongLuongGiongBinhQuan, soNgay, moDan);
                }
                else if (!batch.DangHoatDong && xuatBan > 0 && kgXuat > 0)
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
            else if (!batch.DangHoatDong && xuatBan > 0 && soNgay > 0 && trongLuongHienTai.HasValue && trongLuongGiongBinhQuan.HasValue)
            {
                adg = metricService.CalculateAdgGramPerDay(trongLuongHienTai.Value, trongLuongGiongBinhQuan.Value, soNgay);
            }

            if (adg.HasValue)
            {
                totalFarmAdgAccumulated += adg.Value;
                batchesWithAdg++;
            }

            // Tính toán FCR = Tổng cám / Tổng kg tăng trọng (thống nhất qua ILivestockMetricService)
            decimal? fcr = metricService.CalculateFcr(camKg, ton, trongLuongHienTai, trongLuongGiongBinhQuan, kgXuat, moDan);
            decimal baseWeight = trongLuongGiongBinhQuan ?? LivestockMetricService.DefaultStarterWeightKg;
            decimal kgTangTrongHienTai = (ton * (trongLuongHienTai ?? baseWeight)) + kgXuat - (moDan * baseWeight);
            if (kgTangTrongHienTai > 0 && camKg > 0)
            {
                totalFarmWeightGain += kgTangTrongHienTai;
            }

            weeklyCamByLo.TryGetValue(batch.LoId, out var camTuanThucTe);
            monthlyCamByLo.TryGetValue(batch.LoId, out var camThangDaDung);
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
                MaChuong = batch.Chuong?.MaChuong ?? "",
                TenChuong = batch.Chuong?.TenChuong ?? "",
                DangHoatDong = batch.DangHoatDong,
                NgayTao = batch.NgayTao,
                NgayMoDan = ngayMo,
                SoNgayNuoi = soNgay,
                SoMoDan = moDan,
                SoChet = chet,
                SoXuatBan = xuatBan,
                TonHienTai = ton,
                TongCamKg = camKg,
                TongKgXuatBan = kgXuat,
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
                Fcr = fcr,
                DuKienXuatBan = duKienXuatBan
            };
            model.Items.Add(row);

            model.TongMoDan += row.SoMoDan;
            model.TongChet += row.SoChet;
            model.TongXuatBan += row.SoXuatBan;
            model.TongTonHienTai += row.TonHienTai;
            model.TongCamKg += row.TongCamKg;
            model.TongKgXuatBan += row.TongKgXuatBan;
        }

        model.TongSoLo = model.Items.Count;
        model.TongKgTangTrong = totalFarmWeightGain > 0 ? totalFarmWeightGain : null;
        if (totalFarmWeightGain > 0 && model.TongCamKg > 0)
        {
            model.FcrBinhQuanToanTrai = Math.Round(model.TongCamKg / totalFarmWeightGain, 2);
        }
        if (batchesWithAdg > 0)
        {
            model.AdgBinhQuanToanTrai = Math.Round(totalFarmAdgAccumulated / batchesWithAdg, 0);
        }

        return model;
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
