using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Services;

public interface ILivestockAuthorizationService
{
    Task<bool> IsAdminRestrictedAsync(ClaimsPrincipal user);
    Task<bool> CanManageBarnsAndBatchesAsync(ClaimsPrincipal user);
    Task<bool> CanAccessLoAsync(ClaimsPrincipal user, long loId);
    Task<bool> CanManageLoAsync(ClaimsPrincipal user, long loId);
    Task<List<long>> GetPermittedLoIdsAsync(ClaimsPrincipal user);
    Task<(bool Allowed, string? ErrorMessage)> CanAssignUserToLoAsync(ClaimsPrincipal currentUser, long loId, string targetUserId);
    Task<bool> CanEndOrHandoverAssignmentAsync(ClaimsPrincipal currentUser, long phanCongId);
}

public class LivestockAuthorizationService : ILivestockAuthorizationService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public LivestockAuthorizationService(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<bool> IsAdminRestrictedAsync(ClaimsPrincipal user)
    {
        var appUser = await _userManager.GetUserAsync(user);
        if (appUser == null || !appUser.DangHoatDong) return false;

        // Yêu cầu: ADMIN không mặc định có quyền xem dữ liệu chăn nuôi
        return await _userManager.IsInRoleAsync(appUser, AppRoles.Admin);
    }

    public async Task<bool> CanManageBarnsAndBatchesAsync(ClaimsPrincipal user)
    {
        var appUser = await _userManager.GetUserAsync(user);
        if (appUser == null || !appUser.DangHoatDong) return false;

        // Chỉ Chủ trại mới được tạo/sửa chuồng và hồ sơ lô
        return await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai);
    }

    public async Task<bool> CanAccessLoAsync(ClaimsPrincipal user, long loId)
    {
        var appUser = await _userManager.GetUserAsync(user);
        if (appUser == null || !appUser.DangHoatDong) return false;

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin))
        {
            return false; // Admin không có quyền
        }

        if (!await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy) && !await _userManager.IsInRoleAsync(appUser, AppRoles.NhanVien) && !await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
            return false;
        if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
        {
            return true; // Chủ trại toàn quyền xem mọi lô
        }

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
        {
            // Quản lý: Có quyền xem các lô đang hoạt động hoặc các lô đã từng phụ trách (kể cả lô đã đóng)
            return await _context.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong)
                || await _context.PhanCongs.AnyAsync(p => p.LoId == loId && p.NguoiDungId == appUser.Id);
        }

        // Nhân viên: Quyền truy cập trên lô được phân công (trong ca hoặc lô đang hoạt động), hoặc lô đang hoạt động nếu chưa có phân công riêng
        var now = DateTime.Now;
        var hasAssigned = await _context.PhanCongs.AnyAsync(p =>
            p.LoId == loId
            && p.NguoiDungId == appUser.Id
            && ((p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                || (p.LoNuoi != null && p.LoNuoi.DangHoatDong)));
        if (hasAssigned) return true;

        var hasAnyStaffAssignment = await _context.PhanCongs.AnyAsync(p =>
            p.NguoiDungId == appUser.Id
            && ((p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                || (p.LoNuoi != null && p.LoNuoi.DangHoatDong)));
        return !hasAnyStaffAssignment && await _context.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong);
    }

    public async Task<bool> CanManageLoAsync(ClaimsPrincipal user, long loId)
    {
        var appUser = await _userManager.GetUserAsync(user);
        if (appUser == null || !appUser.DangHoatDong) return false;

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin))
        {
            return false;
        }

        if (!await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy)
            && !await _userManager.IsInRoleAsync(appUser, AppRoles.NhanVien)
            && !await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
        {
            return false;
        }

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
        {
            return true; // Chủ trại toàn quyền
        }

        var now = DateTime.Now;
        if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
        {
            // Quản lý: Được thao tác/phê duyệt phiếu trên mọi lô đang hoạt động hoặc lô được phân công
            return await _context.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong)
                || await _context.PhanCongs.AnyAsync(p =>
                    p.LoId == loId
                    && p.NguoiDungId == appUser.Id
                    && (p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now)));
        }

        // Nhân viên: Được thao tác/lập phiếu trên lô được phân công (hiệu lực hoặc đang hoạt động), hoặc lô đang hoạt động nếu chưa có phân công riêng
        var hasAssigned = await _context.PhanCongs.AnyAsync(p =>
            p.LoId == loId
            && p.NguoiDungId == appUser.Id
            && ((p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                || (p.LoNuoi != null && p.LoNuoi.DangHoatDong)));
        if (hasAssigned) return true;

        var hasAnyStaffAssignment = await _context.PhanCongs.AnyAsync(p =>
            p.NguoiDungId == appUser.Id
            && ((p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                || (p.LoNuoi != null && p.LoNuoi.DangHoatDong)));
        return !hasAnyStaffAssignment && await _context.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong);
    }

    public async Task<List<long>> GetPermittedLoIdsAsync(ClaimsPrincipal user)
    {
        var appUser = await _userManager.GetUserAsync(user);
        if (appUser == null || !appUser.DangHoatDong) return new List<long>();

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin))
        {
            return new List<long>(); // Không có lô nào
        }

        if (!await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy) && !await _userManager.IsInRoleAsync(appUser, AppRoles.NhanVien) && !await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
            return new List<long>();
        if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
        {
            return await _context.LoNuois.Select(l => l.LoId).ToListAsync();
        }

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
        {
            // Quản lý: Hợp của tất cả các lô đang hoạt động và các lô đã từng được phân công
            var activeLoIds = await _context.LoNuois
                .Where(l => l.DangHoatDong)
                .Select(l => l.LoId)
                .ToListAsync();
            var assignedLoIds = await _context.PhanCongs
                .Where(p => p.NguoiDungId == appUser.Id)
                .Select(p => p.LoId)
                .ToListAsync();
            return activeLoIds.Union(assignedLoIds).Distinct().ToList();
        }

        // Nhân viên: Trả về danh sách lô được phân công đang trong ca hiệu lực hoặc thuộc lô đang hoạt động; nếu rỗng thì fallback về lô đang hoạt động
        var now = DateTime.Now;
        var staffLoIds = await _context.PhanCongs
            .Where(p => p.NguoiDungId == appUser.Id
                && ((p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                    || (p.LoNuoi != null && p.LoNuoi.DangHoatDong)))
            .Select(p => p.LoId)
            .Distinct()
            .ToListAsync();

        if (staffLoIds.Count == 0)
        {
            staffLoIds = await _context.LoNuois
                .Where(l => l.DangHoatDong)
                .Select(l => l.LoId)
                .ToListAsync();
        }

        return staffLoIds;
    }

    public async Task<(bool Allowed, string? ErrorMessage)> CanAssignUserToLoAsync(ClaimsPrincipal currentUser, long loId, string targetUserId)
    {
        var appUser = await _userManager.GetUserAsync(currentUser);
        if (appUser == null) return (false, "Chưa xác thực người dùng.");

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin))
        {
            return (false, "Quản trị viên không có quyền can thiệp phân công chăn nuôi.");
        }

        var targetUser = await _userManager.FindByIdAsync(targetUserId);
        if (targetUser == null) return (false, "Người dùng được phân công không tồn tại.");
        if (!appUser.DangHoatDong || !targetUser.DangHoatDong)
            return (false, "Tài khoản không hoạt động, không thể phân công.");
        if (!await _context.LoNuois.AnyAsync(l => l.LoId == loId && l.DangHoatDong))
            return (false, "Chỉ được phân công trên lô đang hoạt động.");

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
        {
            // Chủ trại: Chỉ hiển thị và phân công trực tiếp vai trò Quản lý
            var isTargetQuanLy = await _userManager.IsInRoleAsync(targetUser, AppRoles.QuanLy);

            if (!isTargetQuanLy)
            {
                return (false, "Chủ trại chỉ có thể phân công người dùng có vai trò Quản lý.");
            }

            return (true, null);
        }

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
        {
            // Quản lý: Chỉ được phân công trong lô mình đang phụ trách
            var isManagingLo = await _context.PhanCongs.AnyAsync(p => 
                p.LoId == loId && 
                p.NguoiDungId == appUser.Id && 
                (p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now)));

            if (!isManagingLo)
            {
                return (false, "Bạn chỉ có thể phân công nhân viên cho các lô nuôi do bạn trực tiếp phụ trách.");
            }

            // Quản lý: Chỉ có thể phân công người dùng có vai trò Nhân viên
            var isTargetNhanVien = await _userManager.IsInRoleAsync(targetUser, AppRoles.NhanVien);
            if (!isTargetNhanVien)
            {
                return (false, "Quản lý chỉ có quyền phân công người dùng có vai trò Nhân viên chăm sóc.");
            }

            return (true, null);
        }

        return (false, "Bạn không có quyền thực hiện phân công nhân sự.");
    }

    public async Task<bool> CanEndOrHandoverAssignmentAsync(ClaimsPrincipal currentUser, long phanCongId)
    {
        var appUser = await _userManager.GetUserAsync(currentUser);
        if (appUser == null || !appUser.DangHoatDong) return false;

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin)) return false;
        if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai)) return true;

        var phanCong = await _context.PhanCongs.FindAsync(phanCongId);
        if (phanCong == null) return false;

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy))
        {
            // Quản lý chỉ được kết thúc/bàn giao phân công của lô mình phụ trách
            return await _context.PhanCongs.AnyAsync(p => 
                p.LoId == phanCong.LoId && 
                p.NguoiDungId == appUser.Id && 
                (p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now)));
        }

        return false;
    }
}

