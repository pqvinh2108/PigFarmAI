using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account
{
    public class VerifyOtpModel : PageModel
    {
        private readonly IOtpService _otpService;
        private readonly UserManager<ApplicationUser> _userManager;

        public VerifyOtpModel(IOtpService otpService,
                              UserManager<ApplicationUser> userManager)
        {
            _otpService = otpService;
            _userManager = userManager;
        }

        [BindProperty]
        public string Otp { get; set; } = string.Empty;

        public async Task<IActionResult> OnPostResendAsync()
        {
            var email = TempData["PendingEmail"] as string;
            if (!string.IsNullOrWhiteSpace(email))
                await _otpService.GenerateAndSendAsync(email);
            // giữ lại email để lần kiểm tra tiếp theo
            TempData["PendingEmail"] = email;
            ModelState.AddModelError(string.Empty, "Mã OTP mới đã được gửi. Vui lòng kiểm tra email.");
            return Page();
        }

    }
}