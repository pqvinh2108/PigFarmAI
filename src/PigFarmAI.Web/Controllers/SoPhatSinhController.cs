using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class SoPhatSinhController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISoPhatSinhService _soPhatSinhService;
    private readonly ILivestockAuthorizationService _authService;

    public SoPhatSinhController(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager,
        ISoPhatSinhService soPhatSinhService,
        ILivestockAuthorizationService authService)
    {
        _context = context;
        _userManager = userManager;
        _soPhatSinhService = soPhatSinhService;
        _authService = authService;
    }

    // GET: SoPhatSinh/Index?loId=5
    public async Task<IActionResult> Index(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Kiểm tra quyền truy cập trực tiếp bằng URL
        if (loId.HasValue)
        {
            var canAccess = await _authService.CanAccessLoAsync(User, loId.Value);
            if (!canAccess) return Forbid();
        }

        // Lấy danh sách lô mà người dùng có quyền xem
        IQueryable<Models.Entities.LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuongs);
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.OrderByDescending(l => l.NgayTao).ToListAsync();
        ViewBag.LoList = loList;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsNhanVien = isNhanVien;

        if (!loId.HasValue && loList.Any())
        {
            loId = loList.First().LoId;
        }

        if (!loId.HasValue)
        {
            ViewBag.CurrentStock = 0;
            return View(new List<Models.ViewModels.SoPhatSinhHistoryItemViewModel>());
        }

        var selectedLo = loList.FirstOrDefault(l => l.LoId == loId.Value);
        ViewBag.SelectedLo = selectedLo;
        ViewBag.CanCreateChamSoc = selectedLo != null
            && selectedLo.DangHoatDong
            && (isChuTrai || (await _authService.GetActiveManagedLoIdsAsync(User)).Contains(selectedLo.LoId));
        var (batchStocks, barnCounts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, [loId.Value]);
        ViewBag.CurrentStock = batchStocks.GetValueOrDefault(loId.Value).Count;
        ViewBag.SelectedBarnStocks = selectedLo != null
            ? BarnStock.Describe(selectedLo, barnCounts)
            : Array.Empty<BarnStockRow>();

        var history = await _soPhatSinhService.GetLedgerHistoryAsync(loId.Value);
        return View(history);
    }
}
