namespace PigFarmAI.Web.Services;

public interface ILivestockMetricService
{
    int GetGrowthStage(int soNgayNuoi);
    bool IsSampleWeighingWindow(int soNgayNuoi);
    int CalculateAgeInDays(DateTime startDate, DateTime asOfDate);
    decimal? EstimateCurrentWeightKg(decimal? latestSampleWeightKg, decimal? starterWeightKg, int soNgayNuoi, int initialCount);
    double CalculateSurvivalRatePercent(int initialCount, int deadCount);
    double CalculateMortalityRatePercent(int initialCount, int deadCount);
    decimal? CalculateFcr(decimal totalFeedKg, int currentStock, decimal? currentWeightKg, decimal? starterWeightKg, decimal totalSoldKg, int initialCount);
    decimal? CalculateAdgGramPerDay(decimal? weightAfterKg, decimal? weightBeforeKg, int daysBetween);
    decimal GetDailyFeedRatePerPigKg(int soNgayNuoi);
    decimal CalculateSuggestedDailyFeedKg(int aliveCount, int soNgayNuoi, int newlyDeadCount = 0);
    decimal CalculateDefaultMonthlyQuotaKg(int aliveCount, int soNgayNuoi);
}

/// <summary>
/// Single Source of Truth cho toàn bộ công thức chỉ số chăn nuôi (Giai đoạn, Mốc cân, Trọng lượng, Tỷ lệ sống, FCR, ADG).
/// </summary>
public class LivestockMetricService : ILivestockMetricService
{
    public const decimal DefaultStarterWeightKg = 20m;
    public const decimal DefaultMaxEstimatedWeightKg = 115m;
    public const decimal DefaultDailyGainKg = 0.70m;

    public int GetGrowthStage(int soNgayNuoi)
    {
        if (soNgayNuoi <= 30) return 1;
        if (soNgayNuoi <= 70) return 2;
        if (soNgayNuoi <= 110) return 3;
        return 4;
    }

    public bool IsSampleWeighingWindow(int soNgayNuoi)
    {
        return (soNgayNuoi >= 27 && soNgayNuoi <= 33) ||
               (soNgayNuoi >= 57 && soNgayNuoi <= 63) ||
               (soNgayNuoi >= 87 && soNgayNuoi <= 93) ||
               (soNgayNuoi >= 107 && soNgayNuoi <= 115);
    }

    public int CalculateAgeInDays(DateTime startDate, DateTime asOfDate)
    {
        return Math.Max(0, (asOfDate.Date - startDate.Date).Days);
    }

    public decimal? EstimateCurrentWeightKg(decimal? latestSampleWeightKg, decimal? starterWeightKg, int soNgayNuoi, int initialCount)
    {
        if (latestSampleWeightKg.HasValue)
        {
            return latestSampleWeightKg.Value;
        }

        if (initialCount <= 0)
        {
            return null;
        }

        decimal baseWeight = starterWeightKg ?? DefaultStarterWeightKg;
        return Math.Round(Math.Min(DefaultMaxEstimatedWeightKg, baseWeight + (soNgayNuoi * DefaultDailyGainKg)), 1);
    }

    public double CalculateSurvivalRatePercent(int initialCount, int deadCount)
    {
        if (initialCount <= 0) return 0d;
        int survived = Math.Max(0, initialCount - Math.Max(0, deadCount));
        return Math.Round(100d * survived / initialCount, 1);
    }

    public double CalculateMortalityRatePercent(int initialCount, int deadCount)
    {
        if (initialCount <= 0) return 0d;
        return Math.Round(100d * Math.Max(0, deadCount) / initialCount, 2);
    }

    public decimal? CalculateFcr(
        decimal totalFeedKg,
        int currentStock,
        decimal? currentWeightKg,
        decimal? starterWeightKg,
        decimal totalSoldKg,
        int initialCount)
    {
        if (totalFeedKg <= 0 || initialCount <= 0) return null;

        decimal baseWeight = starterWeightKg ?? DefaultStarterWeightKg;
        decimal effectiveCurrentWeight = currentWeightKg ?? baseWeight;
        decimal totalWeightGain = (currentStock * effectiveCurrentWeight) + totalSoldKg - (initialCount * baseWeight);

        if (totalWeightGain <= 0) return null;
        return Math.Round(totalFeedKg / totalWeightGain, 2);
    }

    public decimal? CalculateAdgGramPerDay(decimal? weightAfterKg, decimal? weightBeforeKg, int daysBetween)
    {
        if (!weightAfterKg.HasValue || !weightBeforeKg.HasValue || daysBetween <= 0) return null;
        return Math.Round((weightAfterKg.Value - weightBeforeKg.Value) / daysBetween * 1000m, 0);
    }

    public decimal GetDailyFeedRatePerPigKg(int soNgayNuoi)
    {
        return GetGrowthStage(soNgayNuoi) switch
        {
            1 => 1.1m,
            2 => 1.8m,
            3 => 2.5m,
            _ => 2.8m
        };
    }

    public decimal CalculateSuggestedDailyFeedKg(int aliveCount, int soNgayNuoi, int newlyDeadCount = 0)
    {
        int effectiveAlive = Math.Max(0, aliveCount - Math.Max(0, newlyDeadCount));
        if (effectiveAlive <= 0) return 0m;
        return Math.Round(effectiveAlive * GetDailyFeedRatePerPigKg(soNgayNuoi), 1);
    }

    public decimal CalculateDefaultMonthlyQuotaKg(int aliveCount, int soNgayNuoi)
    {
        if (aliveCount <= 0) return 0m;
        return Math.Round(aliveCount * GetDailyFeedRatePerPigKg(soNgayNuoi) * 30m, 1);
    }
}
