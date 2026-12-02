using Microsoft.AspNetCore.Identity;
using PigFarmAI.Web.Models;

namespace PigFarmAI.Web.Services;

/// <summary>
/// Kiểm tra bổ sung cho chính sách mật khẩu mạnh:
/// không chứa tên đăng nhập/email và không dùng mật khẩu phổ biến dễ đoán.
/// </summary>
public sealed class StrongPasswordValidator : IPasswordValidator<ApplicationUser>
{
    public const int MinLength = 8;
    public const int MinUniqueChars = 4;

    private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "12345678", "123456789", "1234567890", "password", "password1", "password123",
        "password@1", "password@123", "p@ssword1", "p@ssw0rd", "qwerty123", "qwerty@123",
        "admin123", "admin@123", "admin@1234", "pigfarm123", "pigfarm@123", "pigfarmai",
        "welcome1", "welcome@1", "abc12345", "abc@1234"
    };

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
            return Task.FromResult(IdentityResult.Success);

        var errors = new List<IdentityError>();

        if (CommonPasswords.Contains(password.Trim()))
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordTooCommon",
                Description = "Mật khẩu quá phổ biến và dễ đoán. Vui lòng chọn mật khẩu mạnh hơn."
            });
        }

        var userName = user.UserName?.Trim();
        if (!string.IsNullOrEmpty(userName) && userName.Length >= 3 &&
            password.Contains(userName, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordContainsAccountInfo",
                Description = "Mật khẩu không được chứa tên đăng nhập hoặc địa chỉ email của bạn."
            });
        }
        else if (!string.IsNullOrWhiteSpace(user.Email))
        {
            var at = user.Email.IndexOf('@');
            var localPart = at > 0 ? user.Email[..at].Trim() : user.Email.Trim();
            if (localPart.Length >= 3 && password.Contains(localPart, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(new IdentityError
                {
                    Code = "PasswordContainsAccountInfo",
                    Description = "Mật khẩu không được chứa tên đăng nhập hoặc địa chỉ email của bạn."
                });
            }
        }

        return Task.FromResult(errors.Count == 0
            ? IdentityResult.Success
            : IdentityResult.Failed(errors.ToArray()));
    }

    public static string TranslateError(IdentityError error) => error.Code switch
    {
        "PasswordMismatch" => "Mật khẩu hiện tại không chính xác.",
        "PasswordTooShort" => $"Mật khẩu phải có ít nhất {MinLength} ký tự.",
        "PasswordRequiresDigit" => "Mật khẩu phải chứa ít nhất một chữ số (0-9).",
        "PasswordRequiresLower" => "Mật khẩu phải chứa ít nhất một chữ cái thường (a-z).",
        "PasswordRequiresUpper" => "Mật khẩu phải chứa ít nhất một chữ cái in hoa (A-Z).",
        "PasswordRequiresNonAlphanumeric" => "Mật khẩu phải chứa ít nhất một ký tự đặc biệt (!@#$...).",
        "PasswordRequiresUniqueChars" => $"Mật khẩu phải có ít nhất {MinUniqueChars} ký tự khác nhau.",
        "PasswordContainsAccountInfo" => "Mật khẩu không được chứa tên đăng nhập hoặc email của bạn.",
        "PasswordTooCommon" => "Mật khẩu quá phổ biến và dễ đoán. Vui lòng chọn mật khẩu mạnh hơn.",
        _ => error.Description
    };
}
