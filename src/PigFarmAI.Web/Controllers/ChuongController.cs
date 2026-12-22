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

        var activeBatchIds = chuongList
            .SelectMany(c => c.LoNuois.Where(l => l.DangHoatDong).Select(l => l.LoId))
            .Distinct()
            .ToList();
        var (stocksByLo, barnCounts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, activeBatchIds);

        var viewModels = new List<ChuongViewModel>();
        foreach (var c in chuongList)
        {
            var activeBatchesInBarn = c.LoNuois.Where(l => l.DangHoatDong).ToList();
            var counts = activeBatchesInBarn.Select(l => barnCounts.GetValueOrDefault((l.LoId, c.ChuongId))).ToList();
            var activeBatch = activeBatchesInBarn.FirstOrDefault();
            viewModels.Add(new ChuongViewModel
            {
                ChuongId = c.ChuongId,
                MaChuong = c.MaChuong,
                TenChuong = c.TenChuong,
                SucChua = c.SucChua,
                SoHeoHienTai = counts.Sum(count => count ?? 0),
                DaXacNhanTonChuong = counts.All(count => count.HasValue),
                LoDangNuoiId = activeBatch?.LoId,
                MaLoDangNuoi = activeBatch?.MaLo,
                DangHoatDong = c.DangHoatDong,
                SoLoDangNuoi = activeBatchesInBarn.Count,
                CoHoSoLo = c.LoNuois.Any()
            });
        }

        var farmTotalCapacity = await FarmCapacity.GetLimitAsync(_context);
        ViewBag.FarmTotalCapacity = farmTotalCapacity;
        ViewBag.ActiveTotalCapacity = viewModels.Where(c => c.DangHoatDong).Sum(c => c.SucChua);
        ViewBag.TotalCurrentPigs = stocksByLo.Values.Sum(stock => stock.Count);
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.ActiveBatchFilters = viewModels
            .Where(v => !string.IsNullOrWhiteSpace(v.MaLoDangNuoi))
            .GroupBy(v => v.MaLoDangNuoi!)
            .OrderBy(g => g.Key)
            .Select(g => new SelectListItem($"{g.Key} ({g.Count()} chuồng)", g.Key))
            .ToList();
        return View(viewModels);
    }

    private Task<long> GetActiveBarnCapacityAsync(long? excludeBarnId = null) =>
        _context.Chuongs.Where(c => c.DangHoatDong && c.ChuongId != excludeBarnId)
            .SumAsync(c => (long)c.SucChua);

    private async Task<string?> CheckActiveBarnCapacityAsync(int capacity, long? excludeBarnId = null)
    {
        var limit = await FarmCapacity.GetLimitAsync(_context);
        var activeCapacity = await GetActiveBarnCapacityAsync(excludeBarnId);
        if (activeCapacity + capacity <= limit) return null;

        return $"Tổng sức chứa các chuồng hoạt động ({activeCapacity + capacity:N0} con) vượt quá sức chứa toàn trại ({limit:N0} con). Còn lại tối đa {Math.Max(0, limit - activeCapacity):N0} con.";
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> UpdateFarmCapacity(int farmTotalCapacity)
    {
        if (await _authService.IsAdminRestrictedAsync(User) || !await _authService.CanManageBarnsAndBatchesAsync(User))
            return Forbid();

        if (farmTotalCapacity < 1 || farmTotalCapacity > 1000000)
        {
            TempData["ErrorMessage"] = "Sức chứa toàn trại phải nằm trong khoảng từ 1 đến 1.000.000 con.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await FarmCapacity.LockAsync(_context);
        var activeTotalCapacity = await GetActiveBarnCapacityAsync();

        if (farmTotalCapacity < activeTotalCapacity)
        {
            TempData["ErrorMessage"] = $"Sức chứa toàn trại ({farmTotalCapacity:N0} con) không được nhỏ hơn tổng sức chứa các chuồng đang hoạt động ({activeTotalCapacity:N0} con).";
            return RedirectToAction(nameof(Index));
        }

        var config = await _context.CauHinhHeThongs.FindAsync(CauHinhHeThong.SingletonId);
        if (config == null)
        {
            config = new CauHinhHeThong { SucChuaTongTrai = farmTotalCapacity };
            _context.CauHinhHeThongs.Add(config);
        }
        else
        {
            config.SucChuaTongTrai = farmTotalCapacity;
            config.PhienBan = Guid.NewGuid();
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Đã cập nhật sức chứa toàn trại thành {farmTotalCapacity:N0} con.";
        return RedirectToAction(nameof(Index));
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
        var batchIds = chuong.LoNuois.Where(l => l.DangHoatDong).Select(l => l.LoId).ToList();
        var (_, barnCounts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, batchIds);
        var counts = batchIds.ToDictionary(loId => loId, loId => barnCounts.GetValueOrDefault((loId, id.Value)));
        ViewBag.BarnCounts = counts;
        ViewBag.CurrentPigs = counts.Values.All(count => count.HasValue) ? counts.Values.Sum(count => count ?? 0) : (int?)null;
        return View(chuong);
    }

    private DbSet<Dictionary<string, object>> BarnAssignments =>
        _context.Set<Dictionary<string, object>>("LoNuoiChuongs");

    [HttpGet]
    [Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
    public async Task<IActionResult> PhanDan(long loId)
    {
        if (!await _authService.CanManageLoAsync(User, loId)) return Forbid();
        var batch = await _context.LoNuois.AsNoTracking().Include(l => l.Chuongs)
            .SingleOrDefaultAsync(l => l.LoId == loId && l.DangHoatDong);
        if (batch == null || batch.Chuongs.Count < 2) return NotFound();

        var (stocks, counts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, [loId]);
        return View(BuildAllocationForm(batch, stocks[loId], counts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
    public async Task<IActionResult> PhanDan(PhanDanViewModel input)
    {
        if (!await _authService.CanManageLoAsync(User, input.LoId)) return Forbid();
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {input.LoId}");
        var batch = await _context.LoNuois.Include(l => l.Chuongs)
            .SingleOrDefaultAsync(l => l.LoId == input.LoId && l.DangHoatDong);
        if (batch == null || batch.Chuongs.Count < 2) return NotFound();

        var (stocks, counts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, [batch.LoId]);
        var stock = stocks[batch.LoId];
        var form = BuildAllocationForm(batch, stock, counts);
        if (input.ButToanTonId != stock.Revision ||
            !input.Chuongs.Select(row => row.ChuongId).SequenceEqual(form.Chuongs.Select(row => row.ChuongId)))
        {
            ModelState.Clear();
            ModelState.AddModelError("", "Tồn đàn hoặc danh sách chuồng đã thay đổi. Vui lòng kiểm tra lại.");
            return View(form);
        }

        for (var i = 0; i < form.Chuongs.Count; i++)
            form.Chuongs[i].SoCon = input.Chuongs[i].SoCon;

        if (form.Chuongs.Any(row => row.SoCon == null || row.SoCon < 0 || row.SoCon > row.SucChua))
            ModelState.AddModelError("", "Nhập số heo cho từng chuồng trong khoảng từ 0 đến sức chứa của chuồng.");
        if (form.Chuongs.Sum(row => (long?)row.SoCon) != stock.Count)
            ModelState.AddModelError("", "Tổng số heo ở các chuồng phải bằng tồn đàn của lô.");
        if (!ModelState.IsValid) return View(form);

        var submitted = form.Chuongs.ToDictionary(row => row.ChuongId, row => row.SoCon!.Value);
        var rows = await BarnAssignments.Where(row => EF.Property<long>(row, "LoId") == batch.LoId).ToListAsync();
        foreach (var row in rows)
        {
            var barnId = (long)row["ChuongId"];
            row["SoCon"] = submitted[barnId];
            row["ButToanTonId"] = stock.Revision;
        }
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = "Đã cập nhật số heo theo chuồng.";
        return RedirectToAction(nameof(Index));
    }

    private static PhanDanViewModel BuildAllocationForm(LoNuoi batch, BatchStockState stock,
        Dictionary<(long, long), int?> counts) => new()
    {
        LoId = batch.LoId,
        MaLo = batch.MaLo,
        ButToanTonId = stock.Revision,
        TonDan = stock.Count,
        Chuongs = batch.Chuongs.OrderBy(c => c.MaChuong).Select(c => new PhanDanChuongInput
        {
            ChuongId = c.ChuongId,
            TenChuong = $"{c.MaChuong} — {c.TenChuong}",
            SucChua = c.SucChua,
            SoCon = counts.GetValueOrDefault((batch.LoId, c.ChuongId))
        }).ToList()
    };

    // GET: Chuong/Create
    public async Task<IActionResult> Create(long? loId = null, bool returnToBatch = false)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        await LoadActiveBatchOptionsAsync(loId);
        ViewBag.ReturnToBatch = returnToBatch && loId.HasValue;
        return View(new ChuongViewModel { DangHoatDong = true, SucChua = 100, LoId = loId });
    }

    // POST: Chuong/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ChuongViewModel model, bool returnToBatch = false)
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
                    await using var transaction = await _context.Database.BeginTransactionAsync();
                    await FarmCapacity.LockAsync(_context);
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
                                $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId}");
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

                        if (model.DangHoatDong && await CheckActiveBarnCapacityAsync(model.SucChua) is { } capacityError)
                        {
                            ModelState.AddModelError(nameof(model.SucChua), capacityError);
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
                        await transaction.CommitAsync();
                        TempData["SuccessMessage"] = batch == null
                            ? $"Đã tạo chuồng {chuong.MaChuong}."
                            : $"Đã tạo chuồng {chuong.MaChuong} và gắn vào lô {batch.MaLo}.";
                        if (returnToBatch && batch != null)
                        {
                            return RedirectToAction("Details", "LoNuoi", new { id = batch.LoId });
                        }
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
                {
                    ModelState.AddModelError("", "Không thể lưu chuồng. Vui lòng kiểm tra mã chuồng và lô đã chọn rồi thử lại.");
                }
            }
        }

        await LoadActiveBatchOptionsAsync(model.LoId);
        ViewBag.ReturnToBatch = returnToBatch && model.LoId.HasValue;
        return View(model);
    }

    private async Task LoadActiveBatchOptionsAsync(long? selectedLoId = null)
    {
        var batches = await _context.LoNuois.AsNoTracking()
            .Where(l => l.DangHoatDong)
            .OrderBy(l => l.MaLo)
            .Select(l => new
            {
                l.LoId,
                l.MaLo,
                SoChuong = l.Chuongs.Count,
                TongSucChua = l.Chuongs.Sum(c => (int?)c.SucChua) ?? 0
            })
            .ToListAsync();

        var items = batches.Select(b => new
        {
            b.LoId,
            Label = $"{b.MaLo} ({b.SoChuong} chuồng · {b.TongSucChua:N0} con)"
        }).ToList();

        ViewBag.BatchOptions = new SelectList(items, "LoId", "Label", selectedLoId);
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
            await FarmCapacity.LockAsync(_context);
            var activeBatches = _context.LoNuois
                .Where(l => l.DangHoatDong && l.Chuongs.Any(c => c.ChuongId == id));
            var lockedBatchIds = await activeBatches.OrderBy(l => l.LoId).Select(l => l.LoId).ToListAsync();
            foreach (var batchId in lockedBatchIds)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {batchId}");
            }

            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT ChuongId FROM Chuong WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {id}");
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
                var (stocks, counts) = await BarnStock.LoadAsync(_context, _soPhatSinhService,
                    activeBatchCapacities.Select(l => l.LoId).ToList());
                if (activeBatchCapacities.Any(l => counts.GetValueOrDefault((l.LoId, id)) > model.SucChua))
                {
                    ModelState.AddModelError(nameof(model.SucChua), "Sức chứa mới thấp hơn số heo đang được phân tại chuồng.");
                    return View(model);
                }
                if (activeBatchCapacities.Any(l => stocks.GetValueOrDefault(l.LoId).Count > (long)model.SucChua + l.OtherCapacity))
                {
                    ModelState.AddModelError(nameof(model.SucChua), "Tổng sức chứa của các chuồng thuộc lô phải đủ cho tồn đàn hiện tại.");
                    return View(model);
                }
            }
            if (model.DangHoatDong && await CheckActiveBarnCapacityAsync(model.SucChua, id) is { } capacityError)
            {
                ModelState.AddModelError(nameof(model.SucChua), capacityError);
                return View(model);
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
                $"SELECT ChuongId FROM Chuong WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {id}", ct);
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
    public async Task<IActionResult> ToggleStatus(long id, bool? active)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();
        if (!ModelState.IsValid || !active.HasValue) return BadRequest();

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await FarmCapacity.LockAsync(_context);
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT ChuongId FROM Chuong WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {id}");
        var chuong = await _context.Chuongs.Include(c => c.LoNuois).FirstOrDefaultAsync(c => c.ChuongId == id);
        if (chuong == null) return NotFound();
        if (chuong.DangHoatDong == active.Value) return RedirectToAction(nameof(Index));

        // Không cho phép tắt chuồng nếu đang có lô nuôi hoạt động
        if (chuong.DangHoatDong && chuong.LoNuois.Any(l => l.DangHoatDong))
        {
            TempData["ErrorMessage"] = $"Không thể ngưng hoạt động chuồng {chuong.MaChuong} vì đang có lô nuôi hoạt động bên trong.";
            return RedirectToAction(nameof(Index));
        }

        if (active.Value && await CheckActiveBarnCapacityAsync(chuong.SucChua) is { } capacityError)
        {
            TempData["ErrorMessage"] = capacityError;
            return RedirectToAction(nameof(Index));
        }

        chuong.DangHoatDong = active.Value;
        await _context.SaveChangesAsync();

        await transaction.CommitAsync();
        TempData["SuccessMessage"] = chuong.DangHoatDong 
            ? $"Đã kích hoạt lại chuồng {chuong.MaChuong}." 
            : $"Đã chuyển chuồng {chuong.MaChuong} sang trạng thái ngưng hoạt động.";

        return RedirectToAction(nameof(Index));
    }
}
