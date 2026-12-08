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
    Task<List<long>> GetActiveManagedLoIdsAsync(ClaimsPrincipal user);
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
            // Quản lý được xem lô từ khi phân công bắt đầu, kể cả sau khi phân công kết thúc.
            var now = DateTime.Now;
            return await _context.PhanCongs.AnyAsync(p =>
                p.LoId == loId && p.NguoiDungId == appUser.Id && p.TuLuc <= now);
        }

        // Nhân viên: Quyền thao tác trên lô chỉ có hiệu lực trong khoảng phân công hiện tại
        return await _context.PhanCongs.AnyAsync(p => p.LoId == loId && p.NguoiDungId == appUser.Id && p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now));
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
        // Quản lý và Nhân viên: Chỉ được thao tác/ghi/duyệt khi phân công đang còn hiệu lực
        return await _context.PhanCongs.AnyAsync(p =>
            p.LoId == loId
            && p.NguoiDungId == appUser.Id
            && p.TuLuc <= now
            && (p.DenLuc == null || p.DenLuc > now));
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
            // Phân công đã bắt đầu cấp quyền xem, bao gồm quyền xem lịch sử.
            var now = DateTime.Now;
            return await _context.PhanCongs
                .Where(p => p.NguoiDungId == appUser.Id && p.TuLuc <= now)
                .Select(p => p.LoId)
                .Distinct()
                .ToListAsync();
        }

        // Nhân viên: Trả về danh sách lô mà nhân viên đang được phân công trong ca trực hiệu lực
        return await _context.PhanCongs
            .Where(p => p.NguoiDungId == appUser.Id && (p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now)))
            .Select(p => p.LoId)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<long>> GetActiveManagedLoIdsAsync(ClaimsPrincipal user)
    {
        var appUser = await _userManager.GetUserAsync(user);
        if (appUser == null || !appUser.DangHoatDong) return new List<long>();

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.Admin))
            return new List<long>();

        if (!await _userManager.IsInRoleAsync(appUser, AppRoles.QuanLy)
            && !await _userManager.IsInRoleAsync(appUser, AppRoles.NhanVien)
            && !await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
            return new List<long>();

        if (await _userManager.IsInRoleAsync(appUser, AppRoles.ChuTrai))
            return await _context.LoNuois.Select(l => l.LoId).ToListAsync();

        var now = DateTime.Now;
        return await _context.PhanCongs
            .Where(p => p.NguoiDungId == appUser.Id && p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
            .Select(p => p.LoId)
            .Distinct()
            .ToListAsync();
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
            // Quản lý chỉ được kết thúc/bàn giao phân công của NHANVIEN (không được đụng phân công của Quản lý hoặc chính mình)
            if (phanCong.NguoiDungId == appUser.Id) return false;
            var targetUser = await _userManager.FindByIdAsync(phanCong.NguoiDungId);
            if (targetUser == null || !await _userManager.IsInRoleAsync(targetUser, AppRoles.NhanVien)
                || await _userManager.IsInRoleAsync(targetUser, AppRoles.QuanLy)
                || await _userManager.IsInRoleAsync(targetUser, AppRoles.ChuTrai))
            {
                return false;
            }

            return await _context.PhanCongs.AnyAsync(p => 
                p.LoId == phanCong.LoId && 
                p.NguoiDungId == appUser.Id && 
                (p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now)));
        }

        return false;
    }
}

