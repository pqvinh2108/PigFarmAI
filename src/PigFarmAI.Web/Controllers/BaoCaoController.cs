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
    ILivestockAuthorizationService authorization) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? trangThai)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var model = await BuildReportAsync(trangThai);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(string? trangThai)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var model = await BuildReportAsync(trangThai);
        var sb = new StringBuilder();
        sb.AppendLine("MaLo,Chuong,TrangThai,NgayTao,NgayMoDan,SoNgayNuoi,MoDanCon,HeoChetCon,XuatBanCon,TonHienTaiCon,TyLeSongPhanTram,TongCamKg,TongXuatBanKg,TrongLuongBinhQuanXuatKg");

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
                item.TrongLuongBinhQuanXuat.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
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

        var entriesByLo = ledgerEntries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());
        var model = new BaoCaoTongHopViewModel { TrangThaiFilter = filter };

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
            var startRef = (ngayMo ?? batch.NgayTao).Date;
            var soNgay = Math.Max(0, (endRef - startRef).Days);
            camByLo.TryGetValue(batch.LoId, out var camKg);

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
                TongKgXuatBan = kgXuat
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

