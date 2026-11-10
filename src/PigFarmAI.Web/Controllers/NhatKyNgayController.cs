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

    // GET: NhatKyNgay?loId=5
    public async Task<IActionResult> Index(long? loId)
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

        if (!loId.HasValue && loList.Any())
        {
            loId = loList.First().LoId;
        }

        if (!loId.HasValue)
        {
            return View(new List<NhatKyNgayViewModel>());
        }

        var selectedLo = loList.FirstOrDefault(l => l.LoId == loId.Value);
        ViewBag.SelectedLo = selectedLo;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsNhanVien = isNhanVien;

        // Tự động đảm bảo ngày hôm nay có một dòng theo dõi NhatKyNgay để nhân viên dễ ghi nhận
        var today = DateTime.Today;
        var existingToday = await _context.NhatKyNgays.AnyAsync(n => n.LoId == loId.Value && n.Ngay == today);
        if (!existingToday && selectedLo != null)
        {
            _context.NhatKyNgays.Add(new NhatKyNgay
            {
                LoId = loId.Value,
                Ngay = today,
                DaKiemTraCam = false,
                DaKiemTraChet = false,
                DaKiemTraQuanSat = false
            });
            await _context.SaveChangesAsync();
        }

        var nhatKys = await _context.NhatKyNgays
            .Include(n => n.NguoiChot)
            .Include(n => n.LoNuoi)
                .ThenInclude(l => l!.Chuong)
            .Where(n => n.LoId == loId.Value)
            .OrderByDescending(n => n.Ngay)
            .Select(n => new NhatKyNgayViewModel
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
                GhiChu = n.GhiChu
            })
            .ToListAsync();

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

        var canAccess = await _authService.CanAccessLoAsync(User, nhatKy.LoId);
        if (!canAccess) return Forbid();

        if (nhatKy.ChotLuc.HasValue)
        {
            TempData["ErrorMessage"] = "Ngày này đã được chốt, không thể thay đổi cờ kiểm tra.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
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

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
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

        var canAccess = await _authService.CanAccessLoAsync(User, nhatKy.LoId);
        if (!canAccess) return Forbid();

        using var dayTransaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlRawAsync("SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", nhatKy.LoId);
        await _context.Entry(nhatKy).ReloadAsync();
        if (nhatKy.ChotLuc.HasValue) return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
        var nextDay = nhatKy.Ngay.AddDays(1);
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == nhatKy.LoId && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan && p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= nhatKy.Ngay && c.PhatSinhLuc < nextDay)))
        {
            TempData["ErrorMessage"] = "Còn phiếu chờ xác nhận trong ngày. Vui lòng xử lý trước khi chốt.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
        }        // Kiểm tra điều kiện chốt: Cả 3 cờ kiểm tra phải hoàn tất
        if (!nhatKy.DaKiemTraCam || !nhatKy.DaKiemTraChet || !nhatKy.DaKiemTraQuanSat)
        {
            TempData["ErrorMessage"] = "Không thể chốt ngày vì chưa kiểm tra đầy đủ cả 3 nội dung: Cám cấp, Heo chết và Quan sát sức khỏe.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
        }

        nhatKy.NguoiChotId = user.Id;
        nhatKy.ChotLuc = DateTime.Now;

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.ChotNgay,
            $"Chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}.");

        await _context.SaveChangesAsync();
        await dayTransaction.CommitAsync();
        TempData["SuccessMessage"] = $"Đã chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy}.";

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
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

        var canAccess = await _authService.CanAccessLoAsync(User, nhatKy.LoId);
        if (!canAccess) return Forbid();

        nhatKy.NguoiChotId = null;
        nhatKy.ChotLuc = null;

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.BoChotNgay,
            $"Mở lại trạng thái chưa chốt nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}.");

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã mở lại trạng thái chưa chốt cho ngày {nhatKy.Ngay:dd/MM/yyyy}.";

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId });
    }
}
