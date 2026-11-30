using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

public sealed record FcrReading(decimal Value, decimal FeedKg, decimal GainKg, DateTime Through, bool IsFinal);

public static class FcrPeriod
{
    public static Task<List<SoPhatSinh>> LoadLedgerAsync(ApplicationDbContext context, long loId,
        CancellationToken cancellationToken)
        => context.SoPhatSinhs.AsNoTracking().Include(s => (s as ButToanGoc)!.ChiTiet)
            .Where(s => s.PhieuCanCu!.LoId == loId).ToListAsync(cancellationToken);

    internal static List<ChiTietGhiNhan> GetEffectiveLedgerDetails(IReadOnlyCollection<SoPhatSinh> ledger)
    {
        var reversals = ledger.Where(s => s.DaoButToanId.HasValue).Select(s => s.DaoButToanId!.Value).ToHashSet();
        return ledger.Where(s => s.ChiTietNguon != null && !reversals.Contains(s.ButToanId))
            .Select(s => s.ChiTietNguon!).ToList();
    }

    public static FcrReading? Calculate(
        bool active, IEnumerable<SoPhatSinh> ledger, IEnumerable<(DateTime At, decimal Kg)> feed,
        ChiTietGhiNhan? sample)
        => CalculateFromEffectiveDetails(active, GetEffectiveLedgerDetails(ledger as IReadOnlyCollection<SoPhatSinh>
            ?? ledger.ToList()), feed, sample);

    internal static FcrReading? CalculateFromEffectiveDetails(
        bool active, IReadOnlyList<ChiTietGhiNhan> effective, IEnumerable<(DateTime At, decimal Kg)> feed,
        ChiTietGhiNhan? sample)
    {
        var opening = effective.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).ToList();
        if (opening.Count == 0 || opening.Any(d => d.SoCon is not > 0 || d.SoKg is not > 0))
            return null;

        var openingAt = opening.Min(d => d.PhatSinhLuc);
        var openingKg = opening.Sum(d => d.SoKg!.Value);
        var initialCount = opening.Sum(d => d.SoCon!.Value);
        var sold = effective.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).ToList();
        var deaths = effective.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).ToList();
        var finalStock = initialCount - sold.Sum(d => d.SoCon ?? 0) - deaths.Sum(d => d.SoCon ?? 0);
        bool final = finalStock == 0 && sold.Count > 0;
        if (!final && (!active || sample?.SoCon is not > 0 || sample.SoKg is not > 0 ||
                       sample.PhatSinhLuc < opening.Max(d => d.PhatSinhLuc)))
            return null;

        var through = final
            ? effective.Where(d => d.LoaiGhiNhan is LoaiGhiNhanConstants.XuatDan or LoaiGhiNhanConstants.Chet)
                .Max(d => d.PhatSinhLuc)
            : sample!.PhatSinhLuc;
        var salesInPeriod = sold.Where(d => d.PhatSinhLuc <= through).ToList();
        if (salesInPeriod.Any(d => d.SoCon is not > 0 || d.SoKg is not > 0))
            return null;

        int stock = initialCount - salesInPeriod.Sum(d => d.SoCon ?? 0) -
                    deaths.Where(d => d.PhatSinhLuc <= through).Sum(d => d.SoCon ?? 0);
        if (stock < 0) return null;

        decimal weightPerPig = final ? 0m : sample!.SoKg!.Value / sample.SoCon!.Value;
        decimal gain = stock * weightPerPig + salesInPeriod.Sum(d => d.SoKg!.Value) - openingKg;
        decimal feedKg = feed.Where(f => f.At >= openingAt && f.At <= through).Sum(f => f.Kg);
        if (gain <= 0 || feedKg <= 0) return null;

        return new FcrReading(Math.Round(feedKg / gain, 2), feedKg, gain, through, final);
    }
}
