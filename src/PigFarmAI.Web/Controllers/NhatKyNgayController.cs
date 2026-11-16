using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class NhatKyNgayController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ISoPhatSinhService _soPhatSinhService;

    public NhatKyNgayController(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager,
        ILivestockAuthorizationService authService,
        ISoPhatSinhService soPhatSinhService)
    {
        _context = context;
        _userManager = userManager;
        _authService = authService;
        _soPhatSinhService = soPhatSinhService;
    }

    // GET: NhatKyNgay?loId=5&tab=history
    public async Task<IActionResult> Index(long? loId, string? tab = null)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Kiểm tra quyền truy cập lô trực tiếp bằng URL
        if (loId.HasValue)
        {
            var canAccess = await _authService.CanAccessLoAsync(User, loId.Value);
            if (!canAccess) return Forbid();
        }

        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuong).Where(l => l.DangHoatDong);
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.OrderByDescending(l => l.NgayTao).ToListAsync();
        ViewBag.LoList = loList;

        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsNhanVien = isNhanVien;

        bool explicitLoId = loId.HasValue;

        if (!loId.HasValue && loList.Any())
        {
            loId = loList.First().LoId;
        }

        if (!loId.HasValue)
        {
            ViewBag.TongLoTheoDoi = 0;
            ViewBag.SoLoHoanThanhChecklist = 0;
            ViewBag.SoPhieuChoDuyet = 0;
            ViewBag.UnclosedYesterdayNhatKys = new List<NhatKyNgay>();
            ViewBag.ActiveTab = string.Equals(tab, "history", StringComparison.OrdinalIgnoreCase) ? "history" : "checklist";
            return View(new List<NhatKyNgayViewModel>());
        }

        var selectedLo = loList.FirstOrDefault(l => l.LoId == loId.Value);
        ViewBag.SelectedLo = selectedLo;

        // Tự động đảm bảo ngày hôm nay có một dòng theo dõi NhatKyNgay cho tất cả các lô hoạt động
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var existingTodayLoIds = await _context.NhatKyNgays
            .Where(n => n.Ngay == today)
            .Select(n => n.LoId)
            .ToListAsync();

        bool addedNew = false;
        foreach (var l in loList)
        {
            if (!existingTodayLoIds.Contains(l.LoId))
            {
                _context.NhatKyNgays.Add(new NhatKyNgay
                {
                    LoId = l.LoId,
                    Ngay = today,
                    DaKiemTraCam = false,
                    DaKiemTraChet = false,
                    DaKiemTraQuanSat = false
                });
                addedNew = true;
            }
        }
        if (addedNew)
        {
            await _context.SaveChangesAsync();
        }

        // Bổ sung: Bảng Checklist & Giám sát tiến độ công việc hàng ngày hôm nay (Mục 14)
        var todayNhatKys = await _context.NhatKyNgays
            .Include(n => n.LoNuoi).ThenInclude(l => l!.Chuong)
            .Include(n => n.NguoiChot)
            .Where(n => n.Ngay == today)
            .ToListAsync();

        var todayTickets = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= today && c.PhatSinhLuc < tomorrow) && p.TrangThai != TrangThaiPhieuConstants.Huy)
            .ToListAsync();

        var dailyChecklist = new List<CongViecHangNgayItemViewModel>();
        foreach (var l in loList)
        {
            var nk = todayNhatKys.FirstOrDefault(n => n.LoId == l.LoId);
            var batchTickets = todayTickets.Where(p => p.LoId == l.LoId).ToList();

            var approvedCamPhieu = batchTickets.FirstOrDefault(p => p.LoaiPhieu == LoaiPhieuConstants.ChamSoc && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam && (c.SoKg ?? 0) > 0));
            var pendingCamPhieu = batchTickets.FirstOrDefault(p => p.LoaiPhieu == LoaiPhieuConstants.ChamSoc && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam && (c.SoKg ?? 0) > 0));

            var deadDetails = batchTickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .SelectMany(p => p.ChiTietGhiNhans)
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && (c.SoCon ?? 0) > 0)
                .ToList();

            var quanSatDetails = batchTickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .SelectMany(p => p.ChiTietGhiNhans)
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat && !string.IsNullOrWhiteSpace(c.NoiDung))
                .ToList();

            var canMauPhieu = batchTickets.FirstOrDefault(p => p.LoaiPhieu == LoaiPhieuConstants.CanMau && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);
            var cmDetail = canMauPhieu?.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau);

            int currentStock = await _soPhatSinhService.GetCurrentStockAsync(l.LoId);

            var item = new CongViecHangNgayItemViewModel
            {
                LoId = l.LoId,
                MaLo = l.MaLo,
                TenChuong = l.Chuong?.TenChuong ?? "",
                SoDanHienTai = currentStock,
                NhatKyId = nk?.NhatKyId ?? 0,
                Ngay = today,
                DaCapCam = nk?.DaKiemTraCam == true || approvedCamPhieu != null,
                SoKgCamDaCap = approvedCamPhieu?.ChiTietGhiNhans.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg),
                TrangThaiCam = approvedCamPhieu != null ? "DA_CAP" : (pendingCamPhieu != null ? "CHO_DUYET" : "CHUA_GHI"),
                DaKiemTraChet = nk?.DaKiemTraChet == true || deadDetails.Any(),
                SoConChetTrongNgay = deadDetails.Sum(c => c.SoCon ?? 0),
                TrangThaiChet = deadDetails.Any() ? "CO_CHET" : (nk?.DaKiemTraChet == true ? "DA_KIEM_TRA" : "CHUA_KIEM_TRA"),
                DaQuanSat = nk?.DaKiemTraQuanSat == true || quanSatDetails.Any(),
                BieuHienQuanSat = quanSatDetails.FirstOrDefault()?.NoiDung,
                TrangThaiQuanSat = quanSatDetails.Any() ? "CO_GHI_NHAN" : (nk?.DaKiemTraQuanSat == true ? "BINH_THUONG" : "CHUA_GHI"),
                DaCanMauHomNay = canMauPhieu != null,
                TrongLuongMauHomNay = (cmDetail?.SoCon > 0 && cmDetail.SoKg.HasValue) ? Math.Round(cmDetail.SoKg.Value / cmDetail.SoCon.Value, 2) : null,
                DaChotNgay = nk?.ChotLuc != null,
                NguoiChot = nk?.NguoiChot != null ? (!string.IsNullOrEmpty(nk.NguoiChot.HoTen) ? nk.NguoiChot.HoTen : nk.NguoiChot.UserName) : null,
                ChotLuc = nk?.ChotLuc
            };

            dailyChecklist.Add(item);
        }
        ViewBag.DailyChecklist = dailyChecklist;

        var activeLoIds = loList.Select(l => l.LoId).ToList();
        ViewBag.TongLoTheoDoi = dailyChecklist.Count;
        ViewBag.SoLoHoanThanhChecklist = dailyChecklist.Count(c => c.TyLeHoanThanh >= 100 || c.DaChotNgay);
        ViewBag.SoPhieuChoDuyet = await _context.PhieuNghiepVus
            .CountAsync(p => activeLoIds.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

        var yesterday = today.AddDays(-1);
        var unclosedYesterdayNhatKys = await _context.NhatKyNgays
            .Include(n => n.LoNuoi).ThenInclude(l => l!.Chuong)
            .Where(n => activeLoIds.Contains(n.LoId) && n.Ngay == yesterday && n.ChotLuc == null)
            .ToListAsync();
        ViewBag.UnclosedYesterdayNhatKys = unclosedYesterdayNhatKys;

        bool autoOpenHistory = string.Equals(tab, "history", StringComparison.OrdinalIgnoreCase)
            || (explicitLoId && unclosedYesterdayNhatKys.Any(n => n.LoId == loId.Value));
        ViewBag.ActiveTab = autoOpenHistory ? "history" : "checklist";

        // Tải lịch sử nhật ký của lô được chọn
        var rawNhatKys = await _context.NhatKyNgays
            .Include(n => n.NguoiChot)
            .Include(n => n.LoNuoi)
                .ThenInclude(l => l!.Chuong)
            .Where(n => n.LoId == loId.Value)
            .OrderByDescending(n => n.Ngay)
            .Take(30)
            .ToListAsync();

        var nhatKyDates = rawNhatKys.Select(n => n.Ngay).ToList();
        var ticketsInSelectedLo = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == loId.Value && p.LoaiPhieu == LoaiPhieuConstants.ChamSoc && p.TrangThai != TrangThaiPhieuConstants.Huy)
            .ToListAsync();

        var nhatKys = rawNhatKys.Select(n =>
        {
            var nextD = n.Ngay.AddDays(1);
            var dayTickets = ticketsInSelectedLo
                .Where(p => p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam && (c.SoKg ?? 0) > 0 && c.PhatSinhLuc >= n.Ngay && c.PhatSinhLuc < nextD))
                .ToList();

            return new NhatKyNgayViewModel
            {
                NhatKyId = n.NhatKyId,
                LoId = n.LoId,
                MaLo = n.LoNuoi != null ? n.LoNuoi.MaLo : "",
                TenChuong = n.LoNuoi != null && n.LoNuoi.Chuong != null ? n.LoNuoi.Chuong.TenChuong : "",
                Ngay = n.Ngay,
                DaKiemTraCam = n.DaKiemTraCam,
                DaKiemTraChet = n.DaKiemTraChet,
                DaKiemTraQuanSat = n.DaKiemTraQuanSat,
                NguoiChot = n.NguoiChot != null ? (!string.IsNullOrEmpty(n.NguoiChot.HoTen) ? n.NguoiChot.HoTen : n.NguoiChot.UserName) : "",
                ChotLuc = n.ChotLuc,
                GhiChu = n.GhiChu,
                CoPhieuCamChoDuyet = dayTickets.Any(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan),
                CoPhieuCamChinhThuc = dayTickets.Any(p => p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            };
        }).ToList();

        return View(nhatKys);
    }

    // POST: NhatKyNgay/XacNhanKiemTra
    // Phân biệt rõ: "Chưa ghi" với "Đã kiểm tra không có phát sinh" (không tự biến dữ liệu thiếu thành 0)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> XacNhanKiemTra(long nhatKyId, string loaiKiemTra)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var nhatKy = await _context.NhatKyNgays.FindAsync(nhatKyId);
        if (nhatKy == null) return NotFound();

        var canManage = await _authService.CanManageLoAsync(User, nhatKy.LoId);
        if (!canManage) return Forbid();

        if (nhatKy.ChotLuc.HasValue)
        {
            TempData["ErrorMessage"] = "Ngày này đã được chốt, không thể thay đổi cờ kiểm tra.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }

        string tenNguoi = !string.IsNullOrEmpty(user.HoTen) ? user.HoTen : (user.UserName ?? "Người dùng");
        var now = DateTime.Now;

        switch (loaiKiemTra.ToUpper())
        {
            case "CHET":
                nhatKy.DaKiemTraChet = true;
                nhatKy.GhiChu = string.IsNullOrEmpty(nhatKy.GhiChu)
                    ? $"[Đã kiểm tra ô chuồng lúc {now:HH:mm dd/MM}: Không phát sinh heo chết - {tenNguoi}]"
                    : $"{nhatKy.GhiChu} | [Đã kiểm tra: Không phát sinh chết - {tenNguoi}]";
                break;
            case "CAM":
                var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
                var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
                var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

                // Nghiệp vụ Mục 9: Chặn NHANVIEN tích khống kiểm tra cám khi chưa có phiếu CHAM_SOC được duyệt chính thức
                if (isNhanVien && !isQuanLy && !isChuTrai)
                {
                    var nextDay = nhatKy.Ngay.Date.AddDays(1);
                    bool hasApprovedCam = await _context.PhieuNghiepVus
                        .AnyAsync(p => p.LoId == nhatKy.LoId &&
                                       p.LoaiPhieu == LoaiPhieuConstants.ChamSoc &&
                                       p.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                                       p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                                                                  (c.SoKg ?? 0) > 0 &&
                                                                  c.PhatSinhLuc >= nhatKy.Ngay.Date &&
                                                                  c.PhatSinhLuc < nextDay));
                    if (!hasApprovedCam)
                    {
                        TempData["ErrorMessage"] = "Không thể xác nhận kiểm tra cám: Nhân viên chỉ được xác nhận khi đã có phiếu Chăm sóc (ghi nhận cấp cám) được phê duyệt chính thức trong ngày. Vui lòng lập phiếu chăm sóc để quản lý duyệt trước.";
                        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
                    }
                }

                nhatKy.DaKiemTraCam = true;
                nhatKy.GhiChu = string.IsNullOrEmpty(nhatKy.GhiChu)
                    ? $"[Đã kiểm tra cấp cám lúc {now:HH:mm dd/MM} - {tenNguoi}]"
                    : $"{nhatKy.GhiChu} | [Đã kiểm tra cám - {tenNguoi}]";
                break;
            case "QUANSAT":
                nhatKy.DaKiemTraQuanSat = true;
                nhatKy.GhiChu = string.IsNullOrEmpty(nhatKy.GhiChu)
                    ? $"[Đã quan sát lâm sàng lúc {now:HH:mm dd/MM}: Đàn heo sinh hoạt bình thường - {tenNguoi}]"
                    : $"{nhatKy.GhiChu} | [Quan sát: Bình thường - {tenNguoi}]";
                break;
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã cập nhật trạng thái kiểm tra {loaiKiemTra} thành công cho ngày {nhatKy.Ngay:dd/MM/yyyy}.";

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
    }

    // POST: NhatKyNgay/ChotNgay/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChotNgay(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid(); // Chỉ Quản lý hoặc Chủ trại mới có quyền chốt ngày

        var nhatKy = await _context.NhatKyNgays.FindAsync(id);
        if (nhatKy == null) return NotFound();

        var canManage = await _authService.CanManageLoAsync(User, nhatKy.LoId);
        if (!canManage) return Forbid();

        using var dayTransaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlRawAsync("SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", nhatKy.LoId);
        await _context.Entry(nhatKy).ReloadAsync();
        if (nhatKy.ChotLuc.HasValue) return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        var nextDay = nhatKy.Ngay.AddDays(1);
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == nhatKy.LoId && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan && p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= nhatKy.Ngay && c.PhatSinhLuc < nextDay)))
        {
            TempData["ErrorMessage"] = "Còn phiếu chờ xác nhận trong ngày. Vui lòng xử lý trước khi chốt.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }        // Kiểm tra điều kiện chốt: Cả 3 cờ kiểm tra phải hoàn tất
        if (!nhatKy.DaKiemTraCam || !nhatKy.DaKiemTraChet || !nhatKy.DaKiemTraQuanSat)
        {
            TempData["ErrorMessage"] = "Không thể chốt ngày vì chưa kiểm tra đầy đủ cả 3 nội dung: Cám cấp, Heo chết và Quan sát sức khỏe.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }

        nhatKy.NguoiChotId = user.Id;
        nhatKy.ChotLuc = DateTime.Now;

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.ChotNgay,
            $"Chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}.");

        await _context.SaveChangesAsync();
        await dayTransaction.CommitAsync();
        TempData["SuccessMessage"] = $"Đã chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy}.";

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
    }

    // POST: NhatKyNgay/BoChotNgay/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BoChotNgay(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid();

        var nhatKy = await _context.NhatKyNgays.FindAsync(id);
        if (nhatKy == null) return NotFound();

        var canManage = await _authService.CanManageLoAsync(User, nhatKy.LoId);
        if (!canManage) return Forbid();

        nhatKy.NguoiChotId = null;
        nhatKy.ChotLuc = null;

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.BoChotNgay,
            $"Mở lại trạng thái chưa chốt nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}.");

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã mở lại trạng thái chưa chốt cho ngày {nhatKy.Ngay:dd/MM/yyyy}.";

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
    }
}
