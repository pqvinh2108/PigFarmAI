using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

public partial class PhieuNghiepVuController
{
    private const int AttachmentMaxBytes = 10 * 1024 * 1024;
    private const string AttachmentReaders = AppRoles.ChuTrai + "," + AppRoles.QuanLy;

    public sealed record AttachmentItem(Guid Id, string Name, long Size, DateTime UploadedAt);

    private async Task LoadAttachmentsAsync(PhieuNghiepVu ticket, bool canReadBatch,
        bool isReviewer, bool isStaff, string? userId)
    {
        var canManageBatch = (isReviewer || isStaff) &&
            await _authService.CanManageLoAsync(User, ticket.LoId);
        ViewBag.CanUploadAttachment = canManageBatch &&
            (isReviewer || CanStaffAttach(ticket, userId));
        ViewBag.CanDeleteAttachment = isReviewer && canManageBatch;
        ViewBag.CanReadAttachments = isReviewer && canReadBatch;
        if (!isReviewer || !canReadBatch) return;

        ViewBag.Attachments = await _context.TepDinhKems.AsNoTracking()
            .Where(t => t.PhieuId == ticket.PhieuId)
            .OrderByDescending(t => t.TaiLenLuc)
            .Select(t => new AttachmentItem(t.TepId, t.TenTep,
                (long?)EF.Functions.DataLength(t.NoiDung) ?? 0, t.TaiLenLuc))
            .ToListAsync(HttpContext.RequestAborted);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AttachmentReaders + "," + AppRoles.NhanVien)]
    [RequestSizeLimit(AttachmentMaxBytes + 65536)]
    public async Task<IActionResult> UploadAttachment(long id, IFormFile? file, CancellationToken ct)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return Forbid();
        var ticket = await _context.PhieuNghiepVus.AsNoTracking().SingleOrDefaultAsync(p => p.PhieuId == id, ct);
        if (ticket == null || LoaiPhieuConstants.IsLifecycle(ticket.LoaiPhieu)) return NotFound();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isReviewer = User.IsInRole(AppRoles.ChuTrai) || User.IsInRole(AppRoles.QuanLy);
        if ((!isReviewer && !CanStaffAttach(ticket, userId)) ||
            !await _authService.CanManageLoAsync(User, ticket.LoId)) return Forbid();

        if (file is not { Length: > 0 and <= AttachmentMaxBytes })
            return AttachmentError(id, "Chọn tệp PDF, JPG hoặc PNG có dung lượng tối đa 10 MB.");

        var name = Path.GetFileName(file.FileName.Replace('\\', '/')).Trim();
        if (name.Length is 0 or > 180 || name.Any(char.IsControl))
            return AttachmentError(id, "Tên tệp chứng từ không hợp lệ.");
        var bytes = new byte[(int)file.Length];
        await using (var stream = file.OpenReadStream())
            await stream.ReadExactlyAsync(bytes, ct);
        var type = GetAttachmentContentType(name, bytes);
        if (type == null)
            return AttachmentError(id, "Nội dung tệp phải khớp với định dạng PDF, JPG hoặc PNG.");

        await using var tx = await _context.Database.BeginTransactionAsync(ct);
        await LockAttachmentBatchAsync(ticket.LoId, ct);
        var current = await _context.PhieuNghiepVus.AsNoTracking()
            .SingleOrDefaultAsync(p => p.PhieuId == id && p.LoId == ticket.LoId, ct);
        if (current == null) return NotFound();
        if ((!isReviewer && !CanStaffAttach(current, userId)) ||
            !await _authService.CanManageLoAsync(User, current.LoId)) return Forbid();

        _context.TepDinhKems.Add(new TepDinhKem
        {
            PhieuId = id, TenTep = name, ContentType = type,
            TaiLenLuc = DateTime.Now, NoiDung = bytes
        });
        await _soPhatSinhService.AddAuditLogAsync(userId, id, LichSuHanhDongConstants.CapNhat, $"Đính kèm chứng từ {name}.");
        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["SuccessMessage"] = "Đã đính kèm chứng từ.";
        return RedirectToAction(nameof(Details), null, new { id }, "attachments");
    }

    [HttpGet, Authorize(Roles = AttachmentReaders)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ReadAttachment(long id, Guid tepId, bool download, CancellationToken ct)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return Forbid();
        var batchId = await _context.TepDinhKems.AsNoTracking()
            .Where(t => t.TepId == tepId && t.PhieuId == id)
            .Select(t => (long?)t.Phieu.LoId).SingleOrDefaultAsync(ct);
        if (batchId == null) return NotFound();
        if (!await _authService.CanAccessLoAsync(User, batchId.Value)) return Forbid();

        var file = await _context.TepDinhKems.AsNoTracking()
            .SingleOrDefaultAsync(t => t.TepId == tepId && t.PhieuId == id, ct);
        if (file == null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        if (download) return File(file.NoiDung, file.ContentType, file.TenTep);
        var disposition = new ContentDispositionHeaderValue("inline") { FileNameStar = file.TenTep };
        Response.Headers.ContentDisposition = disposition.ToString();
        return File(file.NoiDung, file.ContentType);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AttachmentReaders)]
    public async Task<IActionResult> DeleteAttachment(long id, Guid tepId, CancellationToken ct)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return Forbid();
        var ticket = await _context.PhieuNghiepVus.AsNoTracking().SingleOrDefaultAsync(p => p.PhieuId == id, ct);
        if (ticket == null) return NotFound();
        if (!await _authService.CanManageLoAsync(User, ticket.LoId)) return Forbid();

        await using var tx = await _context.Database.BeginTransactionAsync(ct);
        await LockAttachmentBatchAsync(ticket.LoId, ct);
        if (!await _authService.CanManageLoAsync(User, ticket.LoId)) return Forbid();
        var file = await _context.TepDinhKems.Where(t => t.TepId == tepId && t.PhieuId == id)
            .Select(t => new { t.TenTep }).SingleOrDefaultAsync(ct);
        if (file == null) return NotFound();
        await _context.TepDinhKems.Where(t => t.TepId == tepId && t.PhieuId == id).ExecuteDeleteAsync(ct);
        await _soPhatSinhService.AddAuditLogAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id,
            LichSuHanhDongConstants.CapNhat, $"Xóa chứng từ {file.TenTep}.");
        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["SuccessMessage"] = "Đã xóa chứng từ.";
        return RedirectToAction(nameof(Details), null, new { id }, "attachments");
    }

    private Task LockAttachmentBatchAsync(long id, CancellationToken ct) => _context.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {id}", ct);

    private IActionResult AttachmentError(long id, string message)
    {
        TempData["ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), null, new { id }, "attachments");
    }

    private static bool CanStaffAttach(PhieuNghiepVu ticket, string? userId) =>
        ticket.NguoiLapId == userId && ticket.TrangThai == TrangThaiPhieuConstants.Nhap &&
        !StaffRestrictedTicketTypes.Contains(ticket.LoaiPhieu);

    private static string? GetAttachmentContentType(string name, ReadOnlySpan<byte> bytes)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension == ".pdf")
            return bytes.StartsWith("%PDF-"u8) && bytes.Length >= 10 &&
                bytes[Math.Max(0, bytes.Length - 1024)..].LastIndexOf("%%EOF"u8) >= 0
                ? "application/pdf" : null;

        var imageType = AccountAvatarStore.GetContentType(bytes);
        return (extension, imageType) switch
        {
            (".png", "image/png") or (".jpg" or ".jpeg", "image/jpeg") => imageType,
            _ => null
        };
    }
}
