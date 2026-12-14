using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class NotificationsController(
    IRealtimeNotificationService notifications,
    ApplicationDbContext context,
    ILivestockAuthorizationService authorization,
    UserManager<ApplicationUser> userManager,
    IHostApplicationLifetime appLifetime) : Controller
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet]
    public async Task Stream(CancellationToken cancellationToken)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (await authorization.IsAdminRestrictedAsync(User))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        string primaryRole = User.IsInRole(AppRoles.ChuTrai) ? AppRoles.ChuTrai
            : User.IsInRole(AppRoles.QuanLy) ? AppRoles.QuanLy
            : User.IsInRole(AppRoles.NhanVien) ? AppRoles.NhanVien
            : "";
        if (string.IsNullOrEmpty(primaryRole))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";
        Response.ContentType = "text/event-stream; charset=utf-8";

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, appLifetime.ApplicationStopping);
        var ct = linkedCts.Token;

        var (subId, reader) = notifications.Subscribe(userId, primaryRole);
        try
        {
            await Response.WriteAsync(": connected\n\n", ct);
            await Response.Body.FlushAsync(ct);

            while (!ct.IsCancellationRequested)
            {
                using var keepAliveCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                keepAliveCts.CancelAfter(TimeSpan.FromSeconds(25));

                try
                {
                    if (!await reader.WaitToReadAsync(keepAliveCts.Token))
                        break;

                    while (reader.TryRead(out var ev))
                    {
                        var payload = JsonSerializer.Serialize(new
                        {
                            ev.EventId,
                            ev.Kind,
                            ev.Title,
                            ev.Message,
                            ev.Url,
                            ev.LoId,
                            time = ev.CreatedAtUtc.ToLocalTime().ToString("HH:mm")
                        }, JsonOptions);

                        await Response.WriteAsync($"event: notification\ndata: {payload}\n\n", ct);
                        await Response.Body.FlushAsync(ct);
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    await Response.WriteAsync(": keepalive\n\n", ct);
                    await Response.Body.FlushAsync(ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Client disconnected normally.
        }
        finally
        {
            notifications.Unsubscribe(subId);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();

        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        bool owner = User.IsInRole(AppRoles.ChuTrai);
        bool manager = User.IsInRole(AppRoles.QuanLy);
        bool staff = User.IsInRole(AppRoles.NhanVien);

        if (owner || manager)
        {
            var permitted = owner
                ? await authorization.GetPermittedLoIdsAsync(User)
                : await authorization.GetActiveManagedLoIdsAsync(User);
            var query = context.PhieuNghiepVus.AsNoTracking()
                .Include(p => p.LoNuoi)
                .Include(p => p.NguoiLap)
                .Where(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan && permitted.Contains(p.LoId));

            if (owner)
            {
                var staffFeedApprovalIds = TicketSemantics.StaffFeedApprovalIds(context);
                query = query.Where(p => !staffFeedApprovalIds.Contains(p.PhieuId));
            }
            else
            {
                query = query.Where(p =>
                    (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc
                     || p.LoaiPhieu == LoaiPhieuConstants.CanMau
                     || p.LoaiPhieu == LoaiPhieuConstants.KiemDem)
                    && p.NguoiLapId != userId
                    && !(p.LoaiPhieu == LoaiPhieuConstants.ChamSoc
                         && p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && d.SoCon > 0))
                    && !(p.LoaiPhieu == LoaiPhieuConstants.ChamSoc
                         && p.GhiChu != null && p.GhiChu.Contains("Cám theo tuần")));
            }

            var count = await query.CountAsync(cancellationToken);
            var items = await query
                .OrderByDescending(p => p.TaoLuc)
                .Take(8)
                .Select(p => new
                {
                    maPhieu = p.MaPhieu,
                    maLo = p.LoNuoi != null ? p.LoNuoi.MaLo : $"Lô #{p.LoId}",
                    loaiPhieu = p.LoaiPhieu,
                    nguoiLap = p.NguoiLap != null ? (p.NguoiLap.HoTen ?? p.NguoiLap.UserName ?? "Nhân sự") : "Nhân sự",
                    thoiGian = p.TaoLuc.ToString("dd/MM HH:mm"),
                    url = Url.Action("Details", "PhieuNghiepVu", new { id = p.PhieuId }),
                    badgeText = p.LoaiPhieu,
                    badgeClass = "bg-warning-subtle text-warning-emphasis border border-warning-subtle"
                })
                .ToListAsync(cancellationToken);

            return Json(new
            {
                count,
                headerText = "Thông báo phê duyệt",
                allUrl = Url.Action("PendingApproval", "PhieuNghiepVu"),
                emptyText = "Không có phiếu nghiệp vụ nào đang chờ bạn duyệt.",
                items
            });
        }

        if (staff)
        {
            var query = context.PhieuNghiepVus.AsNoTracking()
                .Include(p => p.LoNuoi)
                .Where(p => p.NguoiLapId == userId
                         && (p.TrangThai == TrangThaiPhieuConstants.TraLai
                             || (p.TrangThai == TrangThaiPhieuConstants.ChinhThuc && p.XacNhanLuc >= DateTime.Today)));

            var returnedCount = await context.PhieuNghiepVus.AsNoTracking()
                .CountAsync(p => p.NguoiLapId == userId && p.TrangThai == TrangThaiPhieuConstants.TraLai, cancellationToken);

            var items = await query
                .OrderByDescending(p => p.XacNhanLuc ?? p.TaoLuc)
                .Take(8)
                .Select(p => new
                {
                    maPhieu = p.MaPhieu,
                    maLo = p.LoNuoi != null ? p.LoNuoi.MaLo : $"Lô #{p.LoId}",
                    loaiPhieu = p.LoaiPhieu,
                    nguoiLap = p.TrangThai == TrangThaiPhieuConstants.TraLai ? "Cần chỉnh sửa & gửi lại" : "Đã được phê duyệt",
                    thoiGian = (p.XacNhanLuc ?? p.TaoLuc).ToString("dd/MM HH:mm"),
                    url = Url.Action("Details", "PhieuNghiepVu", new { id = p.PhieuId }),
                    badgeText = p.TrangThai == TrangThaiPhieuConstants.TraLai ? "Trả lại" : "Đã duyệt",
                    badgeClass = p.TrangThai == TrangThaiPhieuConstants.TraLai
                        ? "bg-danger-subtle text-danger border border-danger-subtle"
                        : "bg-success-subtle text-success border border-success-subtle"
                })
                .ToListAsync(cancellationToken);

            return Json(new
            {
                count = returnedCount,
                headerText = "Thông báo phiếu của tôi",
                allUrl = Url.Action("Index", "PhieuNghiepVu"),
                emptyText = "Chưa có phiếu bị trả lại hay cập nhật mới hôm nay.",
                items
            });
        }

        return Json(new { count = 0, headerText = "Thông báo", allUrl = Url.Action("Index", "Home"), emptyText = "Không có thông báo.", items = Array.Empty<object>() });
    }
}
