using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class VerifyOtpModel(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IOtpService otpService,
    IMemoryCache cache,
    ILogger<VerifyOtpModel> logger) : PageModel
{
    private static readonly object SendLock = new();

    [BindProperty, Required(ErrorMessage = "Vui lòng nhập mã OTP.")]
    [RegularExpression("[0-9]{6}", ErrorMessage = "Mã OTP phải có 6 chữ số.")]
    public string Otp { get; set; } = "";

    public string? Email { get; private set; }
    public bool EmailConfirmed { get; private set; }
    [TempData] public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        LoadEmail(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        LoadEmail(user);
        if (EmailConfirmed || string.IsNullOrWhiteSpace(Email) || !ModelState.IsValid) return Page();

        if (!otpService.Validate(Email, Otp))
        {
            ModelState.AddModelError(nameof(Otp), "Mã OTP không hợp lệ hoặc đã hết hạn. Bạn có thể yêu cầu mã mới.");
            return Page();
        }

        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var result = await users.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Không thể xác thực email. Vui lòng yêu cầu mã mới và thử lại.");
            return Page();
        }

        await signIn.RefreshSignInAsync(user);
        StatusMessage = "Đã xác thực email.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResendAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        LoadEmail(user);
        ModelState.Clear();
        Otp = "";
        if (EmailConfirmed || string.IsNullOrWhiteSpace(Email)) return Page();

        var key = $"account-email-otp-send:{user.Id}";
        lock (SendLock)
        {
            if (cache.TryGetValue(key, out _))
            {
                ModelState.AddModelError(string.Empty, "Vui lòng chờ 30 giây trước khi yêu cầu mã mới.");
                return Page();
            }
            cache.Set(key, true, TimeSpan.FromSeconds(30));
        }

        try
        {
            await otpService.GenerateAndSendAsync(Email);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Không thể gửi mã xác thực email cho tài khoản {UserId}.", user.Id);
            ModelState.AddModelError(string.Empty, "Không thể gửi mã OTP. Vui lòng thử lại sau.");
            return Page();
        }
        StatusMessage = "Đã gửi mã xác thực. Vui lòng kiểm tra hộp thư.";
        return RedirectToPage();
    }

    private void LoadEmail(ApplicationUser user)
    {
        Email = user.Email;
        EmailConfirmed = user.EmailConfirmed;
    }
}
