using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace PigFarmAI.Web.Services;

public class MonthlyFeedQuotaEntry
{
    public long LoId { get; set; }
    public string YearMonth { get; set; } = string.Empty; // yyyy-MM
    public decimal QuotaKg { get; set; }
    public string UpdatedBy { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }

    // Phân bổ 4 tuần do Quản lý chia từ Quỹ Tháng
    public decimal? Week1Kg { get; set; }
    public decimal? Week2Kg { get; set; }
    public decimal? Week3Kg { get; set; }
    public decimal? Week4Kg { get; set; }
    public int? WeekBaselineStock { get; set; }
    public string? DividedBy { get; set; }
    public DateTime? DividedAt { get; set; }

    public decimal TotalWeeklyAllocated => (Week1Kg ?? 0m) + (Week2Kg ?? 0m) + (Week3Kg ?? 0m) + (Week4Kg ?? 0m);
}

public interface IFeedQuotaService
{
    Task<MonthlyFeedQuotaEntry?> GetMonthlyQuotaAsync(long loId, int year, int month);
    Task<Dictionary<long, MonthlyFeedQuotaEntry>> GetAllQuotasForMonthAsync(int year, int month);
    Task SetMonthlyQuotaAsync(long loId, int year, int month, decimal quotaKg, string updatedBy);
    Task<(bool Success, string? ErrorMessage)> SetWeeklyAllocationsAsync(long loId, int year, int month, decimal w1, decimal w2, decimal w3, decimal w4, int baselineStock, string dividedBy);
    (decimal DailyCommandKg, bool IsFromWeeklyPlan, int WeekNumber, decimal WeekBudgetKg) ComputeDailyCommand(MonthlyFeedQuotaEntry? entry, DateTime date, int yesterdayClosedStock, decimal fallbackDailyKg);
}

public class FeedQuotaService : IFeedQuotaService
{
    private readonly string _filePath;
    private static readonly SemaphoreSlim _lock = new(1, 1);

    public FeedQuotaService(IWebHostEnvironment env)
    {
        var appDataDir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(appDataDir);
        _filePath = Path.Combine(appDataDir, "feed_quotas.json");
    }

    public async Task<MonthlyFeedQuotaEntry?> GetMonthlyQuotaAsync(long loId, int year, int month)
    {
        var all = await LoadAllAsync();
        string ym = $"{year:D4}-{month:D2}";
        return all.FirstOrDefault(x => x.LoId == loId && x.YearMonth == ym);
    }

    public async Task<Dictionary<long, MonthlyFeedQuotaEntry>> GetAllQuotasForMonthAsync(int year, int month)
    {
        var all = await LoadAllAsync();
        string ym = $"{year:D4}-{month:D2}";
        return all.Where(x => x.YearMonth == ym)
            .GroupBy(x => x.LoId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedAt).First());
    }

    public async Task SetMonthlyQuotaAsync(long loId, int year, int month, decimal quotaKg, string updatedBy)
    {
        await _lock.WaitAsync();
        try
        {
            var all = await LoadAllInternalAsync();
            string ym = $"{year:D4}-{month:D2}";
            var existing = all.FirstOrDefault(x => x.LoId == loId && x.YearMonth == ym);
            if (existing != null)
            {
                existing.QuotaKg = Math.Max(0m, Math.Round(quotaKg, 1));
                existing.UpdatedBy = updatedBy;
                existing.UpdatedAt = DateTime.Now;
            }
            else
            {
                all.Add(new MonthlyFeedQuotaEntry
                {
                    LoId = loId,
                    YearMonth = ym,
                    QuotaKg = Math.Max(0m, Math.Round(quotaKg, 1)),
                    UpdatedBy = updatedBy,
                    UpdatedAt = DateTime.Now
                });
            }

            var json = JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_filePath, json);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> SetWeeklyAllocationsAsync(
        long loId, int year, int month, decimal w1, decimal w2, decimal w3, decimal w4, int baselineStock, string dividedBy)
    {
        if (w1 < 0 || w2 < 0 || w3 < 0 || w4 < 0)
            return (false, "Số kg phân bổ các tuần không được âm.");

        await _lock.WaitAsync();
        try
        {
            var all = await LoadAllInternalAsync();
            string ym = $"{year:D4}-{month:D2}";
            var existing = all.FirstOrDefault(x => x.LoId == loId && x.YearMonth == ym);
            if (existing == null || existing.QuotaKg <= 0)
            {
                return (false, "Chủ trang trại chưa cấp Quỹ cám tháng cho lô này. Vui lòng chờ Chủ trại cấp hạn mức tháng trước.");
            }

            decimal totalWeeks = Math.Round(w1 + w2 + w3 + w4, 1);
            if (totalWeeks > existing.QuotaKg)
            {
                return (false, $"Tổng 4 tuần ({totalWeeks:N1} kg) vượt quá Quỹ tháng Chủ trại đã cấp ({existing.QuotaKg:N1} kg).");
            }

            existing.Week1Kg = Math.Round(w1, 1);
            existing.Week2Kg = Math.Round(w2, 1);
            existing.Week3Kg = Math.Round(w3, 1);
            existing.Week4Kg = Math.Round(w4, 1);
            existing.WeekBaselineStock = baselineStock;
            existing.DividedBy = dividedBy;
            existing.DividedAt = DateTime.Now;

            var json = JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_filePath, json);
            return (true, null);
        }
        finally
        {
            _lock.Release();
        }
    }

    public (decimal DailyCommandKg, bool IsFromWeeklyPlan, int WeekNumber, decimal WeekBudgetKg) ComputeDailyCommand(
        MonthlyFeedQuotaEntry? entry, DateTime date, int yesterdayClosedStock, decimal fallbackDailyKg)
    {
        int weekNum = date.Day <= 7 ? 1 : (date.Day <= 14 ? 2 : (date.Day <= 21 ? 3 : 4));
        if (entry == null) return (fallbackDailyKg, false, weekNum, 0m);

        decimal weekBudget = weekNum switch
        {
            1 => entry.Week1Kg ?? 0m,
            2 => entry.Week2Kg ?? 0m,
            3 => entry.Week3Kg ?? 0m,
            _ => entry.Week4Kg ?? 0m
        };

        if (weekBudget <= 0m) return (fallbackDailyKg, false, weekNum, 0m);

        int daysInMonth = DateTime.DaysInMonth(date.Year, date.Month);
        int daysInWeek = weekNum < 4 ? 7 : Math.Max(1, daysInMonth - 21);

        decimal baseDaily = weekBudget / daysInWeek;
        decimal adjustedDaily = baseDaily;
        if (entry.WeekBaselineStock.HasValue && entry.WeekBaselineStock.Value > 0)
        {
            adjustedDaily = baseDaily * ((decimal)Math.Max(0, yesterdayClosedStock) / entry.WeekBaselineStock.Value);
        }

        return (Math.Round(adjustedDaily, 1), true, weekNum, weekBudget);
    }

    private async Task<List<MonthlyFeedQuotaEntry>> LoadAllAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return await LoadAllInternalAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<MonthlyFeedQuotaEntry>> LoadAllInternalAsync()
    {
        if (!File.Exists(_filePath)) return new List<MonthlyFeedQuotaEntry>();
        try
        {
            var json = await File.ReadAllTextAsync(_filePath);
            if (string.IsNullOrWhiteSpace(json)) return new List<MonthlyFeedQuotaEntry>();
            return JsonSerializer.Deserialize<List<MonthlyFeedQuotaEntry>>(json) ?? new List<MonthlyFeedQuotaEntry>();
        }
        catch
        {
            return new List<MonthlyFeedQuotaEntry>();
        }
    }
}
