using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Services;

static class OtpChecks
{
    public static async Task RunAsync()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new OtpService(new FakeSender(), cache);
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
        public Task SendAsync(string toEmail, string subject, string htmlBody) => Task.CompletedTask;
    }
}