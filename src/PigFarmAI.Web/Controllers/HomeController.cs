using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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
    UserManager<ApplicationUser> userManager,
    ILogger<HomeController> logger) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return RedirectToAction("Users", "Admin");

        var isChuTrai = User.IsInRole(AppRoles.ChuTrai);
        var isQuanLy = User.IsInRole(AppRoles.QuanLy);
        var isNhanVien = User.IsInRole(AppRoles.NhanVien);

        if (!isChuTrai && !isQuanLy && !isNhanVien)
        {
            return View("PendingRole");
        }

        var model = new DashboardViewModel { TyLeSongTrungBinh = 0 };
        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var permitted = await authorization.GetPermittedLoIdsAsync(User);
            var barns = context.Chuongs.AsQueryable();
            if (!User.IsInRole(AppRoles.ChuTrai))
                barns = barns.Where(c => c.LoNuois.Any(l => permitted.Contains(l.LoId)));

            model.TongSoChuong = await barns.CountAsync();
            model.TongSucChua = await barns.SumAsync(c => (int?)c.SucChua) ?? 0;

            var batches = await context.LoNuois.AsNoTracking()
                .Include(l => l.Chuong)
                .Include(l => l.PhanCongs).ThenInclude(p => p.NguoiDung)
                .Where(l => l.DangHoatDong && permitted.Contains(l.LoId))
                .ToListAsync();

            model.SoLoDangNuoi = batches.Count;
            model.ChuongDangDung = batches.Select(l => l.ChuongId).Distinct().Count();

            var pendingTickets = await context.PhieuNghiepVus.AsNoTracking()
                .Where(p => permitted.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
                .Select(p => new { p.LoaiPhieu })
                .ToListAsync();
            model.PhieuChoDuyet = pendingTickets.Count;
            model.DonXuatBanChoDuyet = pendingTickets.Count(p => p.LoaiPhieu == LoaiPhieuConstants.XuatBan);

            model.PhieuTraLaiCanSua = await context.PhieuNghiepVus.CountAsync(p =>
                permitted.Contains(p.LoId) &&
                p.TrangThai == TrangThaiPhieuConstants.TraLai &&
                (User.IsInRole(AppRoles.ChuTrai) || p.NguoiLapId == userId));

            var loIds = batches.Select(b => b.LoId).ToList();
            var ledgerEntries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
                .Include(s => s.PhieuCanCu)
                .Include(s => s.ChiTietNguon)
                .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)
                .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
                .ToListAsync();

            var entriesByLo = ledgerEntries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

            model.TongCamTieuThuKg = loIds.Count == 0
                ? 0m
                : await context.ChiTietGhiNhans.AsNoTracking()
                    .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                             && c.PhieuNghiepVu != null
                             && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                             && loIds.Contains(c.PhieuNghiepVu.LoId))
                    .SumAsync(c => (decimal?)c.SoKg) ?? 0m;

            var today = DateTime.Today;
            var closedTodayLoIds = loIds.Count == 0
                ? new HashSet<long>()
                : (await context.NhatKyNgays.AsNoTracking()
                    .Where(n => loIds.Contains(n.LoId) && n.Ngay == today && n.ChotLuc != null)
                    .Select(n => n.LoId)
                    .ToListAsync()).ToHashSet();

            var quanLyUsers = await userManager.GetUsersInRoleAsync(AppRoles.QuanLy);
            var quanLyIds = quanLyUsers.Select(u => u.Id).ToHashSet();

            var now = DateTime.Now;
            foreach (var batch in batches)
            {
                entriesByLo.TryGetValue(batch.LoId, out var entries);
                entries ??= [];

                int initial = 0;
                int stock = 0;
                foreach (var s in entries)
                {
                    if (s.ChiTietNguon != null)
                    {
                        int count = s.ChiTietNguon.SoCon ?? 0;
                        switch (s.ChiTietNguon.LoaiGhiNhan)
                        {
                            case LoaiGhiNhanConstants.MoDan:
                                initial += count;
                                stock += count;
                                break;
                            case LoaiGhiNhanConstants.Chet:
                            case LoaiGhiNhanConstants.XuatDan:
                                stock -= count;
                                break;
                        }
                    }
                    else if (s.DaoButToan?.ChiTietNguon != null)
                    {
                        int count = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                        switch (s.DaoButToan.ChiTietNguon.LoaiGhiNhan)
                        {
                            case LoaiGhiNhanConstants.MoDan:
                                initial -= count;
                                stock -= count;
                                break;
                            case LoaiGhiNhanConstants.Chet:
                            case LoaiGhiNhanConstants.XuatDan:
                                stock += count;
                                break;
                        }
                    }
                }

                var manager = batch.PhanCongs
                    .Where(p => p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now) && quanLyIds.Contains(p.NguoiDungId))
                    .OrderByDescending(p => p.TuLuc)
                    .FirstOrDefault()?.NguoiDung;

                bool closedToday = closedTodayLoIds.Contains(batch.LoId);
                if (initial > 0 && !closedToday) model.LoChuaChotHomNay++;

                model.ActiveBatches.Add(new ActiveBatchItemViewModel
                {
                    LoId = batch.LoId,
                    MaLo = batch.MaLo,
                    TenChuong = batch.Chuong?.TenChuong ?? "",
                    MaChuong = batch.Chuong?.MaChuong ?? "",
                    NgayBatDau = batch.NgayTao,
                    SoConBanDau = initial,
                    SoConHienTai = stock,
                    DaChotHomNay = closedToday,
                    QuanLyPhuTrach = string.IsNullOrWhiteSpace(manager?.HoTen) ? manager?.UserName ?? "Chưa phân công" : manager.HoTen,
                    TrangThai = initial > 0 ? "Đang nuôi" : "Chờ mở đàn",
                    SucChuaChuong = batch.Chuong?.SucChua ?? 0
                });
                model.TongSoHeoHienTai += stock;
            }

            var initialTotal = model.ActiveBatches.Sum(b => b.SoConBanDau);
            if (initialTotal > 0) model.TyLeSongTrungBinh = Math.Round(100d * model.TongSoHeoHienTai / initialTotal, 1);

            if (model.PhieuTraLaiCanSua > 0)
            {
                model.Alerts.Add(new DashboardAlertViewModel
                {
                    Level = "warning",
                    Title = $"{model.PhieuTraLaiCanSua} phiếu bị trả lại cần chỉnh sửa",
                    Description = "Kiểm tra lý do trả lại, cập nhật số liệu và gửi duyệt lại.",
                    Controller = "PhieuNghiepVu",
                    Action = "Index",
                    ActionText = "Mở danh sách phiếu"
                });
            }

            if (model.LoChuaChotHomNay > 0)
            {
                model.Alerts.Add(new DashboardAlertViewModel
                {
                    Level = "info",
                    Title = $"{model.LoChuaChotHomNay} lô đang nuôi chưa chốt nhật ký hôm nay",
                    Description = "Hoàn tất kiểm tra cám, heo chết và quan sát lâm sàng để chốt ngày.",
                    Controller = "NhatKyNgay",
                    Action = "Index",
                    ActionText = "Theo dõi & chốt ngày"
                });
            }

            if (model.DonXuatBanChoDuyet > 0 && User.IsInRole(AppRoles.ChuTrai))
            {
                model.Alerts.Add(new DashboardAlertViewModel
                {
                    Level = "success",
                    Title = $"{model.DonXuatBanChoDuyet} phiếu xuất bán đang chờ Chủ trại duyệt",
                    Description = "Xác nhận để cập nhật chính thức vào Sổ phát sinh số đàn.",
                    Controller = "PhieuNghiepVu",
                    Action = "PendingApproval",
                    ActionText = "Phê duyệt ngay"
                });
            }

            var logs = await context.LichSuXuLys.AsNoTracking()
                .Include(l => l.NguoiDung)
                .Where(l => (l.Phieu != null && permitted.Contains(l.Phieu.LoId)) || (isChuTrai && l.PhieuId == null))
                .OrderByDescending(l => l.ThoiDiem)
                .Take(6)
                .ToListAsync();

            foreach (var log in logs)
            {
                var (icon, badgeColor) = MapActivityStyle(log.HanhDong);
                model.RecentActivities.Add(new RecentActivityViewModel
                {
                    ThoiGian = log.ThoiDiem,
                    TieuDe = log.HanhDong,
                    MoTa = log.NoiDung ?? "",
                    NguoiThucHien = log.NguoiDung?.HoTen ?? log.NguoiDung?.UserName ?? "Hệ thống",
                    Icon = icon,
                    BadgeColor = badgeColor,
                    LoaiHanhDong = log.HanhDong
                });
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể tải tổng quan trang trại");
            model = new DashboardViewModel { HasRealData = false, TyLeSongTrungBinh = 0 };
        }
        return View(model);
    }

    private static (string Icon, string BadgeColor) MapActivityStyle(string hanhDong) => hanhDong switch
    {
        LichSuHanhDongConstants.PheDuyet or LichSuHanhDongConstants.GhiSo => ("bi-check2-circle", "success"),
        LichSuHanhDongConstants.TraLai => ("bi-arrow-return-left", "warning"),
        LichSuHanhDongConstants.Huy => ("bi-x-circle", "danger"),
        LichSuHanhDongConstants.ChotNgay => ("bi-calendar2-check", "info"),
        LichSuHanhDongConstants.BoChotNgay => ("bi-calendar2-minus", "warning"),
        LichSuHanhDongConstants.CapNhat => ("bi-pencil-square", "info"),
        _ => ("bi-journal-text", "success")
    };

    [AllowAnonymous]
    public IActionResult Privacy() => View();

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
