using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class ChangePasswordModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<ChangePasswordModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly ILogger<ChangePasswordModel> _logger = logger;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public string AccountName { get; private set; } = "Người dùng";
    public string AccountEmail { get; private set; } = string.Empty;
    public string RoleLabel { get; private set; } = "Thành viên";

    public class InputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại")]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu hiện tại")]
        public string OldPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        [StringLength(100, ErrorMessage = "{0} phải có từ {2} đến {1} ký tự.", MinimumLength = 8)]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới")]
        [DataType(DataType.Password)]
        [Display(Name = "Xác nhận mật khẩu mới")]
        [Compare("NewPassword", ErrorMessage = "Mật khẩu mới và mật khẩu xác nhận không khớp.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound("Không tìm thấy thông tin tài khoản hiện tại.");

        var hasPassword = await _userManager.HasPasswordAsync(user);
        if (!hasPassword)
        {
            StatusMessage = "Tài khoản này chưa thiết lập mật khẩu nội bộ. Vui lòng liên hệ Quản trị viên để cấp mật khẩu mới.";
            return RedirectToPage("./Index");
        }

        await LoadAccountSummaryAsync(user);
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

        await LoadAccountSummaryAsync(user);

        if (!ModelState.IsValid) return Page();

        if (string.Equals(Input.OldPassword, Input.NewPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError("Input.NewPassword", "Mật khẩu mới không được trùng với mật khẩu hiện tại.");
            return Page();
        }

        var changeResult = await _userManager.ChangePasswordAsync(user, Input.OldPassword, Input.NewPassword);
        if (!changeResult.Succeeded)
        {
            foreach (var error in changeResult.Errors)
            {
                ModelState.AddModelError(string.Empty, TranslateIdentityError(error));
            }
            return Page();
        }

        await _signInManager.RefreshSignInAsync(user);
        _logger.LogInformation("Người dùng {Email} đã đổi mật khẩu thành công.", user.Email);
        StatusMessage = "Mật khẩu của bạn đã được cập nhật thành công.";
        return RedirectToPage();
    }

    private async Task LoadAccountSummaryAsync(ApplicationUser user)
    {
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

    private static string TranslateIdentityError(IdentityError error) =>
        PigFarmAI.Web.Services.StrongPasswordValidator.TranslateError(error);
}

