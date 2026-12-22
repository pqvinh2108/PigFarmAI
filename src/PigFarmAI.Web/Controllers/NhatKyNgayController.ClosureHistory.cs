using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;

namespace PigFarmAI.Web.Controllers;

public partial class NhatKyNgayController
{
    private async Task<List<BatchPeriod>> LoadPeriodsAsync(List<LoNuoi> batches, DateTime today)
    {
        var ids = batches.Select(b => b.LoId).ToList();
        var changes = await _context.PhieuNghiepVus.AsNoTracking()
            .Where(p => ids.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                (p.LoaiPhieu == LoaiPhieuConstants.KetThucLo || p.LoaiPhieu == LoaiPhieuConstants.MoLaiLo))
            .OrderBy(p => p.XacNhanLuc).ThenBy(p => p.PhieuId)
            .Select(p => new BatchChange(p.LoId, p.XacNhanLuc ?? p.TaoLuc, p.LoaiPhieu == LoaiPhieuConstants.MoLaiLo))
            .ToListAsync();
        var byBatch = changes.ToLookup(c => c.LoId);
        return batches.SelectMany(b => ClosureHistory.Periods(b, byBatch[b.LoId], today)).ToList();
    }

    [HttpGet]
    public async Task<IActionResult> LichSuChotNgay(long? loId, long? barnId, DateTime? from, DateTime? to,
        string? state, int page = 1, bool activeOnly = false)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        var user = await _userManager.GetUserAsync(User);
        if (user == null || !user.DangHoatDong) return Forbid();
        var owner = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var canClose = owner || await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var permitted = await _authService.GetActiveManagedLoIdsAsync(User);
        if (loId.HasValue && !permitted.Contains(loId.Value)) return Forbid();
        var batches = await _context.LoNuois.AsNoTracking().Include(b => b.Chuongs)
            .Where(b => permitted.Contains(b.LoId)).OrderBy(b => b.MaLo).ThenBy(b => b.LoId).ToListAsync();
        var selected = batches.Where(b => (!activeOnly || b.DangHoatDong) && (!loId.HasValue || b.LoId == loId) &&
            (!barnId.HasValue || b.Chuongs.Any(c => c.ChuongId == barnId))).ToList();
        var today = DateTime.Today;
        var first = from?.Date ?? DateTime.MinValue;
        var last = to?.Date < today ? to.Value.Date : today;
        if (from?.Date > to?.Date) ModelState.AddModelError("", "Ngày bắt đầu phải trước hoặc trùng ngày kết thúc.");
        if (!ModelState.IsValid) selected.Clear();
        var ids = selected.Select(b => b.LoId).ToList();
        var periods = await LoadPeriodsAsync(selected, today);
        var journals = await _context.NhatKyNgays.AsNoTracking()
            .Where(n => ids.Contains(n.LoId) && n.Ngay >= first && n.Ngay <= last)
            .Select(n => new NhatKyNgay { NhatKyId = n.NhatKyId, LoId = n.LoId, Ngay = n.Ngay, ChotLuc = n.ChotLuc })
            .ToDictionaryAsync(n => (n.LoId, n.Ngay));
        var locks = (await _context.KyKhoas.AsNoTracking().Where(k => ids.Contains(k.LoId))
            .Select(k => new { k.LoId, k.Thang }).ToListAsync()).Select(k => (k.LoId, k.Thang)).ToHashSet();

        // Merge descending date streams, keeping only one candidate per period in memory.
        var queue = new PriorityQueue<(BatchPeriod Period, DateTime Day), (long, long)>();
        void Enqueue(BatchPeriod period, DateTime day)
        {
            if (day >= first && day >= period.Start)
                queue.Enqueue((period, day), (-day.Ticks, period.Batch.LoId));
        }
        foreach (var period in periods) Enqueue(period, period.End < last ? period.End : last);
        var total = 0;
        var overdue = 0;
        page = Math.Max(1, page);
        var rows = new List<ClosureRow>();
        var tail = new Queue<ClosureRow>();
        while (queue.TryDequeue(out var current, out _))
        {
            var (period, day) = current;
            var batch = period.Batch;
            if (day > period.Start) Enqueue(period, day.AddDays(-1));
            journals.TryGetValue((batch.LoId, day), out var journal);
            var row = new ClosureRow(batch, day, journal, locks.Contains((batch.LoId, new DateTime(day.Year, day.Month, 1))));
            if (ClosureHistory.Matches("overdue", row, today)) overdue++;
            if (!ClosureHistory.Matches(state ?? "", row, today)) continue;
            if (total / ClosureHistory.PageSize == page - 1) rows.Add(row);
            if (total % ClosureHistory.PageSize == 0) tail.Clear();
            tail.Enqueue(row);
            total++;
        }
        var pages = Math.Max(1, (total + ClosureHistory.PageSize - 1) / ClosureHistory.PageSize);
        if (page > pages) { page = pages; rows = tail.ToList(); }
        var keys = rows.Where(r => r.Journal != null).Select(r => r.Journal!.NhatKyId).ToList();
        var details = await _context.NhatKyNgays.AsNoTracking().Include(n => n.NguoiChot)
            .Where(n => keys.Contains(n.NhatKyId)).ToDictionaryAsync(n => n.NhatKyId);
        rows = rows.Select(r => r.Journal == null ? r : r with { Journal = details.GetValueOrDefault(r.Journal.NhatKyId) }).ToList();
        return View(new ClosureHistory(batches, rows, loId, barnId, from, to, state ?? "", page, pages,
            total, overdue, canClose, owner, activeOnly));
    }
}
