using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class HomeController(ApplicationDbContext context, ILivestockAuthorizationService authorization,
    ISoPhatSinhService ledger, ILogger<HomeController> logger) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return RedirectToAction("Users", "Admin");
        var model = new DashboardViewModel { TyLeSongTrungBinh = 0 };
        try
        {
            var permitted = await authorization.GetPermittedLoIdsAsync(User);
            var barns = context.Chuongs.AsQueryable();
            if (!User.IsInRole(AppRoles.ChuTrai))
                barns = barns.Where(c => c.LoNuois.Any(l => permitted.Contains(l.LoId)));
            model.TongSoChuong = await barns.CountAsync();
            model.TongSucChua = await barns.SumAsync(c => (int?)c.SucChua) ?? 0;
            var batches = await context.LoNuois.AsNoTracking().Include(l => l.Chuong)
                .Include(l => l.PhanCongs).ThenInclude(p => p.NguoiDung)
                .Where(l => l.DangHoatDong && permitted.Contains(l.LoId)).ToListAsync();
            model.SoLoDangNuoi = batches.Count;
            model.ChuongDangDung = batches.Select(l => l.ChuongId).Distinct().Count();
            model.PhieuChoDuyet = await context.PhieuNghiepVus.CountAsync(p =>
                permitted.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);
            var now = DateTime.Now;
            foreach (var batch in batches)
            {
                var history = await ledger.GetLedgerHistoryAsync(batch.LoId);
                var initial = history.Where(h => h.LoaiBienDong == "Mở đàn (+) ban đầu").Sum(h => h.BienDong);
                var stock = await ledger.GetCurrentStockAsync(batch.LoId);
                var manager = batch.PhanCongs.Where(p => p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                    .OrderByDescending(p => p.TuLuc).FirstOrDefault()?.NguoiDung;
                model.ActiveBatches.Add(new ActiveBatchItemViewModel
                {
                    LoId = batch.LoId, MaLo = batch.MaLo, TenChuong = batch.Chuong?.TenChuong ?? "",
                    MaChuong = batch.Chuong?.MaChuong ?? "", NgayBatDau = batch.NgayTao,
                    SoConBanDau = initial, SoConHienTai = stock,
                    QuanLyPhuTrach = string.IsNullOrWhiteSpace(manager?.HoTen) ? manager?.UserName ?? "Chưa phân công" : manager.HoTen,
                    TrangThai = initial > 0 ? "Đang nuôi" : "Chờ mở đàn", SucChuaChuong = batch.Chuong?.SucChua ?? 0
                });
                model.TongSoHeoHienTai += stock;
            }
            var initialTotal = model.ActiveBatches.Sum(b => b.SoConBanDau);
            if (initialTotal > 0) model.TyLeSongTrungBinh = Math.Round(100d * model.TongSoHeoHienTai / initialTotal, 1);
            var logs = await context.LichSuXuLys.AsNoTracking().Include(l => l.NguoiDung)
                .Where(l => l.Phieu != null && permitted.Contains(l.Phieu.LoId))
                .OrderByDescending(l => l.ThoiDiem).Take(6).ToListAsync();
            foreach (var log in logs)
                model.RecentActivities.Add(new RecentActivityViewModel
                {
                    ThoiGian = log.ThoiDiem, TieuDe = log.HanhDong, MoTa = log.NoiDung ?? "",
                    NguoiThucHien = log.NguoiDung?.HoTen ?? log.NguoiDung?.UserName ?? "",
                    Icon = "bi-journal-check", BadgeColor = "success"
                });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể tải tổng quan trang trại");
            model = new DashboardViewModel { HasRealData = false, TyLeSongTrungBinh = 0 };
        }
        return View(model);
    }

    [AllowAnonymous]
    public IActionResult Privacy() => View();

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}