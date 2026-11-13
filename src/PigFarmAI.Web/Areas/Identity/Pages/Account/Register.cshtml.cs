using PigFarmAI.Web.Models;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Services;


namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IMemoryCache cache,
    IWebHostEnvironment env,
    ILogger<RegisterModel> logger,
    IAppEmailSender emailSender) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly IMemoryCache _cache = cache;
    private readonly IWebHostEnvironment _env = env;
    private readonly ILogger<RegisterModel> _logger = logger;
    private readonly IAppEmailSender _emailSender = emailSender;

    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(30);
    private const int MaxOtpAttempts = 5;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
        [StringLength(120, ErrorMessage = "Họ và tên tối đa 120 ký tự.")]
        [Display(Name = "Họ và tên")]
        public string HoTen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập địa chỉ email")]
        [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ")]
        [Display(Name = "Địa chỉ email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [StringLength(100, ErrorMessage = "{0} phải có từ {2} đến {1} ký tự.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu")]
        [DataType(DataType.Password)]
        [Display(Name = "Xác nhận mật khẩu")]
        [Compare("Password", ErrorMessage = "Mật khẩu xác nhận không khớp.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public sealed record OtpStartRequest(string? HoTen, string? Email, string? Password, string? ConfirmPassword, string? ReturnUrl);
    public sealed record OtpVerifyRequest(string? ChallengeId, string? Code);
    public sealed record OtpResendRequest(string? ChallengeId);

    private sealed class PendingOtpChallenge
    {
        public string HoTen { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ReturnUrl { get; set; } = "/";
        public string OtpCode { get; set; } = string.Empty;
        public DateTime ExpiresAtUtc { get; set; }
        public DateTime ResendAvailableAtUtc { get; set; }
        public int Attempts { get; set; }
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
    }

    // Fallback khi trình duyệt không dùng JS: vẫn giữ luồng đăng ký chuẩn
    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;

        if (!ModelState.IsValid) return Page();

        var email = Input.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            HoTen = Input.HoTen.Trim(),
            EmailConfirmed = true,
            DangHoatDong = true
        };

        var result = await _userManager.CreateAsync(user, Input.Password);
        if (result.Succeeded)
        {
            _logger.LogInformation("Người dùng {Email} đã đăng ký tài khoản mới.", email);
            await _signInManager.SignInAsync(user, isPersistent: false);
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Index", "Home");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, TranslateError(error));
        }
        return Page();
    }

    public async Task<IActionResult> OnPostRequestOtpAsync([FromBody] OtpStartRequest? request)
    {
        if (request == null)
            return BadRequest(new { ok = false, message = "Dữ liệu đăng ký không hợp lệ." });

        var fieldErrors = new Dictionary<string, string>();
        var hoTen = (request.HoTen ?? "").Trim();
        var email = (request.Email ?? "").Trim();
        var password = request.Password ?? "";
        var confirmPassword = request.ConfirmPassword ?? "";

        if (string.IsNullOrWhiteSpace(hoTen))
            fieldErrors["HoTen"] = "Vui lòng nhập họ và tên.";
        else if (hoTen.Length > 120)
            fieldErrors["HoTen"] = "Họ và tên tối đa 120 ký tự.";

        if (string.IsNullOrWhiteSpace(email))
            fieldErrors["Email"] = "Vui lòng nhập địa chỉ email.";
        else if (!new EmailAddressAttribute().IsValid(email))
            fieldErrors["Email"] = "Địa chỉ email không hợp lệ.";

        if (string.IsNullOrWhiteSpace(password))
            fieldErrors["Password"] = "Vui lòng nhập mật khẩu.";
        else if (password.Length < 6 || password.Length > 100)
            fieldErrors["Password"] = "Mật khẩu phải có từ 6 đến 100 ký tự.";

        if (string.IsNullOrWhiteSpace(confirmPassword))
            fieldErrors["ConfirmPassword"] = "Vui lòng xác nhận mật khẩu.";
        else if (password != confirmPassword)
            fieldErrors["ConfirmPassword"] = "Mật khẩu xác nhận không khớp.";

        if (fieldErrors.Count > 0)
            return BadRequest(new { ok = false, fieldErrors });

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser != null)
        {
            fieldErrors["Email"] = "Email này đã được đăng ký trong hệ thống.";
            return BadRequest(new { ok = false, fieldErrors });
        }

        // Kiểm tra trước quy tắc mật khẩu của Identity để báo lỗi ngay trước khi gửi OTP
        var candidateUser = new ApplicationUser { UserName = email, Email = email, HoTen = hoTen };
        foreach (var validator in _userManager.PasswordValidators)
        {
            var pwCheck = await validator.ValidateAsync(_userManager, candidateUser, password);
            if (!pwCheck.Succeeded)
            {
                fieldErrors["Password"] = string.Join(" ", pwCheck.Errors.Select(TranslateError));
                return BadRequest(new { ok = false, fieldErrors });
            }
        }

        var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var challengeId = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var returnUrl = !string.IsNullOrWhiteSpace(request.ReturnUrl) && Url.IsLocalUrl(request.ReturnUrl)
            ? request.ReturnUrl
            : Url.Content("~/");

        var challenge = new PendingOtpChallenge
        {
            HoTen = hoTen,
            Email = email,
            Password = password,
            ReturnUrl = returnUrl,
            OtpCode = otp,
            ExpiresAtUtc = now.Add(OtpLifetime),
            ResendAvailableAtUtc = now.Add(ResendCooldown),
            Attempts = 0
        };

        _cache.Set(CacheKey(challengeId), challenge, OtpLifetime);
        _logger.LogInformation("Đã tạo mã OTP xác thực đăng ký cho {Email} (Challenge: {ChallengeId}).", email, challengeId);

        // Gửi email chứa mã OTP thực tế qua Gmail SMTP
        try
        {
            var emailSubject = "PigFarm AI - Mã xác thực OTP đăng ký tài khoản";
            var emailBody = $@"
<div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 560px; margin: 0 auto; background-color: #ffffff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden;"">
    <div style=""background: linear-gradient(135deg, #166534 0%, #15803d 100%); padding: 28px 24px; text-align: center; color: #ffffff;"">
        <h1 style=""margin: 0; font-size: 22px; font-weight: 700;"">PigFarm AI</h1>
        <p style=""margin: 6px 0 0 0; font-size: 13px; opacity: 0.9;"">Hệ thống Quản lý Trang trại Thông minh</p>
    </div>
    <div style=""padding: 28px 24px; color: #1e293b;"">
        <p style=""margin: 0 0 14px 0; font-size: 15px;"">Xin chào <strong>{System.Net.WebUtility.HtmlEncode(hoTen)}</strong>,</p>
        <p style=""margin: 0 0 20px 0; font-size: 14px; line-height: 1.6; color: #475569;"">Bạn vừa yêu cầu đăng ký tài khoản tại <strong>PigFarm AI</strong>. Vui lòng sử dụng mã xác thực OTP sau để hoàn tất quá trình đăng ký:</p>
        
        <div style=""text-align: center; margin: 24px 0; padding: 18px; background-color: #f0fdf4; border: 2px dashed #86efac; border-radius: 8px;"">
            <span style=""font-family: Consolas, monospace, sans-serif; font-size: 34px; font-weight: 700; letter-spacing: 6px; color: #15803d;"">{otp}</span>
            <p style=""margin: 8px 0 0 0; font-size: 12px; color: #166534;"">Mã có hiệu lực trong vòng <strong>5 phút</strong></p>
        </div>
        
        <p style=""margin: 0 0 10px 0; font-size: 13px; color: #dc2626; line-height: 1.5;"">
            ⚠️ <strong>Bảo mật:</strong> Tuyệt đối không cung cấp mã OTP này cho bất kỳ ai để đảm bảo an toàn cho tài khoản.
        </p>
        <p style=""margin: 0; font-size: 12px; color: #94a3b8;"">Nếu bạn không gửi yêu cầu này, vui lòng bỏ qua email.</p>
    </div>
    <div style=""background-color: #f8fafc; padding: 14px 24px; border-top: 1px solid #e2e8f0; text-align: center; font-size: 12px; color: #94a3b8;"">
        © {DateTime.UtcNow.Year} PigFarm AI · Hỗ trợ vận hành trang trại liên tục.
    </div>
</div>";

            await _emailSender.SendAsync(email, emailSubject, emailBody);
            _logger.LogInformation("Đã gửi email OTP thật thành công tới {Email}", email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email OTP thật tới {Email}", email);
            _cache.Remove(CacheKey(challengeId));
            return BadRequest(new { ok = false, message = "Không thể gửi email OTP qua máy chủ Gmail. Vui lòng kiểm tra lại địa chỉ email hoặc thử lại sau." });
        }

        return new JsonResult(new
        {
            ok = true,
            challengeId,
            maskedEmail = MaskEmail(email),
            expiresInSeconds = (int)OtpLifetime.TotalSeconds,
            cooldownSeconds = (int)ResendCooldown.TotalSeconds,
            devOtpHint = (string?)null
        });
    }

    public async Task<IActionResult> OnPostVerifyOtpAsync([FromBody] OtpVerifyRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.ChallengeId))
            return BadRequest(new { ok = false, message = "Phiên xác thực OTP không hợp lệ hoặc đã hết hạn." });

        var key = CacheKey(request.ChallengeId.Trim());
        if (!_cache.TryGetValue(key, out PendingOtpChallenge? challenge) || challenge == null)
            return BadRequest(new { ok = false, message = "Mã OTP đã hết hạn. Vui lòng yêu cầu gửi lại mã mới." });

        if (DateTime.UtcNow > challenge.ExpiresAtUtc)
        {
            _cache.Remove(key);
            return BadRequest(new { ok = false, message = "Mã OTP đã hết hạn. Vui lòng đóng hộp thoại và đăng ký lại." });
        }

        var submittedCode = (request.Code ?? "").Trim();
        if (submittedCode.Length != 6 || !submittedCode.All(char.IsDigit))
            return BadRequest(new { ok = false, message = "Vui lòng nhập đủ 6 chữ số OTP." });

        if (challenge.Attempts >= MaxOtpAttempts)
        {
            _cache.Remove(key);
            return BadRequest(new { ok = false, message = "Bạn đã nhập sai quá số lần quy định. Vui lòng tạo lại yêu cầu mới.", locked = true });
        }

        var isMatch = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(submittedCode),
            Encoding.UTF8.GetBytes(challenge.OtpCode));

        if (!isMatch)
        {
            challenge.Attempts++;
            var remaining = MaxOtpAttempts - challenge.Attempts;
            if (remaining <= 0)
            {
                _cache.Remove(key);
                return BadRequest(new { ok = false, message = "Nhập sai OTP quá 5 lần. Phiên xác thực đã bị hủy.", locked = true });
            }

            _cache.Set(key, challenge, challenge.ExpiresAtUtc - DateTime.UtcNow);
            return BadRequest(new { ok = false, message = $"Mã OTP chưa chính xác. Bạn còn {remaining} lần thử." });
        }

        var user = new ApplicationUser
        {
            UserName = challenge.Email,
            Email = challenge.Email,
            HoTen = challenge.HoTen,
            EmailConfirmed = true,
            DangHoatDong = true
        };

        var createResult = await _userManager.CreateAsync(user, challenge.Password);
        if (!createResult.Succeeded)
        {
            var errMsg = string.Join(" ", createResult.Errors.Select(TranslateError));
            return BadRequest(new { ok = false, message = errMsg });
        }

        _cache.Remove(key);
        await _signInManager.SignInAsync(user, isPersistent: false);
        _logger.LogInformation("Người dùng {Email} đã xác thực OTP và đăng ký thành công.", challenge.Email);

        return new JsonResult(new
        {
            ok = true,
            redirectUrl = challenge.ReturnUrl
        });
    }

    public async Task<IActionResult> OnPostResendOtpAsync([FromBody] OtpResendRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.ChallengeId))
            return BadRequest(new { ok = false, message = "Phiên xác thực không tồn tại." });

        var key = CacheKey(request.ChallengeId.Trim());
        if (!_cache.TryGetValue(key, out PendingOtpChallenge? challenge) || challenge == null)
            return BadRequest(new { ok = false, message = "Phiên xác thực đã hết hạn. Vui lòng gửi lại form đăng ký." });

        var now = DateTime.UtcNow;
        if (now < challenge.ResendAvailableAtUtc)
        {
            var waitSec = (int)Math.Ceiling((challenge.ResendAvailableAtUtc - now).TotalSeconds);
            return BadRequest(new { ok = false, message = $"Vui lòng chờ {waitSec} giây trước khi gửi lại mã." });
        }

        var newOtp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        challenge.OtpCode = newOtp;
        challenge.ExpiresAtUtc = now.Add(OtpLifetime);
        challenge.ResendAvailableAtUtc = now.Add(ResendCooldown);
        challenge.Attempts = 0;

        _cache.Set(key, challenge, OtpLifetime);
        _logger.LogInformation("Đã cấp lại mã OTP mới cho {Email}.", challenge.Email);

        try
        {
            var emailSubject = "PigFarm AI - Cấp lại mã xác thực OTP đăng ký";
            var emailBody = $@"
<div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 560px; margin: 0 auto; background-color: #ffffff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden;"">
    <div style=""background: linear-gradient(135deg, #166534 0%, #15803d 100%); padding: 28px 24px; text-align: center; color: #ffffff;"">
        <h1 style=""margin: 0; font-size: 22px; font-weight: 700;"">PigFarm AI</h1>
        <p style=""margin: 6px 0 0 0; font-size: 13px; opacity: 0.9;"">Cấp lại mã xác thực OTP</p>
    </div>
    <div style=""padding: 28px 24px; color: #1e293b;"">
        <p style=""margin: 0 0 14px 0; font-size: 15px;"">Xin chào <strong>{System.Net.WebUtility.HtmlEncode(challenge.HoTen)}</strong>,</p>
        <p style=""margin: 0 0 20px 0; font-size: 14px; line-height: 1.6; color: #475569;"">Đây là mã OTP mới được tạo theo yêu cầu gửi lại của bạn để đăng ký tài khoản tại <strong>PigFarm AI</strong>:</p>
        
        <div style=""text-align: center; margin: 24px 0; padding: 18px; background-color: #f0fdf4; border: 2px dashed #86efac; border-radius: 8px;"">
            <span style=""font-family: Consolas, monospace, sans-serif; font-size: 34px; font-weight: 700; letter-spacing: 6px; color: #15803d;"">{newOtp}</span>
            <p style=""margin: 8px 0 0 0; font-size: 12px; color: #166534;"">Mã có hiệu lực trong vòng <strong>5 phút</strong></p>
        </div>
        
        <p style=""margin: 0 0 10px 0; font-size: 13px; color: #dc2626; line-height: 1.5;"">
            ⚠️ <strong>Bảo mật:</strong> Tuyệt đối không cung cấp mã OTP này cho bất kỳ ai để đảm bảo an toàn cho tài khoản.
        </p>
        <p style=""margin: 0; font-size: 12px; color: #94a3b8;"">Nếu bạn không gửi yêu cầu này, vui lòng bỏ qua email.</p>
    </div>
    <div style=""background-color: #f8fafc; padding: 14px 24px; border-top: 1px solid #e2e8f0; text-align: center; font-size: 12px; color: #94a3b8;"">
        © {DateTime.UtcNow.Year} PigFarm AI · Hỗ trợ vận hành trang trại liên tục.
    </div>
</div>";

            await _emailSender.SendAsync(challenge.Email, emailSubject, emailBody);
            _logger.LogInformation("Đã gửi email cấp lại OTP thật tới {Email}", challenge.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email cấp lại OTP thật tới {Email}", challenge.Email);
            return BadRequest(new { ok = false, message = "Không thể gửi lại email OTP qua máy chủ Gmail. Vui lòng thử lại sau." });
        }

        return new JsonResult(new
        {
            ok = true,
            expiresInSeconds = (int)OtpLifetime.TotalSeconds,
            cooldownSeconds = (int)ResendCooldown.TotalSeconds,
            devOtpHint = (string?)null
        });
    }

    private static string CacheKey(string challengeId) => $"pigfarm:reg-otp:{challengeId}";

    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 1) return email;
        return $"{email[0]}***{email[at..]}";
    }

    private static string TranslateError(IdentityError error) => error.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Email này đã được đăng ký trong hệ thống.",
        "PasswordTooShort" => "Mật khẩu phải có ít nhất 6 ký tự.",
        "PasswordRequiresDigit" => "Mật khẩu phải chứa ít nhất một chữ số (0-9).",
        "PasswordRequiresLower" => "Mật khẩu phải chứa ít nhất một chữ cái thường (a-z).",
        "PasswordRequiresUpper" => "Mật khẩu phải chứa ít nhất một chữ cái in hoa (A-Z).",
        "PasswordRequiresNonAlphanumeric" => "Mật khẩu phải chứa ít nhất một ký tự đặc biệt.",
        _ => error.Description
    };
}
