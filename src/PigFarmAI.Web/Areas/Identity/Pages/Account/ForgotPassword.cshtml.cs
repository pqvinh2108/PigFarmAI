using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ForgotPasswordModel(
    UserManager<ApplicationUser> userManager,
    IAppEmailSender emailSender,
    ILogger<ForgotPasswordModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly IAppEmailSender _emailSender = emailSender;
    private readonly ILogger<ForgotPasswordModel> _logger = logger;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Submitted { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập địa chỉ email")]
        [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ")]
        [Display(Name = "Địa chỉ email đăng nhập")]
        public string Email { get; set; } = string.Empty;
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var email = Input.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);

        // Chỉ gửi email nếu tài khoản tồn tại và đang hoạt động
        if (user != null && user.DangHoatDong)
        {
            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = Url.Page(
                "/Account/ResetPassword",
                pageHandler: null,
                values: new { area = "Identity", code = encodedCode, email = user.Email },
                protocol: Request.Scheme);

            var emailBody = $@"
<div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 560px; margin: 0 auto; background-color: #ffffff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden;"">
    <div style=""background: linear-gradient(135deg, #166534 0%, #15803d 100%); padding: 28px 24px; text-align: center; color: #ffffff;"">
        <h1 style=""margin: 0; font-size: 22px; font-weight: 700;"">PigFarm AI</h1>
        <p style=""margin: 6px 0 0 0; font-size: 13px; opacity: 0.9;"">Khôi phục quyền truy cập tài khoản</p>
    </div>
    <div style=""padding: 28px 24px; color: #1e293b;"">
        <p style=""margin: 0 0 14px 0; font-size: 15px;"">Xin chào <strong>{HtmlEncoder.Default.Encode(user.HoTen ?? user.UserName ?? "Quý khách")}</strong>,</p>
        <p style=""margin: 0 0 20px 0; font-size: 14px; line-height: 1.6; color: #475569;"">Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản <strong>{HtmlEncoder.Default.Encode(user.Email ?? "")}</strong> tại hệ thống PigFarm AI. Vui lòng bấm vào nút bên dưới để tạo mật khẩu mới:</p>
        
        <div style=""text-align: center; margin: 26px 0;"">
            <a href=""{HtmlEncoder.Default.Encode(callbackUrl ?? "")}"" style=""display: inline-block; background-color: #15803d; color: #ffffff; font-weight: 600; font-size: 15px; padding: 14px 28px; text-decoration: none; border-radius: 8px; box-shadow: 0 2px 4px rgba(21, 128, 61, 0.2);"">Đặt lại mật khẩu ngay</a>
        </div>
        
        <p style=""margin: 0 0 10px 0; font-size: 13px; color: #64748b; line-height: 1.5;"">
            Hoặc sao chép liên kết này vào trình duyệt:<br/>
            <a href=""{HtmlEncoder.Default.Encode(callbackUrl ?? "")}"" style=""color: #15803d; word-break: break-all; font-size: 12px;"">{HtmlEncoder.Default.Encode(callbackUrl ?? "")}</a>
        </p>
        <p style=""margin: 20px 0 0 0; font-size: 12px; color: #94a3b8;"">Liên kết này chỉ dùng được một lần. Nếu bạn không yêu cầu đặt lại mật khẩu, xin hãy bỏ qua email này.</p>
    </div>
    <div style=""background-color: #f8fafc; padding: 14px 24px; border-top: 1px solid #e2e8f0; text-align: center; font-size: 12px; color: #94a3b8;"">
        © {DateTime.UtcNow.Year} PigFarm AI · Hỗ trợ vận hành trang trại liên tục.
    </div>
</div>";

            try
            {
                await _emailSender.SendAsync(user.Email!, "PigFarm AI - Hướng dẫn đặt lại mật khẩu", emailBody);
                _logger.LogInformation("Đã gửi email đặt lại mật khẩu tới {Email}", user.Email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi gửi email đặt lại mật khẩu tới {Email}", user.Email);
                ModelState.AddModelError(string.Empty, "Không thể gửi email qua máy chủ Gmail. Vui lòng thử lại sau.");
                return Page();
            }
        }
        else
        {
            _logger.LogWarning("Yêu cầu quên mật khẩu cho email không tồn tại hoặc tài khoản bị khóa: {Email}", email);
        }

        Submitted = true;
        return Page();
    }
}

