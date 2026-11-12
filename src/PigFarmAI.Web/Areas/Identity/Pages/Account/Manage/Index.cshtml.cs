using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class IndexModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<IndexModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly ILogger<IndexModel> _logger = logger;

    public string Username { get; private set; } = string.Empty;
    public string AccountName { get; private set; } = "Người dùng";
    public string AccountEmail { get; private set; } = string.Empty;
    public string RoleLabel { get; private set; } = "Thành viên";

    [TempData]
    public string? StatusMessage { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
        [StringLength(120, ErrorMessage = "Họ và tên tối đa 120 ký tự.")]
        [Display(Name = "Họ và tên")]
        public string HoTen { get; set; } = string.Empty;

        [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
        [StringLength(20, ErrorMessage = "Số điện thoại tối đa 20 ký tự.")]
        [Display(Name = "Số điện thoại liên hệ")]
        public string? PhoneNumber { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound("Không tìm thấy thông tin tài khoản hiện tại.");

        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound("Không tìm thấy thông tin tài khoản hiện tại.");

        if (!user.DangHoatDong)
        {
            await _signInManager.SignOutAsync();
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        if (!ModelState.IsValid)
        {
            await LoadSummaryOnlyAsync(user);
            return Page();
        }

        var trimmedName = Input.HoTen.Trim();
        if (user.HoTen != trimmedName)
        {
            user.HoTen = trimmedName;
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                await LoadSummaryOnlyAsync(user);
                return Page();
            }
        }

        var currentPhone = await _userManager.GetPhoneNumberAsync(user);
        var nextPhone = string.IsNullOrWhiteSpace(Input.PhoneNumber) ? null : Input.PhoneNumber.Trim();
        if (nextPhone != currentPhone)
        {
            var phoneResult = await _userManager.SetPhoneNumberAsync(user, nextPhone);
            if (!phoneResult.Succeeded)
            {
                StatusMessage = null;
                ModelState.AddModelError(string.Empty, "Không thể cập nhật số điện thoại. Vui lòng kiểm tra lại.");
                await LoadSummaryOnlyAsync(user);
                return Page();
            }
        }

        await _signInManager.RefreshSignInAsync(user);
        _logger.LogInformation("Người dùng {Email} đã cập nhật thông tin cá nhân.", user.Email);
        StatusMessage = "Đã cập nhật thông tin cá nhân thành công.";
        return RedirectToPage();
    }

    private async Task LoadAsync(ApplicationUser user)
    {
        await LoadSummaryOnlyAsync(user);
        Input = new InputModel
        {
            HoTen = user.HoTen,
            PhoneNumber = await _userManager.GetPhoneNumberAsync(user)
        };
    }

    private async Task LoadSummaryOnlyAsync(ApplicationUser user)
    {
        Username = user.UserName ?? "";
        AccountName = string.IsNullOrWhiteSpace(user.HoTen) ? user.UserName ?? "Người dùng" : user.HoTen;
        AccountEmail = user.Email ?? user.UserName ?? "";
        var roles = await _userManager.GetRolesAsync(user);
        RoleLabel = roles.FirstOrDefault() switch
        {
            AppRoles.Admin => "Quản trị viên",
            AppRoles.ChuTrai => "Chủ trang trại",
            AppRoles.QuanLy => "Quản lý",
            AppRoles.NhanVien => "Nhân viên",
            _ => "Chưa gán vai trò"
        };
    }
}

