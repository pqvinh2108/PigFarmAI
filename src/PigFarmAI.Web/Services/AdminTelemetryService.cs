using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

public sealed class AdminTelemetryService(IServiceScopeFactory scopes, ILogger<AdminTelemetryService> logger)
{
    public Task RecordLoginAsync(string? userId, string result, string userAgent)
    {
        var agent = userAgent.ToUpperInvariant();
        var os = agent.Contains("ANDROID") ? "Android"
            : agent.Contains("IPHONE") || agent.Contains("IPAD") ? "iOS"
            : agent.Contains("WINDOWS") ? "Windows"
            : agent.Contains("MAC OS") ? "macOS"
            : agent.Contains("LINUX") ? "Linux" : "Không rõ";
        var browser = agent.Contains("EDG") ? "Edge"
            : agent.Contains("OPR/") || agent.Contains("OPERA") ? "Opera"
            : agent.Contains("FIREFOX") || agent.Contains("FXIOS") ? "Firefox"
            : agent.Contains("CHROME") || agent.Contains("CRIOS") ? "Chrome"
            : agent.Contains("SAFARI") ? "Safari" : "Không rõ";
        var device = agent.Contains("IPAD") || (os == "Android" && !agent.Contains("MOBILE")) ? "Máy tính bảng"
            : agent.Contains("MOBILE") || os == "iOS" ? "Điện thoại"
            : os == "Không rõ" ? "Không rõ" : "Máy tính";

        return WriteAsync(new LoginAuditEvent
        {
            UserId = userId,
            OccurredUtc = DateTime.UtcNow,
            Succeeded = result == "SUCCESS",
            Result = result,
            Device = device,
            Browser = browser,
            OperatingSystem = os
        });
    }

    public Task RecordAiAsync(string userId, AiResult result) => WriteAsync(new AiUsageEvent
    {
        UserId = userId,
        OccurredUtc = DateTime.UtcNow,
        StatusCode = result.StatusCode,
        Model = result.Model is { Length: > 128 } model ? model[..128] : result.Model,
        InputTokens = result.Usage?.InputTokens,
        OutputTokens = result.Usage?.OutputTokens,
        TotalTokens = result.Usage?.TotalTokens
    });

    private async Task WriteAsync(object entry)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            db.Add(entry);
            await db.SaveChangesAsync(timeout.Token);
        }
        catch (Exception exception) when (exception is DbUpdateException or System.Data.Common.DbException or OperationCanceledException)
        {
            logger.LogWarning("Không thể ghi nhật ký quản trị {EventType} ({ErrorType}).",
                entry.GetType().Name, exception.GetType().Name);
        }
    }
}
