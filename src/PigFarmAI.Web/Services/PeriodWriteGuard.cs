using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

// Runs from the DbContext for all dated writes, including code paths that do not post stock.
public static class PeriodWriteGuard
{
    public static async Task<HashSet<(long LoId, DateTime Date)>> CollectAsync(ApplicationDbContext db, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        var touches = new HashSet<(long, DateTime)>();
        var ticketIds = new HashSet<long>();
        var ticketLos = new Dictionary<long, HashSet<long>>();
        void Add(long loId, DateTime at) { if (loId > 0) touches.Add((loId, at.Date)); }
        foreach (var e in db.ChangeTracker.Entries<NhatKyNgay>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            Add(e.Entity.LoId, e.Entity.Ngay);
            if (e.State != EntityState.Added) Add(e.OriginalValues.GetValue<long>(nameof(NhatKyNgay.LoId)), e.OriginalValues.GetValue<DateTime>(nameof(NhatKyNgay.Ngay)));
        }
        foreach (var e in db.ChangeTracker.Entries<KeHoachCam>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            Add(e.Entity.LoId, e.Entity.Thang);
            if (e.State != EntityState.Added) Add(e.OriginalValues.GetValue<long>(nameof(KeHoachCam.LoId)), e.OriginalValues.GetValue<DateTime>(nameof(KeHoachCam.Thang)));
        }
        foreach (var e in db.ChangeTracker.Entries<PhieuNghiepVu>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var p = e.Entity;
            if (LoaiPhieuConstants.IsLifecycle(p.LoaiPhieu)) continue;
            foreach (var d in p.ChiTietGhiNhans) Add(p.LoId, d.PhatSinhLuc);
            if (p.PhieuId > 0 && e.State != EntityState.Added)
            {
                ticketIds.Add(p.PhieuId);
                ticketLos[p.PhieuId] = [p.LoId, e.OriginalValues.GetValue<long>(nameof(PhieuNghiepVu.LoId))];
            }
            else if (p.ChiTietGhiNhans.Count == 0) Add(p.LoId, p.TaoLuc);
        }
        foreach (var e in db.ChangeTracker.Entries<ChiTietGhiNhan>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var d = e.Entity;
            if (d.PhieuNghiepVu != null)
            {
                Add(d.PhieuNghiepVu.LoId, d.PhatSinhLuc);
                if (e.State != EntityState.Added) Add(d.PhieuNghiepVu.LoId, e.OriginalValues.GetValue<DateTime>(nameof(ChiTietGhiNhan.PhatSinhLuc)));
            }
            if (d.PhieuId > 0) ticketIds.Add(d.PhieuId);
            if (e.State != EntityState.Added)
            {
                var oldId = e.OriginalValues.GetValue<long>(nameof(ChiTietGhiNhan.PhieuId));
                ticketIds.Add(oldId);
                var oldLo = await db.PhieuNghiepVus.AsNoTracking().Where(p => p.PhieuId == oldId).Select(p => p.LoId).SingleAsync(ct);
                Add(oldLo, e.OriginalValues.GetValue<DateTime>(nameof(ChiTietGhiNhan.PhatSinhLuc)));
            }
        }
        foreach (var id in ticketIds)
        {
            var p = await db.PhieuNghiepVus.AsNoTracking().Where(p => p.PhieuId == id).Select(p => new { p.LoId, p.TaoLuc }).SingleOrDefaultAsync(ct);
            if (p == null) continue;
            var dates = await db.ChiTietGhiNhans.AsNoTracking().Where(d => d.PhieuId == id).Select(d => d.PhatSinhLuc).ToListAsync(ct);
            if (dates.Count == 0) dates.Add(p.TaoLuc);
            foreach (var at in dates)
            {
                Add(p.LoId, at);
                if (ticketLos.TryGetValue(id, out var los)) foreach (var lo in los) Add(lo, at);
            }
            // Include newly added/changed rows even when only the FK was supplied.
            foreach (var d in db.ChangeTracker.Entries<ChiTietGhiNhan>().Where(e => e.Entity.PhieuId == id
                && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)) Add(p.LoId, d.Entity.PhatSinhLuc);
        }
        foreach (var e in db.ChangeTracker.Entries<SoPhatSinh>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var s = e.Entity;
            var loId = s.PhieuCanCu?.LoId ?? await db.PhieuNghiepVus.AsNoTracking()
                .Where(p => p.PhieuId == s.PhieuCanCuId).Select(p => p.LoId).SingleAsync(ct);
            var at = s.ChiTietNguon?.PhatSinhLuc ?? (s as ButToanDao)?.PhatSinhLuc;
            if (!at.HasValue && s.ChiTietNguonId.HasValue)
                at = await db.ChiTietGhiNhans.AsNoTracking().Where(d => d.ChiTietId == s.ChiTietNguonId).Select(d => (DateTime?)d.PhatSinhLuc).SingleAsync(ct);
            Add(loId, at ?? s.GhiSoLuc);
        }
        return touches;
    }

    public static async Task AssertOpenAsync(ApplicationDbContext db, HashSet<(long LoId, DateTime Date)> touches, CancellationToken ct)
    {
        foreach (var loId in touches.Select(t => t.LoId).Distinct().Order())
        {
            // Same lock as posting, closing a day and closing/reopening a batch.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId}", ct);
            var months = touches.Where(t => t.LoId == loId).Select(t => new DateTime(t.Date.Year, t.Date.Month, 1)).Distinct().ToList();
            var locked = await db.KyKhoas.AsNoTracking().Where(k => k.LoId == loId && months.Contains(k.Thang)).Select(k => (DateTime?)k.Thang).FirstOrDefaultAsync(ct);
            if (locked.HasValue) throw new PeriodLockedException($"Kỳ {locked:MM/yyyy} của lô #{loId} đã khóa. Chủ trại cần mở lại kỳ kèm lý do trước khi thay đổi.");
        }
    }
}
