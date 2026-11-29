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

        var viewModels = new List<ChuongViewModel>();
        foreach (var c in chuongList)
        {
            viewModels.Add(new ChuongViewModel
            {
                ChuongId = c.ChuongId,
                MaChuong = c.MaChuong,
                TenChuong = c.TenChuong,
                SucChua = c.SucChua,
                DangHoatDong = c.DangHoatDong,
                SoLoDangNuoi = c.LoNuois.Count(l => l.DangHoatDong),
                CoHoSoLo = c.LoNuois.Any()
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

        await LoadActiveBatchOptionsAsync();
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
            var code = model.MaChuong.Trim().ToUpperInvariant();
            var exists = await _context.Chuongs.AnyAsync(c => c.MaChuong.ToUpper() == code);
            if (exists)
            {
                ModelState.AddModelError(nameof(model.MaChuong), $"Mã chuồng '{model.MaChuong}' đã tồn tại trong hệ thống.");
            }
            else
            {
                try
                {
                    await using var transaction = model.LoId.HasValue ? await _context.Database.BeginTransactionAsync() : null;
                    LoNuoi? batch = null;
                    if (model.LoId is long loId)
                    {
                        if (!model.DangHoatDong)
                        {
                            ModelState.AddModelError(nameof(model.LoId), "Chuồng phải đang hoạt động để gắn vào lô.");
                        }
                        else
                        {
                            await _context.Database.ExecuteSqlInterpolatedAsync(
                                $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId}");
                            batch = await _context.LoNuois.Include(l => l.Chuongs)
                                .SingleOrDefaultAsync(l => l.LoId == loId && l.DangHoatDong);
                            if (batch == null)
                            {
                                ModelState.AddModelError(nameof(model.LoId), "Lô đã kết thúc hoặc không còn tồn tại. Vui lòng chọn lại.");
                            }
                            else if (batch.Chuongs.Count == 0 && model.SucChua < await _soPhatSinhService.GetCurrentStockAsync(loId))
                            {
                                ModelState.AddModelError(nameof(model.SucChua), "Sức chứa của chuồng đầu tiên phải đủ cho tồn đàn hiện tại của lô.");
                            }
                        }
                    }

                    if (ModelState.IsValid)
                    {
                        var chuong = new Chuong
                        {
                            MaChuong = code,
                            TenChuong = model.TenChuong.Trim(),
                            SucChua = model.SucChua,
                            DangHoatDong = model.DangHoatDong
                        };
                        if (batch != null) chuong.LoNuois.Add(batch);
                        _context.Chuongs.Add(chuong);
                        await _context.SaveChangesAsync();
                        if (transaction != null) await transaction.CommitAsync();
                        TempData["SuccessMessage"] = batch == null
                            ? $"Đã tạo chuồng {chuong.MaChuong}."
                            : $"Đã tạo chuồng {chuong.MaChuong} và gắn vào lô {batch.MaLo}.";
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
                {
                    ModelState.AddModelError("", "Không thể lưu chuồng. Vui lòng kiểm tra mã chuồng và lô đã chọn rồi thử lại.");
                }
            }
        }

        await LoadActiveBatchOptionsAsync();
        return View(model);
    }

    private async Task LoadActiveBatchOptionsAsync()
    {
        var batches = await _context.LoNuois.AsNoTracking().Where(l => l.DangHoatDong)
            .OrderBy(l => l.MaLo).Select(l => new { l.LoId, l.MaLo }).ToListAsync();
        ViewBag.BatchOptions = new SelectList(batches, "LoId", "MaLo");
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

            await using var transaction = await _context.Database.BeginTransactionAsync();
            var activeBatches = _context.LoNuois
                .Where(l => l.DangHoatDong && l.Chuongs.Any(c => c.ChuongId == id));
            var lockedBatchIds = await activeBatches.OrderBy(l => l.LoId).Select(l => l.LoId).ToListAsync();
            foreach (var batchId in lockedBatchIds)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {batchId}");
            }

            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {id}");
            if (await activeBatches.AnyAsync(l => !lockedBatchIds.Contains(l.LoId)))
            {
                ModelState.AddModelError("", "Lô đang sử dụng chuồng vừa thay đổi. Vui lòng lưu lại.");
                return View(model);
            }

            var chuong = await _context.Chuongs.FindAsync(id);
            if (chuong == null) return NotFound();

            if (!model.DangHoatDong && await activeBatches.AnyAsync())
            {
                ModelState.AddModelError("DangHoatDong", "Không thể ngừng chuồng đang có lô hoạt động.");
                return View(model);
            }
            if (model.SucChua < chuong.SucChua)
            {
                var activeBatchCapacities = await activeBatches
                    .Select(l => new { l.LoId, OtherCapacity = l.Chuongs.Where(c => c.ChuongId != id).Sum(c => (long)c.SucChua) })
                    .ToListAsync();
                var stocks = await _soPhatSinhService.GetCurrentStocksAsync(activeBatchCapacities.Select(l => l.LoId));
                if (activeBatchCapacities.Any(l => stocks.GetValueOrDefault(l.LoId) > (long)model.SucChua + l.OtherCapacity))
                {
                    ModelState.AddModelError(nameof(model.SucChua), "Tổng sức chứa của các chuồng thuộc lô phải đủ cho tồn đàn hiện tại.");
                    return View(model);
                }
            }
            chuong.MaChuong = model.MaChuong.Trim().ToUpper();
            chuong.TenChuong = model.TenChuong.Trim();
            chuong.SucChua = model.SucChua;
            chuong.DangHoatDong = model.DangHoatDong;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Đã cập nhật thông tin chuồng {chuong.MaChuong}.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        if (await _authService.IsAdminRestrictedAsync(User) || !await _authService.CanManageBarnsAndBatchesAsync(User))
            return Forbid();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {id}", ct);
            var barn = await _context.Chuongs.FindAsync([id], ct);
            if (barn == null) return NotFound();
            if (await _context.Chuongs.AnyAsync(c => c.ChuongId == id && c.LoNuois.Any(), ct))
            {
                TempData["ErrorMessage"] = "Chuồng còn liên kết với hồ sơ lô. Khi chuồng trống, bạn có thể chuyển sang ngưng hoạt động.";
                return RedirectToAction(nameof(Index));
            }

            _context.Chuongs.Remove(barn);
            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, "XOA_CHUONG", $"Xóa chuồng {barn.MaChuong} (#{id}).");
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            TempData["SuccessMessage"] = $"Đã xóa chuồng {barn.MaChuong}.";
        }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
        {
            TempData["ErrorMessage"] = "Không thể xóa chuồng vì dữ liệu đã thay đổi hoặc còn lô liên quan.";
        }
        return RedirectToAction(nameof(Index));
    }

    // POST: Chuong/ToggleStatus/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {id}");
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

        await transaction.CommitAsync();
        TempData["SuccessMessage"] = chuong.DangHoatDong 
            ? $"Đã kích hoạt lại chuồng {chuong.MaChuong}." 
            : $"Đã chuyển chuồng {chuong.MaChuong} sang trạng thái ngưng hoạt động.";

        return RedirectToAction(nameof(Index));
    }
}
