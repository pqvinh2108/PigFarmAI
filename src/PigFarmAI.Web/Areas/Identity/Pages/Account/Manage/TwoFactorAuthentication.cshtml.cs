using PigFarmAI.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account.Manage;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TwoFactorAuthenticationModel(UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn, LoginEmailOtp otp) : PageModel
{
    public string AccountName { get; private set; } = "";
    public int Lifetime { get; private set; }
    public bool Enabled { get; private set; }
    public bool UseEmail { get; private set; }
    public bool Sent { get; private set; }
    public int WaitSeconds { get; private set; }
    public string[]? Codes { get; private set; }
    public int Remaining { get; private set; }
    public string? Email { get; private set; }

    public Task<IActionResult> OnGetAsync() => LoadAsync(null, null);
    public Task<IActionResult> OnPostAsync(string actionName, string? code) => LoadAsync(actionName, code);

    private async Task<IActionResult> LoadAsync(string? actionName, string? code)
    {
        var user = await users.GetUserAsync(User);
        if (user is null || !user.DangHoatDong) return Challenge();
        Enabled = await users.GetTwoFactorEnabledAsync(user);
        Email = user.Email;
        AccountName = user.HoTen ?? user.UserName ?? "Người dùng";
        Remaining = await users.CountRecoveryCodesAsync(user);
        UseEmail = !Enabled || await LoginEmailOtp.IsEmailAsync(users, user);
        var purpose = Enabled ? "renew" : "setup";
        WaitSeconds = otp.WaitSeconds(user, purpose);
        Lifetime = otp.Lifetime(user, purpose);
        Sent = Lifetime > 0;
        if (actionName == null) return Page();
        if (await users.IsLockedOutAsync(user)) return RedirectToPage("../Lockout");
        if (actionName == "send" && UseEmail)
        {
            var error = await otp.SendAsync(user, purpose);
            if (error != null) ModelState.AddModelError("", error);
            WaitSeconds = otp.WaitSeconds(user, purpose);
            Lifetime = otp.Lifetime(user, purpose);
            Sent = Lifetime > 0;
            return Page();
        }
        if (Enabled ? actionName != "renew" : actionName != "enable") return BadRequest();
        Sent = true;
        var token = code?.Replace(" ", "").Replace("-", "");
        if (token?.Length != 6 || !token.All(char.IsAsciiDigit) ||
            !(UseEmail ? otp.Check(user, purpose, token) : await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, token)))
        {
            await users.AccessFailedAsync(user);
            if (await users.IsLockedOutAsync(user)) return RedirectToPage("../Lockout");
            ModelState.AddModelError("", "Mã chưa đúng hoặc đã hết hạn. Hãy nhập mã mới nhất.");
            return Page();
        }
        if (!(await users.ResetAccessFailedCountAsync(user)).Succeeded) return ConflictResultPage();
        if (!Enabled)
        {
            if (!user.EmailConfirmed)
            {
                var confirmation = await users.GenerateEmailConfirmationTokenAsync(user);
                if (!(await users.ConfirmEmailAsync(user, confirmation)).Succeeded) return ConflictResultPage();
            }
            if (!(await users.SetAuthenticationTokenAsync(user, LoginEmailOtp.Provider, LoginEmailOtp.Method, "email")).Succeeded)
                return ConflictResultPage();
            if (!(await users.SetTwoFactorEnabledAsync(user, true)).Succeeded) return ConflictResultPage();
            await signIn.RefreshSignInAsync(user);
            Enabled = true;
            Sent = false;
        }
        Codes = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))?.ToArray();
        if (Codes == null) ModelState.AddModelError("", "2FA đang bật. Vui lòng tạo lại mã dự phòng.");
        return Page();
    }

    private IActionResult ConflictResultPage() => StatusCode(409, "Tài khoản đã thay đổi. Vui lòng tải lại trang.");
}
