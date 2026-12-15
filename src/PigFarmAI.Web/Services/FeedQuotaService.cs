using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Entities;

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

    public byte[]? RowVersion { get; set; }

    public decimal TotalWeeklyAllocated => (Week1Kg ?? 0m) + (Week2Kg ?? 0m) + (Week3Kg ?? 0m) + (Week4Kg ?? 0m);
}

public interface IFeedQuotaService
{
    Task<MonthlyFeedQuotaEntry?> GetMonthlyQuotaAsync(long loId, int year, int month);
    Task<Dictionary<long, MonthlyFeedQuotaEntry>> GetAllQuotasForMonthAsync(int year, int month);
    Task SetMonthlyQuotaAsync(long loId, int year, int month, decimal quotaKg, string userId, string updatedBy);
    Task SetCurrentWeekQuotaAsync(long loId, int year, int month, int weekNumber, decimal weekKg, int baselineStock, string userId, string updatedBy);
    Task<(bool Success, string? ErrorMessage)> SetWeeklyAllocationsAsync(long loId, int year, int month, decimal w1, decimal w2, decimal w3, decimal w4, int baselineStock, string userId, string dividedBy);
    Task<(bool Success, string? ErrorMessage)> SetProposedWeekAllocationAsync(long loId, DateTime month, int week, decimal kg, int baselineStock, string userId, string dividedBy);
    (decimal DailyCommandKg, bool IsFromWeeklyPlan, int WeekNumber, decimal WeekBudgetKg) ComputeDailyCommand(MonthlyFeedQuotaEntry? entry, DateTime date, int yesterdayClosedStock, decimal fallbackDailyKg);
}

public class FeedQuotaService : IFeedQuotaService
{
    private readonly ApplicationDbContext _db;
    private readonly string _legacyJsonPath;
    private static bool _migratedLegacyJson;
    private static readonly object _migrationLock = new();

    public FeedQuotaService(ApplicationDbContext db, IWebHostEnvironment? env = null)
    {
        _db = db;
        _legacyJsonPath = env != null
            ? Path.Combine(env.ContentRootPath, "App_Data", "feed_quotas.json")
            : Path.Combine(AppContext.BaseDirectory, "App_Data", "feed_quotas.json");
        EnsureLegacyJsonMigrated();
    }

    private void EnsureLegacyJsonMigrated()
    {
        if (_migratedLegacyJson || !File.Exists(_legacyJsonPath)) return;
        lock (_migrationLock)
        {
            if (_migratedLegacyJson || !File.Exists(_legacyJsonPath)) return;
            try
            {
                var json = File.ReadAllText(_legacyJsonPath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var entries = JsonSerializer.Deserialize<List<MonthlyFeedQuotaEntry>>(json);
                    if (entries != null && entries.Count > 0)
                    {
                        foreach (var item in entries)
                        {
                            if (!DateTime.TryParse($"{item.YearMonth}-01", out var monthDate)) continue;
                            var exists = _db.KeHoachCams.Any(k => k.LoId == item.LoId && k.Thang == monthDate);
                            if (!exists)
                            {
                                _db.KeHoachCams.Add(new KeHoachCam
                                {
                                    LoId = item.LoId,
                                    Thang = monthDate,
                                    QuotaKg = item.QuotaKg,
                                    TenKhiCapNhat = item.UpdatedBy,
                                    CapNhatLuc = item.UpdatedAt == default ? DateTime.Now : item.UpdatedAt,
                                    CacTuan = BuildWeeks([item.Week1Kg, item.Week2Kg, item.Week3Kg, item.Week4Kg]).ToList(),
                                    WeekBaselineStock = item.WeekBaselineStock,
                                    TenKhiPhanChia = item.DividedBy,
                                    PhanChiaLuc = item.DividedAt
                                });
                            }
                        }
                        _db.SaveChanges();
                    }
                }
                var backupPath = _legacyJsonPath + ".migrated";
                if (File.Exists(backupPath)) File.Delete(backupPath);
                File.Move(_legacyJsonPath, backupPath);
            }
            catch
            {
                // Nếu bảng chưa sẵn sàng hoặc lỗi đọc file thì không chặn khởi tạo service
            }
            finally
            {
                _migratedLegacyJson = true;
            }
        }
    }

    public async Task<MonthlyFeedQuotaEntry?> GetMonthlyQuotaAsync(long loId, int year, int month)
    {
        var targetMonth = new DateTime(year, month, 1);
        var entity = await _db.KeHoachCams.AsNoTracking().Include(k => k.CacTuan)
            .FirstOrDefaultAsync(k => k.LoId == loId && k.Thang == targetMonth);

        return entity == null ? null : MapToEntry(entity);
    }

    public async Task<Dictionary<long, MonthlyFeedQuotaEntry>> GetAllQuotasForMonthAsync(int year, int month)
    {
        var targetMonth = new DateTime(year, month, 1);
        var list = await _db.KeHoachCams.AsNoTracking().Include(k => k.CacTuan)
            .Where(k => k.Thang == targetMonth)
            .ToListAsync();

        return list.ToDictionary(k => k.LoId, MapToEntry);
    }

    public async Task SetMonthlyQuotaAsync(long loId, int year, int month, decimal quotaKg, string userId, string updatedBy)
    {
        var targetMonth = new DateTime(year, month, 1);
        var existing = await _db.KeHoachCams.Include(k => k.CacTuan).FirstOrDefaultAsync(x => x.LoId == loId && x.Thang == targetMonth);
        if (existing != null)
        {
            decimal quota = Math.Max(0m, Math.Round(quotaKg, 1));
            decimal allocated = existing.CacTuan.Sum(t => t.SoKg);
            if (quota < allocated)
                throw new InvalidOperationException($"Đã phân bổ {allocated:N1} kg cho các tuần. Hãy giảm phân bổ trước khi hạ hạn mức tháng.");
            existing.QuotaKg = quota;
            existing.NguoiCapNhatId = userId;
            existing.TenKhiCapNhat = updatedBy;
            existing.CapNhatLuc = DateTime.Now;
        }
        else
        {
            _db.KeHoachCams.Add(new KeHoachCam
            {
                LoId = loId,
                Thang = targetMonth,
                QuotaKg = Math.Max(0m, Math.Round(quotaKg, 1)),
                NguoiCapNhatId = userId,
                TenKhiCapNhat = updatedBy,
                CapNhatLuc = DateTime.Now
            });
        }

        await _db.SaveChangesAsync();
    }

    public async Task SetCurrentWeekQuotaAsync(long loId, int year, int month, int weekNumber, decimal weekKg, int baselineStock, string userId, string updatedBy)
    {
        int clampedWeek = Math.Clamp(weekNumber, 1, 4);
        decimal normalizedWeekKg = Math.Max(0m, Math.Round(weekKg, 1));
        var targetMonth = new DateTime(year, month, 1);
        var existing = await _db.KeHoachCams.Include(k => k.CacTuan).FirstOrDefaultAsync(x => x.LoId == loId && x.Thang == targetMonth);
        if (existing == null)
        {
            existing = new KeHoachCam
            {
                LoId = loId,
                Thang = targetMonth,
                QuotaKg = normalizedWeekKg,
                NguoiCapNhatId = userId,
                TenKhiCapNhat = updatedBy,
                CapNhatLuc = DateTime.Now
            };
            _db.KeHoachCams.Add(existing);
        }

        var weekRow = existing.CacTuan.SingleOrDefault(t => t.TuanSo == clampedWeek);
        if (weekRow == null)
        {
            existing.CacTuan.Add(new KeHoachCamTuan { TuanSo = clampedWeek, SoKg = normalizedWeekKg });
        }
        else
        {
            weekRow.SoKg = normalizedWeekKg;
        }

        decimal totalWeeks = existing.CacTuan.Sum(t => t.SoKg);
        if (existing.QuotaKg < totalWeeks)
            existing.QuotaKg = totalWeeks;

        existing.WeekBaselineStock = baselineStock;
        existing.NguoiCapNhatId = userId;
        existing.TenKhiCapNhat = updatedBy;
        existing.CapNhatLuc = DateTime.Now;
        existing.NguoiPhanChiaId = userId;
        existing.TenKhiPhanChia = updatedBy;
        existing.PhanChiaLuc = DateTime.Now;
        await _db.SaveChangesAsync();
    }

    public Task<(bool Success, string? ErrorMessage)> SetWeeklyAllocationsAsync(
        long loId, int year, int month, decimal w1, decimal w2, decimal w3, decimal w4, int baselineStock, string userId, string dividedBy) =>
        SaveWeeklyAllocationsAsync(loId, new DateTime(year, month, 1), [w1, w2, w3, w4], baselineStock, userId, dividedBy);

    public Task<(bool Success, string? ErrorMessage)> SetProposedWeekAllocationAsync(
        long loId, DateTime month, int week, decimal kg, int baselineStock, string userId, string dividedBy)
    {
        if (week is < 1 or > 4)
            return Task.FromResult<(bool, string?)>((false, "Tuần phân bổ không hợp lệ."));

        var allocations = new decimal?[4];
        allocations[week - 1] = kg;
        return SaveWeeklyAllocationsAsync(loId, month, allocations, baselineStock, userId, dividedBy, preserveBaseline: true);
    }

    private async Task<(bool Success, string? ErrorMessage)> SaveWeeklyAllocationsAsync(
        long loId, DateTime targetMonth, decimal?[] allocations, int baselineStock, string userId, string dividedBy,
        bool preserveBaseline = false)
    {
        if (allocations.Any(kg => kg is < 0))
            return (false, "Số kg phân bổ các tuần không được âm.");

        var existing = await _db.KeHoachCams.Include(k => k.CacTuan).FirstOrDefaultAsync(x => x.LoId == loId && x.Thang == targetMonth);
        if (existing == null)
        {
            return (false, "Chủ trang trại chưa cấp Quỹ cám tháng cho lô này. Vui lòng chờ Chủ trại cấp hạn mức tháng trước.");
        }

        var updatedWeeks = BuildWeeks(allocations.Select(kg => kg.HasValue ? Math.Round(kg.Value, 1) : (decimal?)null).ToArray()).ToList();
        decimal totalWeeks = updatedWeeks.Sum(w => w.SoKg)
            + existing.CacTuan.Where(w => allocations[w.TuanSo - 1] == null).Sum(w => w.SoKg);
        if (totalWeeks > existing.QuotaKg)
        {
            return (false, $"Tổng 4 tuần ({totalWeeks:N1} kg) vượt quá Quỹ tháng Chủ trại đã cấp ({existing.QuotaKg:N1} kg).");
        }

        foreach (var week in updatedWeeks)
        {
            var current = existing.CacTuan.SingleOrDefault(t => t.TuanSo == week.TuanSo);
            if (current == null) existing.CacTuan.Add(week);
            else current.SoKg = week.SoKg;
        }
        if (!preserveBaseline || existing.WeekBaselineStock == null)
            existing.WeekBaselineStock = baselineStock;
        existing.NguoiPhanChiaId = userId;
        existing.TenKhiPhanChia = dividedBy;
        existing.PhanChiaLuc = DateTime.Now;
        _db.Entry(existing).Property(k => k.PhanChiaLuc).IsModified = true;

        try
        {
            await _db.SaveChangesAsync();
            return (true, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (false, "Dữ liệu kế hoạch cám đã bị thay đổi bởi người dùng khác. Vui lòng tải lại trang và thử lại.");
        }
        catch (PeriodLockedException ex)
        {
            return (false, ex.Message);
        }
    }

    public (decimal DailyCommandKg, bool IsFromWeeklyPlan, int WeekNumber, decimal WeekBudgetKg) ComputeDailyCommand(
        MonthlyFeedQuotaEntry? entry, DateTime date, int yesterdayClosedStock, decimal fallbackDailyKg)
    {
        int weekNum = date.Day <= 7 ? 1 : (date.Day <= 14 ? 2 : (date.Day <= 21 ? 3 : 4));
        if (entry == null) return (fallbackDailyKg, false, weekNum, 0m);

        decimal? weekBudget = weekNum switch
        {
            1 => entry.Week1Kg,
            2 => entry.Week2Kg,
            3 => entry.Week3Kg,
            _ => entry.Week4Kg
        };

        if (!weekBudget.HasValue) return (fallbackDailyKg, false, weekNum, 0m);

        int daysInMonth = DateTime.DaysInMonth(date.Year, date.Month);
        int daysInWeek = weekNum < 4 ? 7 : Math.Max(1, daysInMonth - 21);

        decimal baseDaily = weekBudget.Value / daysInWeek;
        decimal adjustedDaily = baseDaily;
        if (entry.WeekBaselineStock.HasValue && entry.WeekBaselineStock.Value > 0)
        {
            adjustedDaily = baseDaily * ((decimal)Math.Max(0, yesterdayClosedStock) / entry.WeekBaselineStock.Value);
        }

        return (Math.Round(adjustedDaily, 1), true, weekNum, weekBudget.Value);
    }

    private static IEnumerable<KeHoachCamTuan> BuildWeeks(decimal?[] amounts) =>
        amounts.Select((amount, index) => (amount, index))
            .Where(week => week.amount.HasValue)
            .Select(week => new KeHoachCamTuan { TuanSo = week.index + 1, SoKg = week.amount!.Value });

    private static MonthlyFeedQuotaEntry MapToEntry(KeHoachCam entity) => new()
    {
        LoId = entity.LoId,
        YearMonth = entity.Thang.ToString("yyyy-MM"),
        QuotaKg = entity.QuotaKg,
        UpdatedBy = entity.TenKhiCapNhat,
        UpdatedAt = entity.CapNhatLuc,
        Week1Kg = entity.CacTuan.SingleOrDefault(t => t.TuanSo == 1)?.SoKg,
        Week2Kg = entity.CacTuan.SingleOrDefault(t => t.TuanSo == 2)?.SoKg,
        Week3Kg = entity.CacTuan.SingleOrDefault(t => t.TuanSo == 3)?.SoKg,
        Week4Kg = entity.CacTuan.SingleOrDefault(t => t.TuanSo == 4)?.SoKg,
        WeekBaselineStock = entity.WeekBaselineStock,
        DividedBy = entity.TenKhiPhanChia,
        DividedAt = entity.PhanChiaLuc,
        RowVersion = entity.RowVersion
    };
}
