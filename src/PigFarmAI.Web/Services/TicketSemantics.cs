using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

public static class TicketSemantics
{
    public static IQueryable<long> StaffFeedApprovalIds(ApplicationDbContext db)
    {
        var staff = from membership in db.UserRoles
                    join role in db.Roles on membership.RoleId equals role.Id
                    where role.Name == AppRoles.NhanVien
                    select membership.UserId;
        var supervisors = from membership in db.UserRoles
                          join role in db.Roles on membership.RoleId equals role.Id
                          where role.Name == AppRoles.ChuTrai || role.Name == AppRoles.QuanLy
                          select membership.UserId;

        return db.PhieuNghiepVus.Where(p => p.LoaiPhieu == LoaiPhieuConstants.ChamSoc &&
            staff.Contains(p.NguoiLapId) && !supervisors.Contains(p.NguoiLapId) &&
            p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam && d.SoKg > 0) &&
            !p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && d.SoCon > 0))
            .Select(p => p.PhieuId);
    }

    public static bool HasCareMortality(PhieuNghiepVu ticket) =>
        ticket.LoaiPhieu == LoaiPhieuConstants.ChamSoc && ticket.ChiTietGhiNhans.Any(
            row => row.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && row.SoCon > 0);

    public static Task<DateTime?> OpeningAtAsync(ApplicationDbContext db, long loId) =>
        db.ChiTietGhiNhans.AsNoTracking().Where(d => d.PhieuNghiepVu!.LoId == loId
            && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc && d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
            .Select(d => (DateTime?)d.PhatSinhLuc).MinAsync();

    // A replacement retains DIEU_CHINH as its document type, but its rows keep their business meaning.
    public static string EffectiveKind(PhieuNghiepVu p)
    {
        if (p.LoaiPhieu != LoaiPhieuConstants.DieuChinh) return p.LoaiPhieu;
        var kinds = p.ChiTietGhiNhans.Select(d => d.LoaiGhiNhan).ToHashSet();
        if (kinds.Contains(LoaiGhiNhanConstants.MoDan)) return LoaiPhieuConstants.MoLo;
        if (kinds.Contains(LoaiGhiNhanConstants.XuatDan)) return LoaiPhieuConstants.XuatBan;
        if (kinds.Contains(LoaiGhiNhanConstants.CanMau)) return LoaiPhieuConstants.CanMau;
        if (kinds.Contains(LoaiGhiNhanConstants.KiemDem)) return LoaiPhieuConstants.KiemDem;
        return LoaiPhieuConstants.ChamSoc;
    }

    public const string ExcelSourcePrefix = "EXCEL:";

    public static bool IsExcelOpening(PhieuNghiepVu ticket) =>
        ticket.LoaiPhieu == LoaiPhieuConstants.MoLo &&
        ticket.MaNguonNgoai?.StartsWith(ExcelSourcePrefix, StringComparison.Ordinal) == true;

    public static string? ValidateReplacement(PhieuNghiepVu original, PhieuNghiepVu replacement, int? capacity)
    {
        var kind = EffectiveKind(original);
        if (kind is not (LoaiPhieuConstants.MoLo or LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau or LoaiPhieuConstants.XuatBan or LoaiPhieuConstants.KiemDem))
            return "Loại phiếu chưa hỗ trợ điều chỉnh.";
        if (replacement.ChiTietGhiNhans.Count == 0) return "Phiếu thay thế phải có nội dung.";
        foreach (var d in replacement.ChiTietGhiNhans)
        {
            if (d.PhatSinhLuc > DateTime.Now.AddMinutes(5) || d.PhatSinhLuc < new DateTime(2000, 1, 1))
                return "Thời điểm phát sinh không hợp lệ hoặc ở tương lai.";
            if (d.SoCon is < 0 or > 100000 || d.SoKg is < 0 or > 1000000
                || (d.SoKg.HasValue && decimal.Round(d.SoKg.Value, 3) != d.SoKg.Value)
                || d.NoiDung?.Length > 1000)
                return "Số lượng, khối lượng hoặc nội dung không hợp lệ (kg tối đa 3 chữ số thập phân).";
            var allowed = kind switch
            {
                LoaiPhieuConstants.MoLo => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan && d.SoCon > 0 && (!capacity.HasValue || d.SoCon <= capacity) && (!d.SoKg.HasValue || d.SoKg > 0),
                LoaiPhieuConstants.XuatBan => d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan && d.SoCon > 0 && d.SoKg > 0,
                LoaiPhieuConstants.KiemDem => d.LoaiGhiNhan == LoaiGhiNhanConstants.KiemDem && d.SoCon.HasValue && !d.SoKg.HasValue,
                LoaiPhieuConstants.CanMau => d.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau && d.SoCon > 0 && d.SoKg > 0,
                _ => d.LoaiGhiNhan switch
                {
                    LoaiGhiNhanConstants.Cam => d.SoKg.HasValue && !d.SoCon.HasValue,
                    LoaiGhiNhanConstants.Chet => d.SoCon.HasValue && !d.SoKg.HasValue,
                    LoaiGhiNhanConstants.QuanSat => !string.IsNullOrWhiteSpace(d.NoiDung) && !d.SoCon.HasValue && !d.SoKg.HasValue,
                    _ => false
                }
            };
            if (!allowed) return "Dòng thay thế không đúng loại nghiệp vụ hoặc thiếu số lượng/khối lượng bắt buộc.";
        }
        if (kind != LoaiPhieuConstants.ChamSoc && replacement.ChiTietGhiNhans.Count != 1)
            return "Phiếu mở đàn, cân mẫu hoặc xuất bán cần đúng một dòng số liệu.";
        return null;
    }
}
