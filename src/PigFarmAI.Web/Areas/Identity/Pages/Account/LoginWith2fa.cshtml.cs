using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

[AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LoginWith2faModel(SignInManager<ApplicationUser> signIn, AdminTelemetryService telemetry, LoginEmailOtp emailOtp) : PageModel
{
    [BindProperty(SupportsGet = true)] public bool RememberMe { get; set; }
    [BindProperty(SupportsGet = true)] public bool Recovery { get; set; }
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    [BindProperty] public bool Trust { get; set; }
    public string? Destination { get; private set; }
    public int Lifetime { get; private set; }
    public int WaitSeconds { get; private set; }

    private async Task<ApplicationUser?> LoadAsync()
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is not { DangHoatDong: true, TwoFactorEnabled: true }) return null;
        if (await LoginEmailOtp.IsEmailAsync(signIn.UserManager, user))
        {
            var address = user.Email ?? "";
            var at = address.LastIndexOf('@');
            Destination = at > 0 ? $"{address[0]}***{address[at..]}" : "email của bạn";
            Lifetime = emailOtp.Lifetime(user, "login");
            WaitSeconds = emailOtp.WaitSeconds(user, "login");
        }
        return user;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await LoadAsync() == null) return RedirectToPage("./Login");
        if (TempData["OtpError"] is string error) ModelState.AddModelError("", error);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? code, bool resend)
    {
        var user = await LoadAsync();
        if (user == null) return RedirectToPage("./Login");
        if (await signIn.UserManager.IsLockedOutAsync(user)) return RedirectToPage("./Lockout");
        if (resend && Destination != null && !Recovery)
        {
            var error = await emailOtp.SendAsync(user, "login");
            if (error != null) ModelState.AddModelError("", error);
            Lifetime = emailOtp.Lifetime(user, "login");
            WaitSeconds = emailOtp.WaitSeconds(user, "login");
            return Page();
        }
        var value = code?.Trim().Replace(" ", "") ?? "";
        if (!Recovery) value = value.Replace("-", "");
        if (value.Length == 0 || (!Recovery && (value.Length != 6 || !value.All(char.IsAsciiDigit))))
        {
            ModelState.AddModelError("", Recovery ? "Hãy nhập mã dự phòng." : "Hãy nhập đủ 6 chữ số.");
            return Page();
        }
        var result = Recovery
            ? await signIn.TwoFactorRecoveryCodeSignInAsync(value)
            : Destination != null
                ? await signIn.TwoFactorSignInAsync(LoginEmailOtp.Provider, value, RememberMe, Trust)
                : await signIn.TwoFactorAuthenticatorSignInAsync(value, RememberMe, Trust);
        await telemetry.RecordLoginAsync(user.Id, result.Succeeded ? "SUCCESS" :
            result.IsLockedOut ? "LOCKED" : "FAILED", Request.Headers.UserAgent.ToString());
        if (result.Succeeded) return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "~/");
        if (result.IsLockedOut) return RedirectToPage("./Lockout");
        ModelState.AddModelError("", Recovery ? "Mã không đúng hoặc đã được dùng." : "Mã không đúng hoặc đã hết hạn. Hãy thử mã mới nhất.");
        return Page();
    }
}
