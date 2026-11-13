using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class LoNuoiController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ISoPhatSinhService _soPhatSinhService;

    public LoNuoiController(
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

    // GET: LoNuoi
    public async Task<IActionResult> Index()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        IQueryable<LoNuoi> query = _context.LoNuois
            .Include(l => l.Chuong)
            .Include(l => l.PhanCongs);

        if (!isChuTrai)
        {
            // Quản lý hoặc Nhân viên: Chỉ xem các lô mình được phân công
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loNuois = await query
            .OrderByDescending(l => l.NgayTao)
            .Select(l => new LoNuoiViewModel
            {
                LoId = l.LoId,
                ChuongId = l.ChuongId,
                TenChuong = l.Chuong != null ? l.Chuong.TenChuong : "Chưa gắn chuồng",
                MaChuong = l.Chuong != null ? l.Chuong.MaChuong : "",
                SucChuaChuong = l.Chuong != null ? l.Chuong.SucChua : 0,
                MaLo = l.MaLo,
                GhiChu = l.GhiChu,
                NgayTao = l.NgayTao,
                DangHoatDong = l.DangHoatDong,
                SoNhanSuPhanCong = l.PhanCongs.Count(p => p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now))
            })
            .ToListAsync();

        ViewBag.IsChuTrai = isChuTrai;
        return View(loNuois);
    }

    // GET: LoNuoi/Details/5 (Kiểm tra truy cập trực tiếp bằng URL)
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        // Kiểm tra quyền truy cập lô trực tiếp bằng URL
        var canAccess = await _authService.CanAccessLoAsync(User, id.Value);
        if (!canAccess)
        {
            return Forbid(); // Chặn URL trực tiếp nếu không thuộc phân công
        }

        var loNuoi = await _context.LoNuois
            .Include(l => l.Chuong)
            .Include(l => l.PhanCongs)
                .ThenInclude(p => p.NguoiDung)
            .FirstOrDefaultAsync(m => m.LoId == id);

        if (loNuoi == null) return NotFound();

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        var isQuanLy = User.IsInRole(AppRoles.QuanLy);
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;

        var chiTiets = await _context.ChiTietGhiNhans
            .Where(c => c.PhieuNghiepVu!.LoId == loNuoi.LoId && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .ToListAsync();

        ViewBag.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(loNuoi.LoId);
        ViewBag.TongMoDan = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoCon ?? 0);
        ViewBag.TongChet = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(c => c.SoCon ?? 0);
        ViewBag.TongXuatBan = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(c => c.SoCon ?? 0);
        ViewBag.TongCamKg = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg ?? 0m);

        var moLoPhieu = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.LoId == loNuoi.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);

        var canMauGanNhat = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == loNuoi.LoId && p.LoaiPhieu == LoaiPhieuConstants.CanMau && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .OrderByDescending(p => p.TaoLuc)
            .FirstOrDefaultAsync();

        var xuatBanPhieu = await _context.PhieuNghiepVus
            .Where(p => p.LoId == loNuoi.LoId && p.LoaiPhieu == LoaiPhieuConstants.XuatBan && p.TrangThai != TrangThaiPhieuConstants.Huy)
            .OrderByDescending(p => p.TaoLuc)
            .FirstOrDefaultAsync();

        ViewBag.NguonGiong = moLoPhieu?.BenNhan;
        var moLoDetail = moLoPhieu?.ChiTietGhiNhans.FirstOrDefault();
        ViewBag.TongKgGiong = moLoDetail?.SoKg;
        ViewBag.TrongLuongGiongBinhQuan = (moLoDetail?.SoCon > 0 && moLoDetail.SoKg.HasValue) ? Math.Round(moLoDetail.SoKg.Value / moLoDetail.SoCon.Value, 2) : (decimal?)null;

        var cmDetail = canMauGanNhat?.ChiTietGhiNhans.FirstOrDefault();
        ViewBag.NgayCanMauGanNhat = cmDetail?.PhatSinhLuc;
        ViewBag.TrongLuongCanMauBinhQuan = (cmDetail?.SoCon > 0 && cmDetail.SoKg.HasValue) ? Math.Round(cmDetail.SoKg.Value / cmDetail.SoCon.Value, 2) : (decimal?)null;

        DateTime? duKienXuat = xuatBanPhieu?.DuKienLuc;
        if (!duKienXuat.HasValue && moLoDetail != null)
        {
            duKienXuat = moLoDetail.PhatSinhLuc.AddDays(125);
        }
        ViewBag.DuKienXuatBan = duKienXuat;

        ViewBag.PhieuChuaHoanTatCount = await _context.PhieuNghiepVus.CountAsync(p =>
            p.LoId == loNuoi.LoId &&
            (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai));
        ViewBag.HasOtherActiveBatchInBarn = await _context.LoNuois.AnyAsync(l =>
            l.LoId != loNuoi.LoId && l.ChuongId == loNuoi.ChuongId && l.DangHoatDong);

        return View(loNuoi);
    }

    // GET: LoNuoi/Create
    public async Task<IActionResult> Create()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var chuongs = await _context.Chuongs
            .Where(c => c.DangHoatDong)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi");
        return View(new LoNuoiViewModel { DangHoatDong = true });
    }

    // POST: LoNuoi/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LoNuoiViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        using var batchTransaction = await _context.Database.BeginTransactionAsync();
        if (ModelState.IsValid)
        {
            await _context.Database.ExecuteSqlRawAsync("SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", model.ChuongId);
            if (!await _context.Chuongs.AnyAsync(c => c.ChuongId == model.ChuongId && c.DangHoatDong))
                ModelState.AddModelError("ChuongId", "Vui lòng chọn chuồng đang hoạt động.");

            // Kiểm tra trùng mã lô
            var exists = await _context.LoNuois.AnyAsync(l => l.MaLo.ToUpper() == model.MaLo.Trim().ToUpper());
            if (exists)
            {
                ModelState.AddModelError("MaLo", $"Mã lô '{model.MaLo}' đã tồn tại trong hệ thống.");
            }

            // Quy tắc BR-01: Một chuồng tại một thời điểm chỉ có tối đa một lô đang hoạt động
            var chuongActive = await _context.LoNuois
                .AnyAsync(l => l.ChuongId == model.ChuongId && l.DangHoatDong);
            if (chuongActive)
            {
                ModelState.AddModelError("ChuongId", "Chuồng này hiện đang có một lô nuôi hoạt động. Mỗi chuồng tại một thời điểm chỉ được có tối đa 1 lô đang hoạt động.");
            }

            if (ModelState.IsValid)
            {
                var loNuoi = new LoNuoi
                {
                    ChuongId = model.ChuongId,
                    MaLo = model.MaLo.Trim().ToUpper(),
                    GhiChu = model.GhiChu?.Trim(),
                    NgayTao = DateTime.Now,
                    DangHoatDong = model.DangHoatDong
                };

                _context.LoNuois.Add(loNuoi);
                await _context.SaveChangesAsync();
                await batchTransaction.CommitAsync();
                TempData["SuccessMessage"] = $"Đã tạo thành công hồ sơ lô nuôi {loNuoi.MaLo}. (Lưu ý: Chưa tăng số đàn; số đàn chỉ phát sinh khi mở đàn chính thức).";
                return RedirectToAction(nameof(Index));
            }
        }

        var chuongs = await _context.Chuongs
            .Where(c => c.DangHoatDong)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi", model.ChuongId);
        return View(model);
    }

    // GET: LoNuoi/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var loNuoi = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == id);
        if (loNuoi == null) return NotFound();

        var model = new LoNuoiViewModel
        {
            LoId = loNuoi.LoId,
            ChuongId = loNuoi.ChuongId,
            TenChuong = loNuoi.Chuong?.TenChuong,
            MaChuong = loNuoi.Chuong?.MaChuong,
            MaLo = loNuoi.MaLo,
            GhiChu = loNuoi.GhiChu,
            DangHoatDong = loNuoi.DangHoatDong
        };

        var chuongs = await _context.Chuongs
            .Where(c => c.DangHoatDong || c.ChuongId == loNuoi.ChuongId)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi", model.ChuongId);
        return View(model);
    }

    // POST: LoNuoi/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, LoNuoiViewModel model)
    {
        if (id != model.LoId) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        using var batchTransaction = await _context.Database.BeginTransactionAsync();
        if (ModelState.IsValid)
        {
            await _context.Database.ExecuteSqlRawAsync("SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", model.ChuongId);
            if (!await _context.Chuongs.AnyAsync(c => c.ChuongId == model.ChuongId && c.DangHoatDong))
                ModelState.AddModelError("ChuongId", "Vui lòng chọn chuồng đang hoạt động.");

            var exists = await _context.LoNuois.AnyAsync(l => l.LoId != id && l.MaLo.ToUpper() == model.MaLo.Trim().ToUpper());
            if (exists)
            {
                ModelState.AddModelError("MaLo", $"Mã lô '{model.MaLo}' đã được sử dụng cho lô khác.");
            }

            var loNuoi = await _context.LoNuois.FindAsync(id);
            if (loNuoi == null) return NotFound();

            if (model.DangHoatDong)
            {
                var chuongActive = await _context.LoNuois
                    .AnyAsync(l => l.LoId != id && l.ChuongId == model.ChuongId && l.DangHoatDong);
                if (chuongActive)
                {
                    ModelState.AddModelError("ChuongId", "Chuồng đích hiện đang có một lô khác đang hoạt động.");
                }
            }

            if (ModelState.IsValid)
            {
                var hasPosted = await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == id && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);
                if (hasPosted && (loNuoi.ChuongId != model.ChuongId || loNuoi.DangHoatDong != model.DangHoatDong))
                {
                    ModelState.AddModelError("", "Lô đã có nghiệp vụ chính thức. Không được đổi chuồng hoặc trạng thái trực tiếp.");
                    ViewBag.ChuongList = new SelectList(await _context.Chuongs.ToListAsync(), "ChuongId", "TenChuong", model.ChuongId);
                    return View(model);
                }
                loNuoi.ChuongId = model.ChuongId;
                loNuoi.MaLo = model.MaLo.Trim().ToUpper();
                loNuoi.GhiChu = model.GhiChu?.Trim();
                loNuoi.DangHoatDong = model.DangHoatDong;

                await _context.SaveChangesAsync();
                await batchTransaction.CommitAsync();
                TempData["SuccessMessage"] = $"Đã cập nhật thông tin hồ sơ lô nuôi {loNuoi.MaLo}.";
                return RedirectToAction(nameof(Index));
            }
        }

        var chuongs = await _context.Chuongs
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi", model.ChuongId);
        return View(model);
    }

    // POST: LoNuoi/CloseBatch/5 (Kết thúc lô nuôi có kiểm soát)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseBatch(long id, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlRawAsync(
                "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", id);

            var loNuoi = await _context.LoNuois.Include(l => l.PhanCongs).FirstOrDefaultAsync(l => l.LoId == id);
            if (loNuoi == null) return NotFound();

            if (!loNuoi.DangHoatDong)
            {
                TempData["ErrorMessage"] = $"Lô {loNuoi.MaLo} đã kết thúc trước đó.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var unfinishedCount = await _context.PhieuNghiepVus.CountAsync(p =>
                p.LoId == id &&
                (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai));
            if (unfinishedCount > 0)
            {
                TempData["ErrorMessage"] = $"Không thể kết thúc lô {loNuoi.MaLo} vì còn {unfinishedCount} phiếu chưa hoàn tất (Nháp / Chờ xác nhận / Trả lại).";
                return RedirectToAction(nameof(Details), new { id });
            }

            var currentStock = await _soPhatSinhService.GetCurrentStockAsync(id);
            if (currentStock > 0)
            {
                TempData["ErrorMessage"] = $"Không thể kết thúc lô {loNuoi.MaLo} khi Sổ phát sinh vẫn còn {currentStock} con. Vui lòng lập phiếu Xuất bán hết đàn trước khi đóng lô.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var now = DateTime.Now;
            loNuoi.DangHoatDong = false;
            if (!string.IsNullOrWhiteSpace(lyDo))
            {
                loNuoi.GhiChu = string.IsNullOrWhiteSpace(loNuoi.GhiChu)
                    ? $"[Kết thúc {now:dd/MM/yyyy}: {lyDo.Trim()}]"
                    : $"{loNuoi.GhiChu} | [Kết thúc {now:dd/MM/yyyy}: {lyDo.Trim()}]";
            }

            foreach (var pc in loNuoi.PhanCongs.Where(p => p.DenLuc == null || p.DenLuc > now))
            {
                pc.DenLuc = now;
            }

            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.CapNhat,
                $"Kết thúc lô nuôi {loNuoi.MaLo} và đóng phân công đang hiệu lực. Lý do: {(string.IsNullOrWhiteSpace(lyDo) ? "Hoàn tất lứa nuôi" : lyDo.Trim())}");

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã kết thúc lô {loNuoi.MaLo} thành công. Chuồng hiện đã sẵn sàng cho lứa nuôi mới.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi khi kết thúc lô nuôi: " + ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: LoNuoi/ReopenBatch/5 (Mở lại lô đã kết thúc nếu chuồng đang trống)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReopenBatch(long id, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var loCheck = await _context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == id);
        if (loCheck == null) return NotFound();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlRawAsync(
                "SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", loCheck.ChuongId);

            var loNuoi = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == id);
            if (loNuoi == null) return NotFound();

            if (loNuoi.DangHoatDong)
            {
                TempData["ErrorMessage"] = $"Lô {loNuoi.MaLo} hiện đang hoạt động.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (loNuoi.Chuong == null || !loNuoi.Chuong.DangHoatDong)
            {
                TempData["ErrorMessage"] = "Không thể mở lại lô vì chuồng đang ngưng hoạt động.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (await _context.LoNuois.AnyAsync(l => l.LoId != id && l.ChuongId == loNuoi.ChuongId && l.DangHoatDong))
            {
                TempData["ErrorMessage"] = "Không thể mở lại lô vì chuồng này đang có một lô khác hoạt động.";
                return RedirectToAction(nameof(Details), new { id });
            }

            loNuoi.DangHoatDong = true;
            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.CapNhat,
                $"Mở lại lô nuôi {loNuoi.MaLo}. Lý do: {(string.IsNullOrWhiteSpace(lyDo) ? "Cần bổ sung nghiệp vụ" : lyDo.Trim())}");

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã mở lại trạng thái hoạt động cho lô {loNuoi.MaLo}.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi khi mở lại lô nuôi: " + ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
