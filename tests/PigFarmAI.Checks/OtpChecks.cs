using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Services;

static class OtpChecks
{
    public static async Task RunAsync()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var mail = new FakeSender();
        var service = new OtpService(mail, cache);
        var provider = new LoginEmailOtp(service, cache,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<LoginEmailOtp>.Instance);
        var user = new PigFarmAI.Web.Models.ApplicationUser { Email = "otp@example.com", EmailConfirmed = true };
        Check(await provider.SendAsync(user, "login") == null, "login delivery");
        var login = mail.Code;
        Check(await provider.SendAsync(user, "login") != null, "cooldown");
        Check(!provider.Check(user, "setup", login), "purpose isolation");
        Check(!service.Validate(user.Email, login), "registration isolation");
        Check(await provider.ValidateAsync("TwoFactor", login, null!, user), "login code");
        Check(!await provider.ValidateAsync("TwoFactor", login, null!, user), "login replay");
        Check(await provider.SendAsync(user, "setup") == null, "setup delivery");
        user.SecurityStamp = Guid.NewGuid().ToString();
        Check(!provider.Check(user, "setup", mail.Code), "stamp invalidation");
        mail.FailAuth = true;
        Check((await provider.SendAsync(user, "renew"))?.Contains("SMTP") == true, "SMTP authentication failure");
        Check(!provider.Check(user, "renew", mail.Code), "failed delivery invalidates code");
        mail.FailAuth = false;
        var code = await service.GenerateAndSendAsync(" Test@Example.com ");
        Check(code.Length == 6 && code.All(char.IsAsciiDigit), "six digit code");
        Check(service.Validate("test@example.COM", code), "normalized email");
        Check(!service.Validate("test@example.com", code), "single use");
        code = await service.GenerateAndSendAsync("test@example.com");
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 5; i++) Check(!service.Validate("test@example.com", wrong), "wrong code");
        Check(!service.Validate("test@example.com", code), "locked after five failures");
        code = await service.GenerateAndSendAsync("test@example.com");
        var successes = 0;
        Parallel.For(0, 32, _ =>
        {
            if (service.Validate("test@example.com", code)) Interlocked.Increment(ref successes);
        });
        Check(successes == 1, "exactly one concurrent success");
        code = await service.GenerateAndSendAsync("test@example.com");
        for (var i = 0; i < 5; i++) Check(!service.Validate("test@example.com", "bad"), "invalid format");
        Check(!service.Validate("test@example.com", code), "invalid formats count toward limit");
        Check(!service.Validate("missing@example.com", code), "missing challenge");
        Console.WriteLine("PASS: OTP normalization, attempt limit, resend and concurrent single use");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: OTP " + name);
    }

    private sealed class FakeSender : IAppEmailSender
    {
        public string Code { get; private set; } = "";
        public bool FailAuth { get; set; }
        public Task SendAsync(string toEmail, string subject, string htmlBody)
        {
            Code = System.Text.RegularExpressions.Regex.Match(htmlBody, "[0-9]{6}").Value;
            if (FailAuth) throw new InvalidOperationException("Delivery failed",
                new System.Net.Mail.SmtpException((System.Net.Mail.SmtpStatusCode)535));
            return Task.CompletedTask;
        }
    }
}
