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
public class PhanCongController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ISoPhatSinhService _soPhatSinhService;

    public PhanCongController(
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

    // GET: PhanCong
    public async Task<IActionResult> Index(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        // Kiểm tra truy cập URL trực tiếp với loId
        if (loId.HasValue)
        {
            var canAccess = await _authService.CanAccessLoAsync(User, loId.Value);
            if (!canAccess)
            {
                return Forbid(); // Chặn truy cập URL trực tiếp vào lô ngoài quyền
            }
        }

        IQueryable<PhanCong> query = _context.PhanCongs
            .Include(p => p.LoNuoi)
                .ThenInclude(l => l!.Chuongs)
            .Include(p => p.NguoiDung);

        if (isChuTrai)
        {
            if (loId.HasValue)
            {
                query = query.Where(p => p.LoId == loId.Value);
            }
        }
        else if (isQuanLy)
        {
            // Quản lý: Xem phân công của các lô mình được giao quản lý
            var managedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(p => managedLoIds.Contains(p.LoId));

            if (loId.HasValue && managedLoIds.Contains(loId.Value))
            {
                query = query.Where(p => p.LoId == loId.Value);
            }
        }
        else
        {
            // Nhân viên: Chỉ xem các phân công của chính mình
            query = query.Where(p => p.NguoiDungId == user.Id);
            if (loId.HasValue)
            {
                query = query.Where(p => p.LoId == loId.Value);
            }
        }

        var phanCongs = await query
            .AsNoTracking()
            .OrderByDescending(p => p.TuLuc)
            .ToListAsync();

        // Tối ưu N+1: Tải trước vai trò của tất cả nhân sự trong danh sách phân công trong 1 truy vấn
        var userIds = phanCongs.Where(p => !string.IsNullOrEmpty(p.NguoiDungId)).Select(p => p.NguoiDungId).Distinct().ToList();
        var userRolesLookup = await (from ur in _context.UserRoles
                                     where userIds.Contains(ur.UserId)
                                     join r in _context.Roles on ur.RoleId equals r.Id
                                     select new { ur.UserId, RoleName = r.Name })
                                     .ToListAsync();
        var roleMap = userRolesLookup.GroupBy(x => x.UserId)
                                     .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName ?? "").ToList());

        var viewModels = new List<PhanCongViewModel>();
        foreach (var p in phanCongs)
        {
            var roleNames = roleMap.GetValueOrDefault(p.NguoiDungId, []);
            viewModels.Add(new PhanCongViewModel
            {
                PhanCongId = p.PhanCongId,
                LoId = p.LoId,
                MaLo = p.LoNuoi?.MaLo,
                TenChuong = p.LoNuoi?.TenCacChuong,
                NguoiDungId = p.NguoiDungId,
                TenNguoiDung = !string.IsNullOrEmpty(p.NguoiDung?.HoTen) ? p.NguoiDung.HoTen : p.NguoiDung?.UserName,
                EmailNguoiDung = p.NguoiDung?.Email,
                VaiTroNguoiDung = string.Join(", ", roleNames),
                TuLuc = p.TuLuc,
                DenLuc = p.DenLuc,
                GhiChu = p.GhiChu
            });
        }

        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.LoId = loId;

        // Danh sách nhân sự để bàn giao công việc (Chủ trại -> Quản lý; Quản lý -> Nhân viên)
        if (isChuTrai || isQuanLy)
        {
            ViewBag.AvailableUsers = await BuildAssignableUsersAsync(isChuTrai);
        }

        // 1. Sơ đồ phân công trực quan (Active batches)
        var permittedLoIds = isChuTrai 
            ? await _context.LoNuois.Where(l => l.DangHoatDong).Select(l => l.LoId).ToListAsync()
            : await _authService.GetPermittedLoIdsAsync(User);

        var activeBatches = await _context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Include(l => l.PhanCongs)
                .ThenInclude(p => p.NguoiDung)
            .Where(l => l.DangHoatDong && permittedLoIds.Contains(l.LoId))
            .OrderBy(l => l.Chuongs.Min(c => c.MaChuong))
            .ThenBy(l => l.MaLo)
            .ToListAsync();

        // Tối ưu N+1: Lấy trước toàn bộ số đàn và vai trò nhân sự trong sơ đồ phân công
        var activeBatchLoIds = activeBatches.Select(b => b.LoId).ToList();
        var batchStocks = await _soPhatSinhService.GetCurrentStocksAsync(activeBatchLoIds);

        var allStaffUserIds = activeBatches
            .SelectMany(b => b.PhanCongs)
            .Where(p => !string.IsNullOrEmpty(p.NguoiDungId))
            .Select(p => p.NguoiDungId)
            .Distinct()
            .ToList();

        var staffRolesLookup = await (from ur in _context.UserRoles
                                      where allStaffUserIds.Contains(ur.UserId)
                                      join r in _context.Roles on ur.RoleId equals r.Id
                                      select new { ur.UserId, RoleName = r.Name })
                                      .ToListAsync();

        var staffRoleMap = staffRolesLookup.GroupBy(x => x.UserId)
                                           .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).ToHashSet());

        var diagramList = new List<BatchAssignmentDiagramViewModel>();
        foreach (var b in activeBatches)
        {
            var stock = batchStocks.GetValueOrDefault(b.LoId, 0);
            var activeAssignments = b.PhanCongs
                .Where(p => p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now))
                .ToList();

            PhanCongViewModel? managerVm = null;
            var staffVmList = new List<PhanCongViewModel>();

            foreach (var pc in activeAssignments)
            {
                var userRoles = staffRoleMap.GetValueOrDefault(pc.NguoiDungId);
                var isTargetQuanLy = userRoles?.Contains(AppRoles.QuanLy) == true;
                var vm = new PhanCongViewModel
                {
                    PhanCongId = pc.PhanCongId,
                    LoId = pc.LoId,
                    MaLo = b.MaLo,
                    TenChuong = b.TenCacChuong,
                    NguoiDungId = pc.NguoiDungId,
                    TenNguoiDung = !string.IsNullOrEmpty(pc.NguoiDung?.HoTen) ? pc.NguoiDung.HoTen : pc.NguoiDung?.UserName,
                    EmailNguoiDung = pc.NguoiDung?.Email,
                    VaiTroNguoiDung = isTargetQuanLy ? "Quản lý" : "Nhân viên",
                    TuLuc = pc.TuLuc,
                    DenLuc = pc.DenLuc,
                    GhiChu = pc.GhiChu
                };

                if (isTargetQuanLy && managerVm == null)
                {
                    managerVm = vm;
                }
                else
                {
                    staffVmList.Add(vm);
                }
            }

            diagramList.Add(new BatchAssignmentDiagramViewModel
            {
                LoId = b.LoId,
                MaLo = b.MaLo,
                TenChuong = b.TenCacChuong,
                MaChuong = b.MaCacChuong,
                SucChuaChuong = b.TongSucChua,
                SoHeoHienTai = stock,
                DangHoatDong = b.DangHoatDong,
                QuanLyPhuTrach = managerVm,
                NhanVienPhuTrach = staffVmList
            });
        }

        // 2. Thống kê tải công việc nhân sự (Quản lý & Nhân viên)
        var workloadList = new List<StaffWorkloadViewModel>();
        if (isChuTrai || isQuanLy)
        {
            var allQuanLy = await _userManager.GetUsersInRoleAsync(AppRoles.QuanLy);
            var allNhanVien = await _userManager.GetUsersInRoleAsync(AppRoles.NhanVien);
            var relevantStaff = isChuTrai 
                ? allQuanLy.Concat(allNhanVien).DistinctBy(u => u.Id).ToList()
                : allNhanVien.DistinctBy(u => u.Id).ToList();

            var allActiveAssignments = await _context.PhanCongs
                .Include(p => p.LoNuoi)
                .Where(p => p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now) && p.LoNuoi!.DangHoatDong)
                .ToListAsync();

            foreach (var staffMember in relevantStaff.OrderBy(u => u.HoTen ?? u.UserName))
            {
                var role = (await _userManager.IsInRoleAsync(staffMember, AppRoles.QuanLy)) ? "Quản lý" : "Nhân viên";
                var userBatches = allActiveAssignments
                    .Where(p => p.NguoiDungId == staffMember.Id)
                    .Select(p => p.LoNuoi!.MaLo)
                    .Distinct()
                    .ToList();

                workloadList.Add(new StaffWorkloadViewModel
                {
                    UserId = staffMember.Id,
                    HoTen = staffMember.HoTen ?? "",
                    UserName = staffMember.UserName ?? "",
                    Email = staffMember.Email ?? "",
                    Role = role,
                    DangHoatDong = staffMember.DangHoatDong,
                    SoLoDangPhuTrach = userBatches.Count,
                    DanhSachMaLo = userBatches
                });
            }
        }

        var indexViewModel = new PhanCongIndexViewModel
        {
            DanhSachPhanCong = viewModels,
            SoDoPhanCong = diagramList,
            TaiCongViecNhanSu = workloadList,
            SelectedLoId = loId
        };

        return View(indexViewModel);
    }

    // GET: PhanCong/Create
    public async Task<IActionResult> Create(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy)
        {
            return Forbid(); // Nhân viên không được quyền phân công
        }

        if (loId.HasValue)
        {
            var canManage = await _authService.CanManageLoAsync(User, loId.Value);
            if (!canManage) return Forbid();
        }

        // Danh sách lô được phép phân công
        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuongs).Where(l => l.DangHoatDong);
        if (!isChuTrai)
        {
            var managedLoIds = await _authService.GetActiveManagedLoIdsAsync(User);
            loQuery = loQuery.Where(l => managedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery
            .Select(l => new
            {
                l.LoId,
                TenHienThi = $"{l.MaLo} - Chuồng: {l.TenCacChuong}"
            })
            .ToListAsync();

        // Danh sách người dùng phân cấp rõ ràng:
        // Chủ trại: Chỉ hiển thị Quản lý
        // Quản lý: Chỉ hiển thị Nhân viên
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.LoList = new SelectList(loList, "LoId", "TenHienThi", loId);
        ViewBag.UserList = new SelectList(await BuildAssignableUsersAsync(isChuTrai), "Value", "Text");

        return View(new PhanCongViewModel
        {
            LoId = loId ?? 0,
            TuLuc = DateTime.Now
        });
    }

    // POST: PhanCong/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PhanCongViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // Kiểm tra thẩm quyền phân công bằng Authorization Service
        var (allowed, errorMessage) = await _authService.CanAssignUserToLoAsync(User, model.LoId, model.NguoiDungId);
        if (!allowed)
        {
            ModelState.AddModelError("", errorMessage ?? "Bạn không có quyền phân công người dùng này cho lô đã chọn.");
        }

        // Kiểm tra logic thời gian
        if (model.DenLuc.HasValue && model.DenLuc.Value <= model.TuLuc)
        {
            ModelState.AddModelError("DenLuc", "Thời gian kết thúc phân công phải diễn ra sau thời gian bắt đầu.");
        }

        // Kiểm tra chống chồng lấn thời gian trên cùng người và lô
        if (ModelState.IsValid)
        {
            var existingAssignments = await _context.PhanCongs
                .Where(p => p.LoId == model.LoId && p.NguoiDungId == model.NguoiDungId)
                .ToListAsync();

            var overlap = existingAssignments.Any(p =>
            {
                var existingEnd = p.DenLuc ?? DateTime.MaxValue;
                var newEnd = model.DenLuc ?? DateTime.MaxValue;
                return model.TuLuc < existingEnd && p.TuLuc < newEnd;
            });

            if (overlap)
            {
                ModelState.AddModelError("", "Người dùng này đã có một phân công khác trùng lặp khoảng thời gian trên cùng lô này. Vui lòng kiểm tra lại thời gian bắt đầu/kết thúc.");
            }
        }

        if (ModelState.IsValid)
        {
            var phanCong = new PhanCong
            {
                LoId = model.LoId,
                NguoiDungId = model.NguoiDungId,
                TuLuc = model.TuLuc,
                DenLuc = model.DenLuc,
                GhiChu = model.GhiChu?.Trim()
            };

            _context.PhanCongs.Add(phanCong);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã tạo thành công phân công nhân sự.";
            return RedirectToAction(nameof(Index), new { loId = model.LoId });
        }

        // Reload lists on error
        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuongs).Where(l => l.DangHoatDong);
        if (!isChuTrai)
        {
            var managedLoIds = await _authService.GetActiveManagedLoIdsAsync(User);
            loQuery = loQuery.Where(l => managedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng: {l.TenCacChuong}"
        }).ToListAsync();

        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.LoList = new SelectList(loList, "LoId", "TenHienThi", model.LoId);
        ViewBag.UserList = new SelectList(await BuildAssignableUsersAsync(isChuTrai), "Value", "Text", model.NguoiDungId);

        return View(model);
    }

    // POST: PhanCong/EndAssignment/5 (Kết thúc phân công)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EndAssignment(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var canEnd = await _authService.CanEndOrHandoverAssignmentAsync(User, id);
        if (!canEnd) return Forbid();

        var phanCong = await _context.PhanCongs.FindAsync(id);
        if (phanCong == null) return NotFound();

        if (phanCong.TuLuc >= DateTime.Now || phanCong.DenLuc <= DateTime.Now)
        {
            TempData["ErrorMessage"] = "Chỉ có thể kết thúc phân công đang hiệu lực.";
            return RedirectToAction(nameof(Index), new { loId = phanCong.LoId });
        }
        phanCong.DenLuc = DateTime.Now;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã chốt kết thúc phân công công việc thành công.";
        return RedirectToAction(nameof(Index), new { loId = phanCong.LoId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelScheduledAssignment(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User) || !await _authService.CanManageBarnsAndBatchesAsync(User))
            return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var assignment = await _context.PhanCongs.AsNoTracking().FirstOrDefaultAsync(p => p.PhanCongId == id);
        if (assignment == null) return NotFound();

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var removed = await _context.PhanCongs
            .Where(p => p.PhanCongId == id && p.TuLuc > DateTime.Now)
            .ExecuteDeleteAsync();
        if (removed == 0)
        {
            TempData["ErrorMessage"] = "Chỉ có thể hủy phân công chưa bắt đầu.";
            return RedirectToAction(nameof(Index), new { loId = assignment.LoId });
        }

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, "HUY_LICH_PHAN_CONG",
            $"Hủy lịch phân công #{id} của lô #{assignment.LoId}, dự kiến bắt đầu {assignment.TuLuc:dd/MM/yyyy HH:mm}.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = "Đã hủy phân công chưa bắt đầu.";
        return RedirectToAction(nameof(Index), new { loId = assignment.LoId });
    }

    // POST: PhanCong/Handover (Bàn giao công việc cho nhân sự mới)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Handover(long oldPhanCongId, string newNguoiDungId, string? ghiChuBanGiao)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var canHandover = await _authService.CanEndOrHandoverAssignmentAsync(User, oldPhanCongId);
        if (!canHandover) return Forbid();

        var oldPhanCong = await _context.PhanCongs
            .Include(p => p.NguoiDung)
            .FirstOrDefaultAsync(p => p.PhanCongId == oldPhanCongId);

        if (oldPhanCong == null) return NotFound();

        // Kiểm tra quyền giao người mới
        var (allowed, error) = await _authService.CanAssignUserToLoAsync(User, oldPhanCong.LoId, newNguoiDungId);
        if (!allowed)
        {
            TempData["ErrorMessage"] = error ?? "Không thể bàn giao cho người dùng đã chọn.";
            return RedirectToAction(nameof(Index), new { loId = oldPhanCong.LoId });
        }

        var now = DateTime.Now;
        if (oldPhanCong.TuLuc > now || oldPhanCong.DenLuc <= now)
        {
            TempData["ErrorMessage"] = "Chỉ có thể bàn giao phân công đang hiệu lực.";
            return RedirectToAction(nameof(Index), new { loId = oldPhanCong.LoId });
        }
        if (await _context.PhanCongs.AnyAsync(p => p.PhanCongId != oldPhanCongId && p.LoId == oldPhanCong.LoId && p.NguoiDungId == newNguoiDungId && (p.DenLuc == null || p.DenLuc > now)))
        {
            TempData["ErrorMessage"] = "Người nhận đã có phân công hiện tại hoặc tương lai trên lô này.";
            return RedirectToAction(nameof(Index), new { loId = oldPhanCong.LoId });
        }

        // Thực hiện bàn giao nguyên tử trong Transaction:
        // 1. Chốt phân công cũ
        // 2. Tạo phân công mới bắt đầu từ thời điểm bàn giao
        using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            oldPhanCong.DenLuc = now;
            oldPhanCong.GhiChu = string.IsNullOrEmpty(oldPhanCong.GhiChu) 
                ? $"[Bàn giao lúc {now:dd/MM/yyyy HH:mm}] {ghiChuBanGiao}" 
                : $"{oldPhanCong.GhiChu} | [Bàn giao lúc {now:dd/MM/yyyy HH:mm}] {ghiChuBanGiao}";

            var newPhanCong = new PhanCong
            {
                LoId = oldPhanCong.LoId,
                NguoiDungId = newNguoiDungId,
                TuLuc = now,
                DenLuc = null,
                GhiChu = $"[Tiếp nhận bàn giao từ {(oldPhanCong.NguoiDung?.HoTen ?? oldPhanCong.NguoiDung?.UserName)}] {ghiChuBanGiao}"
            };

            _context.PhanCongs.Add(newPhanCong);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["SuccessMessage"] = "Bàn giao công việc thành công. Nhân sự mới đã được kích hoạt phân công.";
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi trong quá trình bàn giao công việc: " + ex.Message;
        }

        return RedirectToAction(nameof(Index), new { loId = oldPhanCong.LoId });
    }

    private async Task<List<SelectListItem>> BuildAssignableUsersAsync(bool isChuTrai)
    {
        var roleLabel = isChuTrai ? "Quản lý" : "Nhân viên";
        var candidates = await _userManager.GetUsersInRoleAsync(isChuTrai ? AppRoles.QuanLy : AppRoles.NhanVien);

        if (!isChuTrai)
        {
            var excludedIds = (await _userManager.GetUsersInRoleAsync(AppRoles.ChuTrai))
                .Concat(await _userManager.GetUsersInRoleAsync(AppRoles.QuanLy))
                .Select(u => u.Id)
                .ToHashSet();
            candidates = candidates.Where(u => !excludedIds.Contains(u.Id)).ToList();
        }

        return candidates
            .DistinctBy(u => u.Id)
            .Where(u => u.DangHoatDong)
            .OrderBy(u => u.HoTen ?? u.UserName)
            .Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"[{roleLabel}] {(string.IsNullOrEmpty(u.HoTen) ? u.UserName : u.HoTen)} ({u.Email})"
            })
            .ToList();
    }
}
