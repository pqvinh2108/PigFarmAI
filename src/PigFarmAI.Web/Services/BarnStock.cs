using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

public sealed record BarnStockRow(string Code, string Name, int Capacity, int? Count)
{
    public bool IsOverCapacity => Count > Capacity;
}

internal static class BarnStock
{
    public static async Task<(Dictionary<long, BatchStockState> Stocks, Dictionary<(long, long), int?> Counts)>
        LoadAsync(ApplicationDbContext context, ISoPhatSinhService ledger, List<long> batchIds)
    {
        var stocks = await ledger.GetCurrentStockStatesAsync(batchIds);
        var counts = new Dictionary<(long, long), int?>();
        if (batchIds.Count == 0) return (stocks, counts);

        var rows = await context.Set<Dictionary<string, object>>("LoNuoiChuongs").AsNoTracking()
            .Where(row => batchIds.Contains(EF.Property<long>(row, "LoId")))
            .Select(row => new
            {
                LoId = EF.Property<long>(row, "LoId"),
                ChuongId = EF.Property<long>(row, "ChuongId"),
                SoCon = EF.Property<int?>(row, "SoCon"),
                Revision = EF.Property<long?>(row, "ButToanTonId")
            }).ToListAsync();

        foreach (var group in rows.GroupBy(row => row.LoId))
        {
            var stock = stocks[group.Key];
            var singleBarn = group.Count() == 1;
            var confirmed = group.All(row => row.SoCon.HasValue && row.Revision == stock.Revision)
                && group.Sum(row => (long?)row.SoCon) == stock.Count;
            foreach (var row in group)
            {
                counts[(row.LoId, row.ChuongId)] = stock.Count == 0 || singleBarn
                    ? stock.Count
                    : confirmed ? row.SoCon : null;
            }
        }

        return (stocks, counts);
    }

    public static IReadOnlyList<BarnStockRow> Describe(LoNuoi batch, Dictionary<(long, long), int?> counts) =>
        batch.Chuongs.OrderBy(barn => barn.MaChuong)
            .Select(barn => new BarnStockRow(barn.MaChuong, barn.TenChuong, barn.SucChua,
                counts.GetValueOrDefault((batch.LoId, barn.ChuongId))))
            .ToList();
}
