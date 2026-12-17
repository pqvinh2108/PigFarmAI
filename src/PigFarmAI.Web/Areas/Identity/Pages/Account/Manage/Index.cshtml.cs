using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account.Manage;

[Authorize]
[RequestSizeLimit(15 * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 15 * 1024 * 1024)]
public class IndexModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<IndexModel> logger,
    AccountAvatarStore avatars) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly ILogger<IndexModel> _logger = logger;

    public string AccountId { get; private set; } = string.Empty;
    public bool HasAvatar { get; private set; }
    [TempData] public string? AvatarError { get; set; }

    public string Username { get; private set; } = string.Empty;
    public string AccountName { get; private set; } = "Người dùng";
    public string AccountEmail { get; private set; } = string.Empty;
    public string RoleLabel { get; private set; } = "Thành viên";
    public string RoleCode { get; private set; } = string.Empty;
    public bool EmailConfirmed { get; private set; }
    public bool TwoFactorEnabled { get; private set; }
    public string? CurrentPhoneNumber { get; private set; }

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

    public async Task<IActionResult> OnGetAvatarAsync(CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is not { DangHoatDong: true }) return NotFound();

        var image = await avatars.ReadAsync(user.Id, cancellationToken);
        if (image == null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(image.Value.Bytes, image.Value.ContentType);
    }

    public async Task<IActionResult> OnPostUploadAvatarAsync(IFormFile? avatarFile, CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is not { DangHoatDong: true }) return Forbid();

        try
        {
            if (avatarFile == null || avatarFile.Length <= 0)
                AvatarError = "Vui lòng chọn một tệp ảnh JPG hoặc PNG.";
            else if (avatarFile.Length > AccountAvatarStore.MaxBytes)
                AvatarError = $"Ảnh tải lên quá lớn ({avatarFile.Length / (1024d * 1024d):0.##} MB). Hãy chọn ảnh JPG hoặc PNG tối đa 2 MB.";
            else if (!await avatars.SaveAsync(user.Id, avatarFile, cancellationToken))
                AvatarError = "Định dạng ảnh không hợp lệ. Hãy chọn ảnh JPG hoặc PNG tối đa 2 MB.";
            else
                StatusMessage = "Đã cập nhật ảnh đại diện.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Không thể lưu ảnh đại diện của tài khoản {AccountId}.", user.Id);
            AvatarError = "Không thể lưu ảnh đại diện. Vui lòng thử lại.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRemoveAvatarAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is not { DangHoatDong: true }) return Forbid();

        try
        {
            avatars.Remove(user.Id);
            StatusMessage = "Đã gỡ ảnh đại diện.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Không thể gỡ ảnh đại diện của tài khoản {AccountId}.", user.Id);
            AvatarError = "Không thể gỡ ảnh đại diện. Vui lòng thử lại.";
        }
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
        AccountId = user.Id;
        HasAvatar = avatars.Exists(user.Id);
        Username = user.UserName ?? "";
        AccountName = string.IsNullOrWhiteSpace(user.HoTen) ? user.UserName ?? "Người dùng" : user.HoTen;
        AccountEmail = user.Email ?? user.UserName ?? "";
        EmailConfirmed = user.EmailConfirmed;
        TwoFactorEnabled = await _userManager.GetTwoFactorEnabledAsync(user);
        CurrentPhoneNumber = await _userManager.GetPhoneNumberAsync(user);
        var roles = await _userManager.GetRolesAsync(user);
        RoleCode = roles.FirstOrDefault() ?? string.Empty;
        RoleLabel = RoleCode switch
        {
            AppRoles.Admin => "Quản trị viên",
            AppRoles.ChuTrai => "Chủ trang trại",
            AppRoles.QuanLy => "Quản lý",
            AppRoles.NhanVien => "Nhân viên",
            _ => "Chưa gán vai trò"
        };
    }
}

