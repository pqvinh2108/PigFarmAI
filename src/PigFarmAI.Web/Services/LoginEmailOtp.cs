using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Models;

namespace PigFarmAI.Web.Services;

public sealed class LoginEmailOtp(OtpService otp, IMemoryCache cache, ILogger<LoginEmailOtp> logger)
    : IUserTwoFactorTokenProvider<ApplicationUser>
{
    public const string Provider = "PigFarmEmail";
    public const string Method = "LoginMethod";
    private static readonly object Gate = new();

    public static async Task<bool> IsEmailAsync(UserManager<ApplicationUser> users, ApplicationUser user) =>
        await users.GetAuthenticationTokenAsync(user, Provider, Method) == "email";

    public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<ApplicationUser> manager, ApplicationUser user) =>
        Task.FromResult(user.EmailConfirmed && !string.IsNullOrWhiteSpace(user.Email));

    private static string Key(ApplicationUser user, string purpose) =>
        $"2fa:{purpose}:{user.Id}:{user.SecurityStamp}:{user.Email}";

    public Task<string> GenerateAsync(string purpose, UserManager<ApplicationUser> manager, ApplicationUser user) =>
        throw new NotSupportedException("Use SendAsync to enforce resend limits.");

    public Task<bool> ValidateAsync(string purpose, string token, UserManager<ApplicationUser> manager, ApplicationUser user) =>
        Task.FromResult(purpose == "TwoFactor" && user.EmailConfirmed && Check(user, "login", token));

    public bool Check(ApplicationUser user, string purpose, string token) => otp.Check(Key(user, purpose), token);

    public int Lifetime(ApplicationUser user, string purpose) =>
        cache.TryGetValue<DateTimeOffset>("expires:" + Key(user, purpose), out var expiry)
            ? Math.Max(0, (int)(expiry - DateTimeOffset.UtcNow).TotalSeconds) : 0;

    public int WaitSeconds(ApplicationUser user, string purpose) =>
        cache.TryGetValue<DateTimeOffset>($"send:{purpose}:{user.Id}", out var until)
            ? Math.Max(0, (int)Math.Ceiling((until - DateTimeOffset.UtcNow).TotalSeconds)) : 0;

    public async Task<string?> SendAsync(ApplicationUser user, string purpose)
    {
        if (string.IsNullOrWhiteSpace(user.Email) || (purpose == "login" && !user.EmailConfirmed))
            return "Email chưa được xác minh. Hãy dùng mã dự phòng.";
        lock (Gate)
        {
            if (WaitSeconds(user, purpose) > 0) return "Vui lòng dùng mã đã gửi hoặc chờ một phút để gửi lại.";
            cache.Set($"send:{purpose}:{user.Id}", DateTimeOffset.UtcNow.AddMinutes(1), TimeSpan.FromMinutes(1));
        }
        var start = DateTimeOffset.UtcNow;
        cache.Remove("expires:" + Key(user, purpose));
        try
        {
            await otp.SendAsync(user.Email, Key(user, purpose), purpose switch
            {
                "login" => "đăng nhập",
                "renew" => "tạo lại mã dự phòng",
                _ => "bật xác thực hai yếu tố"
            });
            cache.Set("expires:" + Key(user, purpose), start.AddMinutes(5), TimeSpan.FromMinutes(5));
            return null;
        }
        catch (InvalidOperationException ex) when (ex.InnerException is System.Net.Mail.SmtpException smtp &&
            ((int)smtp.StatusCode is 535 or 530 || smtp.Message.Contains("5.7.8") || smtp.Message.Contains("5.7.0")))
        {
            logger.LogError("SMTP từ chối xác thực. Kiểm tra Smtp:Username và Smtp:Password của tài khoản gửi.");
            return purpose == "login"
                ? "Dịch vụ gửi email chưa xác thực được. Hãy dùng mã dự phòng hoặc liên hệ quản trị viên."
                : "Dịch vụ gửi email chưa xác thực được. Vui lòng liên hệ quản trị viên để kiểm tra cấu hình SMTP.";
        }
        catch (Exception ex)
        {
            logger.LogWarning("Không gửi được OTP 2FA ({ErrorType})", ex.GetType().Name);
            return "Không gửi được email. Hãy thử lại sau một phút hoặc dùng mã dự phòng nếu đã bật 2FA.";
        }
    }
}
