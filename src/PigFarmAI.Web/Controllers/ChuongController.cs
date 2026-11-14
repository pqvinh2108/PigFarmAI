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
public class ChuongController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ISoPhatSinhService _soPhatSinhService;

    public ChuongController(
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

    // GET: Chuong
    public async Task<IActionResult> Index()
    {
        if (await _authService.IsAdminRestrictedAsync(User))
        {
            return View("AccessDeniedLivestock");
        }

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        IQueryable<Chuong> query = _context.Chuongs.AsNoTracking().Include(c => c.LoNuois);

        if (!isChuTrai)
        {
            // Quản lý hoặc Nhân viên: Chỉ xem chuồng chứa các lô mình được phân công
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(c => c.LoNuois.Any(l => permittedLoIds.Contains(l.LoId)));
        }

        var chuongList = await query
            .OrderBy(c => c.MaChuong)
            .ToListAsync();

        // Tối ưu N+1: Lấy trước toàn bộ số đàn của các lô đang hoạt động trong 1 truy vấn duy nhất
        var activeLoIds = chuongList
            .Select(c => c.LoNuois.FirstOrDefault(l => l.DangHoatDong)?.LoId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var stockDict = await _soPhatSinhService.GetCurrentStocksAsync(activeLoIds);

        var viewModels = new List<ChuongViewModel>();
        foreach (var c in chuongList)
        {
            var activeLo = c.LoNuois.FirstOrDefault(l => l.DangHoatDong);
            int currentStock = activeLo != null ? stockDict.GetValueOrDefault(activeLo.LoId, 0) : 0;

            viewModels.Add(new ChuongViewModel
            {
                ChuongId = c.ChuongId,
                MaChuong = c.MaChuong,
                TenChuong = c.TenChuong,
                SucChua = c.SucChua,
                DangHoatDong = c.DangHoatDong,
                SoLoDangNuoi = c.LoNuois.Count(l => l.DangHoatDong),
                SoHeoHienTai = currentStock
            });
        }

        ViewBag.IsChuTrai = isChuTrai;
        return View(viewModels);
    }

    // GET: Chuong/Details/5 (Kiểm tra truy cập trực tiếp bằng URL)
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var chuong = await _context.Chuongs
            .AsNoTracking()
            .Include(c => c.LoNuois)
                .ThenInclude(l => l.PhanCongs)
                    .ThenInclude(p => p.NguoiDung)
            .FirstOrDefaultAsync(m => m.ChuongId == id);

        if (chuong == null) return NotFound();

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        if (!isChuTrai)
        {
            // Kiểm tra xem người dùng có lô nào được phân công trong chuồng này không
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            var hasAccess = chuong.LoNuois.Any(l => permittedLoIds.Contains(l.LoId));
            if (!hasAccess)
            {
                return Forbid(); // Chặn URL trực tiếp ngoài quyền
            }
        }

        ViewBag.IsChuTrai = isChuTrai;
        if (!isChuTrai)
        {
            var allowed = await _authService.GetPermittedLoIdsAsync(User);
            chuong.LoNuois = chuong.LoNuois.Where(l => allowed.Contains(l.LoId)).ToList();
        }
        return View(chuong);
    }

    // GET: Chuong/Create
    public async Task<IActionResult> Create()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        return View(new ChuongViewModel { DangHoatDong = true, SucChua = 50 });
    }

    // POST: Chuong/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ChuongViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        if (ModelState.IsValid)
        {
            var exists = await _context.Chuongs.AnyAsync(c => c.MaChuong.ToUpper() == model.MaChuong.Trim().ToUpper());
            if (exists)
            {
                ModelState.AddModelError("MaChuong", $"Mã chuồng '{model.MaChuong}' đã tồn tại trong hệ thống.");
                return View(model);
            }

            var chuong = new Chuong
            {
                MaChuong = model.MaChuong.Trim().ToUpper(),
                TenChuong = model.TenChuong.Trim(),
                SucChua = model.SucChua,
                DangHoatDong = model.DangHoatDong
            };

            _context.Chuongs.Add(chuong);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã tạo thành công chuồng {chuong.MaChuong} ({chuong.TenChuong}).";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    // GET: Chuong/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var chuong = await _context.Chuongs.FindAsync(id);
        if (chuong == null) return NotFound();

        var model = new ChuongViewModel
        {
            ChuongId = chuong.ChuongId,
            MaChuong = chuong.MaChuong,
            TenChuong = chuong.TenChuong,
            SucChua = chuong.SucChua,
            DangHoatDong = chuong.DangHoatDong
        };

        return View(model);
    }

    // POST: Chuong/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, ChuongViewModel model)
    {
        if (id != model.ChuongId) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        if (ModelState.IsValid)
        {
            var exists = await _context.Chuongs.AnyAsync(c => c.ChuongId != id && c.MaChuong.ToUpper() == model.MaChuong.Trim().ToUpper());
            if (exists)
            {
                ModelState.AddModelError("MaChuong", $"Mã chuồng '{model.MaChuong}' đã được sử dụng bởi chuồng khác.");
                return View(model);
            }

            var chuong = await _context.Chuongs.FindAsync(id);
            if (chuong == null) return NotFound();

            if (!model.DangHoatDong && await _context.LoNuois.AnyAsync(l => l.ChuongId == id && l.DangHoatDong))
            {
                ModelState.AddModelError("DangHoatDong", "Không thể ngừng chuồng đang có lô hoạt động.");
                return View(model);
            }            chuong.MaChuong = model.MaChuong.Trim().ToUpper();
            chuong.TenChuong = model.TenChuong.Trim();
            chuong.SucChua = model.SucChua;
            chuong.DangHoatDong = model.DangHoatDong;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã cập nhật thông tin chuồng {chuong.MaChuong}.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    // POST: Chuong/ToggleStatus/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var chuong = await _context.Chuongs.Include(c => c.LoNuois).FirstOrDefaultAsync(c => c.ChuongId == id);
        if (chuong == null) return NotFound();

        // Không cho phép tắt chuồng nếu đang có lô nuôi hoạt động
        if (chuong.DangHoatDong && chuong.LoNuois.Any(l => l.DangHoatDong))
        {
            TempData["ErrorMessage"] = $"Không thể ngưng hoạt động chuồng {chuong.MaChuong} vì đang có lô nuôi hoạt động bên trong.";
            return RedirectToAction(nameof(Index));
        }

        chuong.DangHoatDong = !chuong.DangHoatDong;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = chuong.DangHoatDong 
            ? $"Đã kích hoạt lại chuồng {chuong.MaChuong}." 
            : $"Đã chuyển chuồng {chuong.MaChuong} sang trạng thái ngưng hoạt động.";

        return RedirectToAction(nameof(Index));
    }
}
