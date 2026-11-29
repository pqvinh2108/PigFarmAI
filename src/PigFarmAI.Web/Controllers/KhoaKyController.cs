using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
public sealed class KhoaKyController(ApplicationDbContext db, ILivestockAuthorizationService auth,
    PeriodLockService periods, ILogger<KhoaKyController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, long? loId = null, int page = 1)
    {
        if (await auth.IsAdminRestrictedAsync(User)) return Forbid();
        var ids = await auth.GetPermittedLoIdsAsync(User);
        var batches = await db.LoNuois.AsNoTracking().Where(l => ids.Contains(l.LoId)).OrderBy(l => l.MaLo)
            .Select(l => new PeriodLockBatch(l.LoId, l.MaLo)).ToListAsync(ct);
        var query = db.KyKhoas.AsNoTracking().Where(k => ids.Contains(k.LoId));
        if (loId.HasValue) query = query.Where(k => k.LoId == loId.Value);
        const int pageSize = 10;
        var totalPages = Math.Max(1, (int)Math.Ceiling(await query.CountAsync(ct) / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var locks = await query.Include(k => k.LoNuoi).Include(k => k.NguoiKhoa)
            .OrderByDescending(k => k.Thang).ThenBy(k => k.LoId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return View(new PeriodLockViewModel(batches, locks, await auth.CanManageBarnsAndBatchesAsync(User), loId, page, totalPages));
    }

    [Authorize(Roles = AppRoles.ChuTrai)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLock(long loId, string month, bool locked, string reason, CancellationToken ct)
    {
        if (!DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
        {
            TempData["ErrorMessage"] = "Tháng không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            await periods.SetLockedAsync(User, loId, at, locked, reason, ct);
            TempData["SuccessMessage"] = locked ? "Đã khóa kỳ. Dữ liệu tháng này được bảo vệ khỏi thay đổi." : "Đã mở lại kỳ; thao tác được lưu trong lịch sử.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { TempData["ErrorMessage"] = ex.Message; }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Period lock change failed for batch {BatchId}", loId);
            TempData["ErrorMessage"] = "Có thay đổi đồng thời hoặc lỗi lưu dữ liệu; vui lòng tải lại.";
        }
        return RedirectToAction(nameof(Index), new { loId });
    }
}
