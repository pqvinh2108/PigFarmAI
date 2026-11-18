using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
namespace PigFarmAI.Web.Services;
public static class StockReconciliation
{
    public static async Task<bool> HasUnresolvedAsync(ApplicationDbContext db, ISoPhatSinhService ledger,
        long loId, DateTime? start = null, DateTime? end = null, CancellationToken ct = default)
    {
        var query = db.ChiTietGhiNhans.AsNoTracking().Where(d => d.PhieuNghiepVu!.LoId == loId
            && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc && d.LoaiGhiNhan == LoaiGhiNhanConstants.KiemDem);
        if (start.HasValue) query = query.Where(d => d.PhatSinhLuc >= start.Value);
        if (end.HasValue) query = query.Where(d => d.PhatSinhLuc < end.Value);
        foreach (var row in await query.ToListAsync(ct))
            if (row.DoiChieuLuc == null || await ledger.GetStockAtTimeAsync(loId, row.PhatSinhLuc) != row.SoCon) return true;
        return false;
    }
}