using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;

namespace PigFarmAI.Web.Services;

internal static class BatchDeletionGuard
{
    public static async Task<bool> HasActivityAsync(ApplicationDbContext db, long loId, CancellationToken ct,
        long? openingTicketId = null) =>
        await db.PhieuNghiepVus.AnyAsync(p => p.LoId == loId && p.PhieuId != (openingTicketId ?? 0), ct) ||
        await db.PhanCongs.AnyAsync(p => p.LoId == loId, ct) ||
        await db.NhatKyNgays.AnyAsync(n => n.LoId == loId, ct) ||
        await db.KyKhoas.AnyAsync(k => k.LoId == loId, ct) ||
        await db.KeHoachCams.AnyAsync(k => k.LoId == loId, ct) ||
        await db.HoSoTaiChinhLos.AnyAsync(h => h.LoId == loId, ct) ||
        await db.KhoanChiPhiLos.AnyAsync(k => k.LoId == loId, ct);
}
