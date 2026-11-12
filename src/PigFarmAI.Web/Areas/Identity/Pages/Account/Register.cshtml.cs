using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Models;

namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IMemoryCache cache,
    IWebHostEnvironment env,
    ILogger<RegisterModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly IMemoryCache _cache = cache;
    private readonly IWebHostEnvironment _env = env;
    private readonly ILogger<RegisterModel> _logger = logger;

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

        return new JsonResult(new
        {
            ok = true,
            challengeId,
            maskedEmail = MaskEmail(email),
            expiresInSeconds = (int)OtpLifetime.TotalSeconds,
            cooldownSeconds = (int)ResendCooldown.TotalSeconds,
            devOtpHint = _env.IsDevelopment() ? otp : null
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

    public IActionResult OnPostResendOtpAsync([FromBody] OtpResendRequest? request)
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

        challenge.OtpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        challenge.ExpiresAtUtc = now.Add(OtpLifetime);
        challenge.ResendAvailableAtUtc = now.Add(ResendCooldown);
        challenge.Attempts = 0;

        _cache.Set(key, challenge, OtpLifetime);
        _logger.LogInformation("Đã cấp lại mã OTP mới cho {Email}.", challenge.Email);

        return new JsonResult(new
        {
            ok = true,
            expiresInSeconds = (int)OtpLifetime.TotalSeconds,
            cooldownSeconds = (int)ResendCooldown.TotalSeconds,
            devOtpHint = _env.IsDevelopment() ? challenge.OtpCode : null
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
