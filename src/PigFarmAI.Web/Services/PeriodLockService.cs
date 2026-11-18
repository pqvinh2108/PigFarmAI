using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

public sealed class PeriodLockService(ApplicationDbContext db, ILivestockAuthorizationService auth, ISoPhatSinhService ledger)
{
    public async Task SetLockedAsync(ClaimsPrincipal user, long loId, DateTime month, bool locked, string reason, CancellationToken ct)
    {
        if (await auth.IsAdminRestrictedAsync(user) || !await auth.CanManageBarnsAndBatchesAsync(user))
            throw new UnauthorizedAccessException();
        if (month.Day != 1 || month.TimeOfDay != TimeSpan.Zero || month.Year < 2000
            || month >= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1))
            throw new InvalidOperationException("Chỉ khóa/mở kỳ tháng đã kết thúc, từ năm 2000 trở đi.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            throw new InvalidOperationException("Cần lý do từ 1 đến 500 ký tự.");
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId}", ct);
        if (!await db.LoNuois.AnyAsync(l => l.LoId == loId, ct)) throw new InvalidOperationException("Không tìm thấy lô nuôi.");
        var existing = await db.KyKhoas.SingleOrDefaultAsync(k => k.LoId == loId && k.Thang == month, ct);
        if (locked && existing == null)
        {
            var end = month.AddMonths(1);
            if (await db.NhatKyNgays.AnyAsync(n => n.LoId == loId && n.Ngay >= month && n.Ngay < end && n.ChotLuc == null, ct))
                throw new InvalidOperationException("Tháng này còn nhật ký chưa chốt. Cần kiểm tra và chốt trước khi khóa kỳ.");
            if (await db.PhieuNghiepVus.AnyAsync(p => p.LoId == loId
                && (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai)
                && (p.ChiTietGhiNhans.Any(d => d.PhatSinhLuc >= month && d.PhatSinhLuc < end)
                    || (!p.ChiTietGhiNhans.Any() && p.TaoLuc >= month && p.TaoLuc < end)), ct))
                throw new InvalidOperationException("Tháng này còn phiếu nháp, chờ duyệt hoặc trả lại. Cần xử lý trước khi khóa kỳ.");
            if (await StockReconciliation.HasUnresolvedAsync(db, ledger, loId, month, end, ct))
                throw new InvalidOperationException("Tháng này còn kiểm đếm chưa đối chiếu hoặc lệch số sổ.");
            db.KyKhoas.Add(new KyKhoa { LoId = loId, Thang = month, NguoiKhoaId = userId, LyDo = reason.Trim() });
        }
        else if (!locked && existing != null) db.KyKhoas.Remove(existing);
        else { await transaction.CommitAsync(ct); return; }
        await ledger.AddAuditLogAsync(userId, null, locked ? "KHOA_KY" : "MO_KY",
            $"{(locked ? "Khóa" : "Mở lại")} kỳ {month:MM/yyyy}, lô #{loId}. Lý do: {reason.Trim()}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}