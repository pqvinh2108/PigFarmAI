using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;
using System.Text;

namespace PigFarmAI.Web.Services;

public interface IOtpService
{
    Task<string> GenerateAndSendAsync(string email);
    bool Validate(string email, string otp);
}

public class OtpService : IOtpService
{
    private readonly IAppEmailSender _emailSender;
    private readonly IMemoryCache _cache;
    private const int MaxAttempts = 5;
    private const string CachePrefix = "OTP_";
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);

    private sealed class Challenge(byte[] hash)
    {
        public byte[] Hash { get; } = hash;
        public int Attempts { get; set; }
        public bool Consumed { get; set; }
    }

    public OtpService(IAppEmailSender emailSender, IMemoryCache cache)
    {
        _emailSender = emailSender;
        _cache = cache;
    }

    public async Task<string> GenerateAndSendAsync(string email)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedEmail);
        var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var challenge = new Challenge(SHA256.HashData(Encoding.UTF8.GetBytes(otp)));
        _cache.Set(CachePrefix + normalizedEmail, challenge, OtpLifetime);
        try
        {
            await _emailSender.SendAsync(email.Trim(), "PigFarmAI – Mã xác thực OTP",
                $"<p>Mã OTP của bạn là <strong>{otp}</strong>. Nó có hiệu lực trong 5 phút.</p>");
        }
        catch
        {
            lock (challenge) challenge.Consumed = true;
            throw;
        }
        return otp;
    }

    public bool Validate(string email, string otp)
    {
        if (string.IsNullOrWhiteSpace(email)
            || !_cache.TryGetValue<Challenge>(CachePrefix + email.Trim().ToUpperInvariant(), out var challenge)
            || challenge == null)
            return false;

        // Synchronize attempts and consumption so concurrent requests cannot reuse a code.
        lock (challenge)
        {
            if (challenge.Consumed || challenge.Attempts >= MaxAttempts) return false;
            challenge.Attempts++;
            if (otp == null || otp.Length != 6 || otp.Any(c => c < '0' || c > '9')) return false;
            var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(otp));
            if (!CryptographicOperations.FixedTimeEquals(challenge.Hash, providedHash)) return false;
            challenge.Consumed = true;
            return true;
        }
    }
}