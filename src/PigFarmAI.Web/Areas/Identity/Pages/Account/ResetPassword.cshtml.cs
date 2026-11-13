using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using PigFarmAI.Web.Models;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ResetPasswordModel(
    UserManager<ApplicationUser> userManager,
    ILogger<ResetPasswordModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly ILogger<ResetPasswordModel> _logger = logger;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsResetSuccess { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập địa chỉ email")]
        [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ")]
        [Display(Name = "Địa chỉ email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        [StringLength(100, ErrorMessage = "{0} phải có từ {2} đến {1} ký tự.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu mới")]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Xác nhận mật khẩu")]
        [Compare("Password", ErrorMessage = "Mật khẩu xác nhận không khớp.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required]
        public string Code { get; set; } = string.Empty;
    }

    public IActionResult OnGet(string? code = null, string? email = null)
    {
        if (code == null)
        {
            return BadRequest("Mã xác thực đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.");
        }

        Input = new InputModel
        {
            Code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code)),
            Email = email ?? string.Empty
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var user = await _userManager.FindByEmailAsync(Input.Email.Trim());
        if (user == null)
        {
            // Tránh user enumeration
            IsResetSuccess = true;
            return Page();
        }

        var result = await _userManager.ResetPasswordAsync(user, Input.Code, Input.Password);
        if (result.Succeeded)
        {
            _logger.LogInformation("Người dùng {Email} đã đặt lại mật khẩu thành công qua email.", user.Email);
            IsResetSuccess = true;
            return Page();
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, TranslateError(error));
        }

        return Page();
    }

    private static string TranslateError(IdentityError error) => error.Code switch
    {
        "InvalidToken" => "Mã xác thực đã hết hạn hoặc không hợp lệ. Vui lòng yêu cầu lại liên kết mới.",
        "PasswordTooShort" => "Mật khẩu phải có ít nhất 6 ký tự.",
        "PasswordRequiresDigit" => "Mật khẩu phải chứa ít nhất một chữ số (0-9).",
        "PasswordRequiresLower" => "Mật khẩu phải chứa ít nhất một chữ cái thường (a-z).",
        "PasswordRequiresUpper" => "Mật khẩu phải chứa ít nhất một chữ cái in hoa (A-Z).",
        "PasswordRequiresNonAlphanumeric" => "Mật khẩu phải chứa ít nhất một ký tự đặc biệt.",
        _ => error.Description
    };
}

