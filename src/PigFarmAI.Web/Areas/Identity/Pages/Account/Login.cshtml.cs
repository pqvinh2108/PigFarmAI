using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

public class LoginModel(SignInManager<ApplicationUser> signInManager, ILogger<LoginModel> logger,
    AdminTelemetryService telemetry, LoginEmailOtp emailOtp) : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly ILogger<LoginModel> _logger = logger;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public IList<AuthenticationScheme> ExternalLogins { get; set; } = [];

    public string? ReturnUrl { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập Email")]
        [EmailAddress(ErrorMessage = "Địa chỉ Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Ghi nhớ đăng nhập")]
        public bool RememberMe { get; set; }
    }

    public async Task OnGetAsync(string? returnUrl = null)
    {
        if (!string.IsNullOrEmpty(ErrorMessage))
        {
            ModelState.AddModelError(string.Empty, ErrorMessage);
        }

        returnUrl ??= Url.Content("~/");

        // Clear existing external cookie to ensure a clean login process
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/");
        ReturnUrl = returnUrl;

        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

        if (ModelState.IsValid)
        {
            var account = await _signInManager.UserManager.FindByEmailAsync(Input.Email.Trim());
            if (account != null && !account.DangHoatDong)
            {
                await telemetry.RecordLoginAsync(account.Id, "LOCKED", Request.Headers.UserAgent.ToString());
                ModelState.AddModelError(string.Empty, "Tài khoản đã tạm khóa. Vui lòng liên hệ quản trị viên.");
                return Page();
            }
            // Form nhận email; tên đăng nhập có thể khác email (tài khoản do admin tạo).
            var result = account == null ? Microsoft.AspNetCore.Identity.SignInResult.Failed
                : await _signInManager.PasswordSignInAsync(account, Input.Password, Input.RememberMe, lockoutOnFailure: true);
            await telemetry.RecordLoginAsync(account?.Id,
                result.Succeeded ? "SUCCESS" : result.RequiresTwoFactor ? "TWO_FACTOR"
                : result.IsLockedOut ? "LOCKED" : "FAILED", Request.Headers.UserAgent.ToString());
            if (result.Succeeded)
            {
                _logger.LogInformation("Người dùng {Email} đã đăng nhập thành công.", Input.Email);
                return LocalRedirect(returnUrl);
            }
            if (result.RequiresTwoFactor)
            {
                if (account != null && await LoginEmailOtp.IsEmailAsync(_signInManager.UserManager, account))
                    TempData["OtpError"] = await emailOtp.SendAsync(account, "login");
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
            }
            if (result.IsLockedOut)
            {
                _logger.LogWarning("Tài khoản {Email} bị tạm khóa.", Input.Email);
                return RedirectToPage("./Lockout");
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Tài khoản hoặc mật khẩu không chính xác. Vui lòng thử lại.");
                return Page();
            }
        }

        return Page();
    }
}

