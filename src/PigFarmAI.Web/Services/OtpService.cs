// src/PigFarmAI.Web/Services/OtpService.cs
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace PigFarmAI.Web.Services
{
    public interface IOtpService
    {
        Task<string> GenerateAndSendAsync(string email);   // trả về OTP để debug (dev) – không lưu DB
        bool Validate(string email, string otp);
    }

    public class OtpService : IOtpService
    {
        private readonly IAppEmailSender _emailSender;
        private readonly IMemoryCache _cache;
        private const int OtpLength = 6;
        private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);
        private const string CachePrefix = "OTP_";

        public OtpService(IAppEmailSender emailSender, IMemoryCache cache)
        {
            _emailSender = emailSender;
            _cache = cache;
        }

        // Tạo OTP → hash → lưu cache → gửi mail
        public async Task<string> GenerateAndSendAsync(string email)
        {
            string otp = GenerateNumericOtp(OtpLength);
            string hashed = ComputeSha256Hash(otp);

            // Lưu trong cache, key = email, value = hash, hết hạn 5 phút
            _cache.Set(CachePrefix + email, hashed, OtpLifetime);

            var html = $"<p>Mã OTP của bạn là <strong>{otp}</strong>. Nó có hiệu lực trong 5 phút.</p>";
            await _emailSender.SendAsync(email, "PigFarmAI – Mã xác thực OTP", html);

            return otp; // chỉ dùng để debug trong môi trường dev, không lưu DB
        }

        // Kiểm tra OTP
        public bool Validate(string email, string otp)
        {
            if (!_cache.TryGetValue<string>(CachePrefix + email, out var storedHash))
                return false; // hết hạn hoặc chưa tạo

            var providedHash = ComputeSha256Hash(otp);
            bool ok = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(storedHash ?? string.Empty),
                Encoding.UTF8.GetBytes(providedHash));

            if (ok) _cache.Remove(CachePrefix + email); // dùng 1 lần
            return ok;
        }

        private static string GenerateNumericOtp(int length)
        {
            var rng = RandomNumberGenerator.Create();
            var bytes = new byte[length];
            rng.GetBytes(bytes);
            var sb = new StringBuilder(length);
            foreach (var b in bytes) sb.Append((b % 10).ToString()); // 0‑9
            return sb.ToString();
        }

        private static string ComputeSha256Hash(string raw)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
            return Convert.ToHexString(bytes);
        }
    }
}