using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace PigFarmAI.Web.Controllers;

public class AdminController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _context;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public AdminController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager,
        ApplicationDbContext context, SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _signInManager = signInManager;
    }

    // GET: Admin/FirstTimeSetup
    // Quy trình an toàn: Chỉ cho phép thiết lập tài khoản Admin đầu tiên khi hệ thống CHƯA CÓ bất kỳ Admin nào
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> FirstTimeSetup()
    {
        var adminUsers = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
        if (adminUsers.Count > 0)
        {
            TempData["ErrorMessage"] = "Hệ thống đã có quản trị viên. Chức năng khởi tạo ban đầu đã bị khóa.";
            return RedirectToAction("Index", "Home");
        }

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Challenge();
        if (!currentUser.DangHoatDong) return Forbid();
        return View(currentUser);
    }

    // POST: Admin/ClaimFirstAdmin
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClaimFirstAdmin()
    {
        await using var transaction = await BeginAdminTransactionAsync();
        var adminUsers = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
        if (adminUsers.Count > 0)
        {
            TempData["ErrorMessage"] = "Hệ thống đã có quản trị viên. Thao tác bị từ chối.";
            return RedirectToAction("Index", "Home");
        }

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Challenge();
        if (!currentUser.DangHoatDong) return Forbid();

        // Đảm bảo role ADMIN tồn tại
        if (!await _roleManager.RoleExistsAsync(AppRoles.Admin))
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(AppRoles.Admin));
            if (!roleResult.Succeeded)
            {
                SetIdentityError(roleResult);
                return RedirectToAction(nameof(FirstTimeSetup));
            }
        }

        var oldRoles = await _userManager.GetRolesAsync(currentUser);
        if (oldRoles.Count > 0)
        {
            var removal = await _userManager.RemoveFromRolesAsync(currentUser, oldRoles);
            if (!removal.Succeeded)
            {
                SetIdentityError(removal);
                return RedirectToAction(nameof(FirstTimeSetup));
            }
        }
        var result = await _userManager.AddToRoleAsync(currentUser, AppRoles.Admin);
        if (result.Succeeded)
        {
            await transaction.CommitAsync();
            await _signInManager.RefreshSignInAsync(currentUser);
            TempData["SuccessMessage"] = $"Tài khoản {currentUser.UserName} đã được cấp vai trò Quản trị viên (ADMIN) thành công!";
            return RedirectToAction(nameof(Users));
        }

        TempData["ErrorMessage"] = "Có lỗi xảy ra khi gán vai trò: " + string.Join(", ", result.Errors.Select(e => e.Description));
        return RedirectToAction(nameof(FirstTimeSetup));
    }

    // GET: Admin/Users
    // Quản lý danh sách tài khoản & phân quyền
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Users()
    {
        var users = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
        var viewModels = new List<UserRoleViewModel>();

        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            viewModels.Add(new UserRoleViewModel
            {
                UserId = u.Id,
                UserName = u.UserName ?? string.Empty,
                Email = u.Email ?? string.Empty,
                HoTen = u.HoTen,
                DangHoatDong = u.DangHoatDong,
                Roles = roles.ToList(),
                SelectedRole = roles.FirstOrDefault() ?? string.Empty
            });
        }

        ViewBag.AvailableRoles = AppRoles.AllRoles;
        return View(viewModels);
    }

    // POST: Admin/AssignRole
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignRole(string userId, string roleName)
    {
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest();
        await using var transaction = await BeginAdminTransactionAsync();
        var targetUser = await _userManager.FindByIdAsync(userId);
        if (targetUser == null) return NotFound();

        if (!AppRoles.AllRoles.Contains(roleName))
        {
            TempData["ErrorMessage"] = "Vai trò không hợp lệ.";
            return RedirectToAction(nameof(Users));
        }

        if (!await _roleManager.RoleExistsAsync(roleName))
        {
            TempData["ErrorMessage"] = "Vai trò chưa được khởi tạo trong hệ thống.";
            return RedirectToAction(nameof(Users));
        }

        var currentRoles = await _userManager.GetRolesAsync(targetUser);
        if (currentRoles.Contains(AppRoles.Admin) && roleName != AppRoles.Admin)
        {
            var activeAdmins = (await _userManager.GetUsersInRoleAsync(AppRoles.Admin)).Count(u => u.DangHoatDong);
            if (activeAdmins <= 1 && targetUser.DangHoatDong)
            {
                TempData["ErrorMessage"] = "Phải giữ lại ít nhất một quản trị viên đang hoạt động.";
                return RedirectToAction(nameof(Users));
            }
        }

        // Quy tắc: 1 tài khoản chỉ có 1 vai trò chính trong hệ thống
        if (currentRoles.Count > 0)
        {
            var removal = await _userManager.RemoveFromRolesAsync(targetUser, currentRoles);
            if (!removal.Succeeded)
            {
                SetIdentityError(removal);
                return RedirectToAction(nameof(Users));
            }
        }

        var result = await _userManager.AddToRoleAsync(targetUser, roleName);
        if (result.Succeeded)
        {
            // Tự động kết thúc các phân công lô nuôi nếu chuyển sang ADMIN
            if (roleName == AppRoles.Admin)
            {
                var activeAssignments = await _context.PhanCongs
                    .Where(p => p.NguoiDungId == targetUser.Id && (p.DenLuc == null || p.DenLuc > DateTime.Now))
                    .ToListAsync();
                foreach (var p in activeAssignments)
                {
                    p.DenLuc = DateTime.Now;
                    p.GhiChu = (p.GhiChu ?? "") + " [Tự động đóng do đổi vai trò sang ADMIN]";
                }
                if (activeAssignments.Any())
                {
                    await _context.SaveChangesAsync();
                }
            }

            await _userManager.UpdateSecurityStampAsync(targetUser);
            await transaction.CommitAsync();
            if (targetUser.Id == _userManager.GetUserId(User))
                await _signInManager.RefreshSignInAsync(targetUser);
            TempData["SuccessMessage"] = $"Đã cập nhật vai trò của tài khoản {targetUser.UserName} thành '{roleName}'.";
            if (targetUser.Id == _userManager.GetUserId(User) && roleName != AppRoles.Admin)
                return RedirectToAction("Index", "Home");
        }
        else
        {
            TempData["ErrorMessage"] = "Lỗi khi gán vai trò: " + string.Join(", ", result.Errors.Select(e => e.Description));
        }

        return RedirectToAction(nameof(Users));
    }

    // POST: Admin/ToggleUserStatus
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserStatus(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest();
        await using var transaction = await BeginAdminTransactionAsync();
        var targetUser = await _userManager.FindByIdAsync(userId);
        if (targetUser == null) return NotFound();

        if (targetUser.Id == _userManager.GetUserId(User))
        {
            TempData["ErrorMessage"] = "Không thể tự khóa tài khoản đang sử dụng.";
            return RedirectToAction(nameof(Users));
        }
        if (targetUser.DangHoatDong && await _userManager.IsInRoleAsync(targetUser, AppRoles.Admin)
            && (await _userManager.GetUsersInRoleAsync(AppRoles.Admin)).Count(u => u.DangHoatDong) <= 1)
        {
            TempData["ErrorMessage"] = "Phải giữ lại ít nhất một quản trị viên đang hoạt động.";
            return RedirectToAction(nameof(Users));
        }
        targetUser.DangHoatDong = !targetUser.DangHoatDong;

        // Nếu tài khoản bị tạm khóa, tự động đóng toàn bộ phân công đang hoạt động
        if (!targetUser.DangHoatDong)
        {
            var activeAssignments = await _context.PhanCongs
                .Where(p => p.NguoiDungId == targetUser.Id && (p.DenLuc == null || p.DenLuc > DateTime.Now))
                .ToListAsync();
            foreach (var p in activeAssignments)
            {
                p.DenLuc = DateTime.Now;
                p.GhiChu = (p.GhiChu ?? "") + " [Tự động đóng do tài khoản bị tạm khóa]";
            }
            if (activeAssignments.Any())
            {
                await _context.SaveChangesAsync();
            }
        }

        // Đổi security stamp cùng trạng thái để phiên cũ không sống lại sau khi mở khóa.
        var result = await _userManager.UpdateSecurityStampAsync(targetUser);
        if (!result.Succeeded)
        {
            SetIdentityError(result);
            return RedirectToAction(nameof(Users));
        }
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = targetUser.DangHoatDong 
            ? $"Đã mở khóa tài khoản {targetUser.UserName}." 
            : $"Đã tạm khóa tài khoản {targetUser.UserName}.";

        return RedirectToAction(nameof(Users));
    }

    private void SetIdentityError(IdentityResult result) =>
        TempData["ErrorMessage"] = "Không thể lưu thay đổi: " + string.Join(", ", result.Errors.Select(e => e.Description));

    private async Task<IDbContextTransaction> BeginAdminTransactionAsync()
    {
        var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // Chung một khóa cho cả cấp quyền và khóa tài khoản, kể cả khi chạy nhiều web instance.
            await _context.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource = N'PigFarmAI.AdminManagement',
                    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 50001, N'Không thể khóa thao tác quản trị. Vui lòng thử lại.', 1;
                """);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }
}

