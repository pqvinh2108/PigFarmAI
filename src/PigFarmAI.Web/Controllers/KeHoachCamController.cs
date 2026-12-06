using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy + "," + AppRoles.NhanVien)]
[AutoValidateAntiforgeryToken]
public sealed class KeHoachCamController(
    ApplicationDbContext db, ILivestockAuthorizationService authorization,
    IFeedQuotaService feed, ILivestockMetricService metrics, ISoPhatSinhService ledger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(long? loId)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();
        var ids = await authorization.GetPermittedLoIdsAsync(User);
        var batches = await db.LoNuois.AsNoTracking().Where(l => ids.Contains(l.LoId) && l.DangHoatDong)
            .OrderBy(l => l.MaLo).ToListAsync();
        var batch = loId.HasValue ? batches.SingleOrDefault(l => l.LoId == loId) : batches.FirstOrDefault();
        if (loId.HasValue && batch == null) return Forbid();
        ViewBag.Batches = batches;
        if (batch == null) return View();

        var today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        var stock = await ledger.GetCurrentStockAsync(batch.LoId);
        var opening = await TicketSemantics.OpeningAtAsync(db, batch.LoId);
        var days = opening.HasValue ? (today - opening.Value.Date).Days : 0;
        var daily = opening.HasValue ? metrics.CalculateSuggestedDailyFeedKg(stock, days) : 0m;
        ViewBag.Stock = stock;
        ViewBag.Daily = daily;
        ViewBag.Plan = await feed.GetMonthlyQuotaAsync(batch.LoId, today.Year, today.Month);
        ViewBag.CanWrite = await authorization.CanManageLoAsync(User, batch.LoId);
        ViewBag.RequestId = Guid.NewGuid();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var canReview = User.IsInRole(AppRoles.QuanLy) || User.IsInRole(AppRoles.ChuTrai);
        ViewBag.Proposals = await db.DeXuatCamTuans.AsNoTracking()
            .Where(p => p.LoId == batch.LoId && p.Thang == month &&
                (canReview || p.NguoiGuiId == userId))
            .OrderByDescending(p => p.GuiLuc).ToListAsync();
        return View(batch);
    }

    [HttpPost, Authorize(Roles = AppRoles.NhanVien)]
    public async Task<IActionResult> Propose(long loId, Guid requestId, int tuan, decimal soKg, string? lyDo)
    {
        if (await authorization.IsAdminRestrictedAsync(User) || !await authorization.CanManageLoAsync(User, loId))
            return Forbid();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        if (!ModelState.IsValid || requestId == Guid.Empty || tuan < Math.Min(4, (today.Day - 1) / 7 + 1)
            || tuan > 4 || soKg is < 0 or > 1000000 || string.IsNullOrWhiteSpace(lyDo) || lyDo.Trim().Length > 500)
            return BadRequest("Thông tin đề xuất cám tuần không hợp lệ.");
        if (!await db.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong)) return NotFound();
        if (!await db.DeXuatCamTuans.AnyAsync(p => p.Id == requestId))
        {
            db.DeXuatCamTuans.Add(new DeXuatCamTuan
            {
                Id = requestId, LoId = loId, Thang = month, Tuan = tuan, SoKg = Math.Round(soKg, 1),
                LyDo = lyDo.Trim(), NguoiGuiId = userId, GuiLuc = DateTime.Now
            });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                if (!await db.DeXuatCamTuans.AsNoTracking().AnyAsync(p => p.Id == requestId && p.NguoiGuiId == userId))
                    throw;
            }
        }
        return RedirectToAction(nameof(Index), new { loId });
    }

    [HttpPost, Authorize(Roles = AppRoles.QuanLy)]
    public async Task<IActionResult> Review(Guid id, bool approve, decimal soKg)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();
        var proposal = await db.DeXuatCamTuans.FindAsync(id);
        if (proposal == null) return NotFound();
        var loId = proposal.LoId;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (proposal.NguoiGuiId == userId || !await authorization.CanManageLoAsync(User, loId)) return Forbid();
        if (proposal.XetLuc.HasValue) return RedirectToAction(nameof(Index), new { loId });
        var today = DateTime.Today;
        if (proposal.Thang != new DateTime(today.Year, today.Month, 1) ||
            !await db.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong)) return Conflict();
        if (approve && (!ModelState.IsValid || proposal.Tuan < Math.Min(4, (today.Day - 1) / 7 + 1)
            || soKg is < 0 or > 1000000)) return BadRequest("Phân bổ cám tuần không hợp lệ.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        proposal.NguoiXetId = userId;
        proposal.XetLuc = DateTime.Now;
        proposal.DaDuyet = approve;
        proposal.SoKgDuyet = approve ? Math.Round(soKg, 1) : null;
        if (approve)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT KeHoachId FROM KeHoachCams WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId} AND Thang = {proposal.Thang}");
            var plan = await feed.GetMonthlyQuotaAsync(loId, today.Year, today.Month);
            decimal[] weeks = [plan?.Week1Kg ?? 0, plan?.Week2Kg ?? 0, plan?.Week3Kg ?? 0, plan?.Week4Kg ?? 0];
            weeks[proposal.Tuan - 1] = soKg;
            var result = await feed.SetWeeklyAllocationsAsync(loId, today.Year, today.Month,
                weeks[0], weeks[1], weeks[2], weeks[3], await ledger.GetCurrentStockAsync(loId),
                userId, User.Identity?.Name ?? "");
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.ErrorMessage;
                return RedirectToAction(nameof(Index), new { loId });
            }
        }
        else
        {
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { return Conflict(); }
        }
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index), new { loId });
    }
}
