using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;
namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy + "," + AppRoles.NhanVien)]
public sealed class KiemDemController(ApplicationDbContext db, ILivestockAuthorizationService auth,
    ISoPhatSinhService ledger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (await auth.IsAdminRestrictedAsync(User)) return Forbid();
        var ids = await auth.GetPermittedLoIdsAsync(User);
        var tickets = await db.PhieuNghiepVus.AsNoTracking().Include(p => p.LoNuoi).Include(p => p.ChiTietGhiNhans)
            .Where(p => ids.Contains(p.LoId) && (p.LoaiPhieu == LoaiPhieuConstants.KiemDem || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.KiemDem))))
            .OrderByDescending(p => p.TaoLuc).Take(100).ToListAsync(ct);
        var items = new List<KiemDemItem>();
        foreach (var p in tickets)
        {
            var d = p.ChiTietGhiNhans.Single(x => x.LoaiGhiNhan == LoaiGhiNhanConstants.KiemDem);
            items.Add(new(p.PhieuId, p.MaPhieu, p.LoId, p.LoNuoi!.MaLo, p.TrangThai, d.PhatSinhLuc,
                d.SoCon ?? 0, await ledger.GetStockAtTimeAsync(p.LoId, d.PhatSinhLuc), d.SoSachTaiKiemDem, d.DoiChieuLuc));
        }
        ViewBag.ActiveManagedLoIds = User.IsInRole(AppRoles.ChuTrai)
            ? null
            : (await auth.GetActiveManagedLoIdsAsync(User)).ToHashSet();
        return View(items);
    }

    private async Task LoadBatches(CancellationToken ct)
    {
        var ids = await auth.GetActiveManagedLoIdsAsync(User);
        ViewBag.Batches = await db.LoNuois.AsNoTracking().Where(l => ids.Contains(l.LoId) && l.DangHoatDong)
            .OrderBy(l => l.MaLo).Select(l => new PeriodLockBatch(l.LoId, l.MaLo)).ToListAsync(ct);
    }

    [HttpGet]
    public async Task<IActionResult> Preview(long loId, DateTime? phatSinhLuc, CancellationToken ct)
    {
        if (!await auth.CanManageLoAsync(User, loId)) return Forbid();
        if (!phatSinhLuc.HasValue || !IsCountTimeValid(phatSinhLuc.Value)) return BadRequest();
        var openedAt = await TicketSemantics.OpeningAtAsync(db, loId);
        if (!openedAt.HasValue || phatSinhLuc.Value < openedAt.Value) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        return Json(await GetComparisonAsync(loId, phatSinhLuc.Value, ct));
    }

    private static bool IsCountTimeValid(DateTime time) => time >= new DateTime(2000, 1, 1) &&
        time <= DateTime.Now.AddMinutes(5);

    private async Task<KiemDemDoiChieu> GetComparisonAsync(long loId, DateTime at, CancellationToken ct)
    {
        var stock = await ledger.GetStockAtTimeAsync(loId, at);
        var pending = await db.PhieuNghiepVus.AsNoTracking()
            .Where(p => p.LoId == loId && p.LoaiPhieu == LoaiPhieuConstants.ChamSoc &&
                p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
            .Select(p => new { p.PhieuId, p.MaPhieu, SoCon = p.ChiTietGhiNhans
                .Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && d.PhatSinhLuc <= at && d.SoCon > 0)
                .Sum(d => d.SoCon) ?? 0 })
            .Where(p => p.SoCon > 0)
            .OrderBy(p => p.PhieuId)
            .Select(p => new KiemDemPhieuHaoHut(p.PhieuId, p.MaPhieu, p.SoCon))
            .ToListAsync(ct);
        return new(stock, pending);
    }

    [HttpGet]
    public async Task<IActionResult> Create(long? loId, CancellationToken ct)
    {
        if (await auth.IsAdminRestrictedAsync(User)) return Forbid();
        if (loId.HasValue && !await auth.CanManageLoAsync(User, loId.Value)) return Forbid();
        await LoadBatches(ct);
        return View(new KiemDemCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"KD-{DateTime.Now:yyyyMMddHHmmss}",
            PhuongPhap = "Kiểm đếm trực tiếp"
        });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var p = await db.PhieuNghiepVus.AsNoTracking().Include(p => p.ChiTietGhiNhans).SingleOrDefaultAsync(p => p.PhieuId == id, ct);
        if (p == null || p.LoaiPhieu != LoaiPhieuConstants.KiemDem) return NotFound();
        if (await auth.IsAdminRestrictedAsync(User) || !await auth.CanManageLoAsync(User, p.LoId)
            || p.NguoiLapId != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        if (p.TrangThai is not (TrangThaiPhieuConstants.Nhap or TrangThaiPhieuConstants.TraLai)) return BadRequest();
        var d = p.ChiTietGhiNhans.Single();
        await LoadBatches(ct);
        return View("Create", new KiemDemCreateViewModel { PhieuId = id, LoId = p.LoId, MaPhieu = p.MaPhieu,
            RequestKey = p.RequestKey, PhatSinhLuc = d.PhatSinhLuc, SoThucTe = d.SoCon ?? 0, PhuongPhap = p.PhuongPhap ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(KiemDemCreateViewModel model, CancellationToken ct)
    {
        if (await auth.IsAdminRestrictedAsync(User) || !await auth.CanManageLoAsync(User, model.LoId)) return Forbid();
        if (!IsCountTimeValid(model.PhatSinhLuc)) ModelState.AddModelError("PhatSinhLuc", "Thời điểm kiểm đếm không hợp lệ.");
        if (model.RequestKey == Guid.Empty) ModelState.AddModelError("", "Mã yêu cầu không hợp lệ.");
        if (ModelState.IsValid)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {model.LoId}", ct);
                if (!await db.LoNuois.AnyAsync(l => l.LoId == model.LoId && l.DangHoatDong, ct)) throw new InvalidOperationException("Chỉ kiểm đếm trên lô đang hoạt động.");
                var openedAt = await TicketSemantics.OpeningAtAsync(db, model.LoId);
                if (!openedAt.HasValue || model.PhatSinhLuc < openedAt.Value) throw new InvalidOperationException("Thời điểm kiểm đếm phải từ lúc mở đàn chính thức.");
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
                var existing = await db.PhieuNghiepVus.Include(p => p.ChiTietGhiNhans).SingleOrDefaultAsync(p => p.RequestKey == model.RequestKey, ct);
                if (existing != null && model.PhieuId == null)
                {
                    if (existing.NguoiLapId != userId || existing.LoId != model.LoId) return Forbid();
                    return RedirectToAction("Details", "PhieuNghiepVu", new { id = existing.PhieuId });
                }
                PhieuNghiepVu p;
                if (model.PhieuId.HasValue)
                {
                    p = await db.PhieuNghiepVus.Include(p => p.ChiTietGhiNhans).SingleAsync(p => p.PhieuId == model.PhieuId, ct);
                    if (p.LoId != model.LoId || p.NguoiLapId != userId || p.LoaiPhieu != LoaiPhieuConstants.KiemDem) return Forbid();
                    if (p.TrangThai is not (TrangThaiPhieuConstants.Nhap or TrangThaiPhieuConstants.TraLai)) throw new InvalidOperationException("Phiếu không còn được phép sửa.");

                }
                else
                {
                    p = new PhieuNghiepVu { LoId = model.LoId, NguoiLapId = userId, LoaiPhieu = LoaiPhieuConstants.KiemDem, RequestKey = model.RequestKey };
                    db.PhieuNghiepVus.Add(p);
                }
                p.MaPhieu = model.MaPhieu.Trim().ToUpperInvariant();
                p.PhuongPhap = model.PhuongPhap.Trim();
                p.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
                var row = p.ChiTietGhiNhans.SingleOrDefault();
                if (row == null) { row = new() { STT = 1, LoaiGhiNhan = LoaiGhiNhanConstants.KiemDem }; p.ChiTietGhiNhans.Add(row); }
                row.PhatSinhLuc = model.PhatSinhLuc; row.SoCon = model.SoThucTe; row.NoiDung = p.PhuongPhap;
                await db.SaveChangesAsync(ct);
                var comparison = await GetComparisonAsync(model.LoId, model.PhatSinhLuc, ct);
                var snapshot = new KiemDemLucGui(comparison, model.SoThucTe!.Value);
                await ledger.AddAuditLogAsync(userId, p.PhieuId, LichSuHanhDongConstants.GuiXacNhan,
                    "Gửi phiếu kiểm đếm để duyệt.");
                await ledger.AddAuditLogAsync(userId, p.PhieuId, KiemDemLucGui.HanhDong,
                    "Lưu số đối chiếu khi gửi phiếu kiểm đếm.", sauJson: JsonSerializer.Serialize(snapshot));
                await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
                return RedirectToAction("Details", "PhieuNghiepVu", new { id = p.PhieuId });
            }
            catch (InvalidOperationException ex) { await tx.RollbackAsync(ct); ModelState.AddModelError("", ex.Message); }
            catch (DbUpdateException) { await tx.RollbackAsync(ct); ModelState.AddModelError("", "Mã phiếu đã tồn tại hoặc dữ liệu thay đổi đồng thời. Vui lòng tải lại."); }
        }
        await LoadBatches(ct);
        return View(model);
    }

    [Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reconcile(long id, CancellationToken ct)
    {
        var p = await db.PhieuNghiepVus.Include(p => p.ChiTietGhiNhans).SingleOrDefaultAsync(p => p.PhieuId == id, ct);
        if (p == null || TicketSemantics.EffectiveKind(p) != LoaiPhieuConstants.KiemDem) return NotFound();
        if (await auth.IsAdminRestrictedAsync(User) || !await auth.CanManageLoAsync(User, p.LoId)) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {p.LoId}", ct);
            await db.Entry(p).ReloadAsync(ct);
            if (p.TrangThai != TrangThaiPhieuConstants.ChinhThuc) throw new InvalidOperationException("Phiếu kiểm đếm chưa được duyệt.");
            var d = p.ChiTietGhiNhans.Single();
            if (await ledger.GetStockAtTimeAsync(p.LoId, d.PhatSinhLuc) != d.SoCon)
                throw new InvalidOperationException("Sổ vẫn lệch số đếm. Cần bổ sung chứng từ phát sinh hoặc điều chỉnh phiếu sai trước khi đối chiếu lại.");
            d.DoiChieuLuc = DateTime.Now;
            await ledger.AddAuditLogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, "DOI_CHIEU_KIEM_DEM", "Đã đối chiếu số sổ khớp số kiểm đếm; không ghi đè tồn đàn.");
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            TempData["SuccessMessage"] = "Đã xác nhận số sổ khớp kiểm đếm.";
        }
        catch (InvalidOperationException ex) { await tx.RollbackAsync(ct); TempData["ErrorMessage"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}
