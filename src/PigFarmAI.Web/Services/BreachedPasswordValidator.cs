using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using PigFarmAI.Web.Models;

namespace PigFarmAI.Web.Services;

public sealed class BreachedPasswordValidator(IHttpClientFactory clients,
    ILogger<BreachedPasswordValidator> logger) : IPasswordValidator<ApplicationUser>
{
    public async Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager,
        ApplicationUser user, string? password)
    {
        if (string.IsNullOrEmpty(password)) return IdentityResult.Success;

        // SHA-1 is only the lookup format required by the HIBP range API.
        var digest = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
        try
        {
            using var client = clients.CreateClient("PwnedPasswords");
            var response = await client.GetStringAsync(digest[..5]);
            using var reader = new StringReader(response);
            var valid = false;
            while (reader.ReadLine() is { } line)
            {
                if (line.Length < 37 || line[35] != ':' ||
                    !int.TryParse(line.AsSpan(36), out var count) || count <= 0) continue;
                valid = true;
                if (line.AsSpan(0, 35).Equals(digest.AsSpan(5), StringComparison.OrdinalIgnoreCase))
                    return IdentityResult.Failed(new IdentityError
                    {
                        Code = "PasswordBreached",
                        Description = "Mật khẩu này từng bị rò rỉ. Vui lòng chọn mật khẩu khác."
                    });
            }
            if (valid) return IdentityResult.Success;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            // Do not log exceptions containing the request URI.
        }

        logger.LogWarning("Không kiểm tra được mật khẩu rò rỉ. Vẫn áp dụng chính sách mật khẩu nội bộ.");
        return IdentityResult.Success;
    }
}
