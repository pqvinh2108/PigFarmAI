using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;

namespace PigFarmAI.Web.Controllers;

public class AdminController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AdminController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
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
        return View(currentUser);
    }

    // POST: Admin/ClaimFirstAdmin
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClaimFirstAdmin()
    {
        var adminUsers = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
        if (adminUsers.Count > 0)
        {
            TempData["ErrorMessage"] = "Hệ thống đã có quản trị viên. Thao tác bị từ chối.";
            return RedirectToAction("Index", "Home");
        }

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Challenge();

        // Đảm bảo role ADMIN tồn tại
        if (!await _roleManager.RoleExistsAsync(AppRoles.Admin))
        {
            await _roleManager.CreateAsync(new IdentityRole(AppRoles.Admin));
        }

        var result = await _userManager.AddToRoleAsync(currentUser, AppRoles.Admin);
        if (result.Succeeded)
        {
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
        var targetUser = await _userManager.FindByIdAsync(userId);
        if (targetUser == null) return NotFound();

        if (!AppRoles.AllRoles.Contains(roleName))
        {
            TempData["ErrorMessage"] = "Vai trò không hợp lệ.";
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
            await _userManager.RemoveFromRolesAsync(targetUser, currentRoles);
        }

        var result = await _userManager.AddToRoleAsync(targetUser, roleName);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = $"Đã cập nhật vai trò của tài khoản {targetUser.UserName} thành '{roleName}'.";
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
        var targetUser = await _userManager.FindByIdAsync(userId);
        if (targetUser == null) return NotFound();

        if (targetUser.Id == _userManager.GetUserId(User))
        {
            TempData["ErrorMessage"] = "Không thể tự khóa tài khoản đang sử dụng.";
            return RedirectToAction(nameof(Users));
        }
        targetUser.DangHoatDong = !targetUser.DangHoatDong;
        await _userManager.UpdateAsync(targetUser);

        TempData["SuccessMessage"] = targetUser.DangHoatDong 
            ? $"Đã mở khóa tài khoản {targetUser.UserName}." 
            : $"Đã tạm khóa tài khoản {targetUser.UserName}.";

        return RedirectToAction(nameof(Users));
    }
}

