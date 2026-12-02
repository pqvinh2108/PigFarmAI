using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Services.AiAssistant;

/// <summary>
/// Phạm vi đã được máy chủ xác thực cho một lần hỏi, đọc hoặc xóa lịch sử.
/// </summary>
/// <param name="UserId">Tài khoản lấy từ phiên đăng nhập, không lấy từ yêu cầu.</param>
/// <param name="Role">Vai trò nghiệp vụ hiện hành đọc từ cơ sở dữ liệu.</param>
/// <param name="Mode">Mã phạm vi đã chuẩn hóa.</param>
/// <param name="LoId">Lô được chọn khi phạm vi là một lô.</param>
/// <param name="LoIds">Danh sách lô được đọc trong phạm vi này.</param>
/// <param name="AccessKey">Khóa quyền dùng để lọc lịch sử và phát hiện thay đổi quyền.</param>
/// <param name="ResolvedAt">Thời điểm tra cứu dùng cho mọi truy vấn của lần hỏi.</param>
public sealed record AiScope(
    string UserId,
    AiRole Role,
    string Mode,
    long? LoId,
    IReadOnlyList<long> LoIds,
    string AccessKey,
    DateTime ResolvedAt)
{
    public AiScopeOption Option => AiScopeCatalog.Find(Mode) ?? AiScopeCatalog.Chung;
    public bool ReadsFarmData => Mode != PhamViAIConstants.Chung;
}

public enum AiScopeFailure
{
    None,
    Unauthenticated,
    Forbidden,
    BadRequest,
    Denied,
    NotFound
}

public sealed record AiScopeResolution(AiScope? Scope, AiScopeFailure Failure, string? Error)
{
    public static AiScopeResolution Fail(AiScopeFailure failure, string? error = null) => new(null, failure, error);
}

public interface IAiScopeResolver
{
    Task<AiScopeResolution> ResolveAsync(ClaimsPrincipal user, string? mode, long? loId, CancellationToken ct);
}

/// <summary>
/// Xác định vai trò, phạm vi và danh sách lô được phép cho trợ lý AI.
/// Dùng chung cho Ask, History, ClearHistory và lần kiểm tra lại sau khi AI trả lời.
/// </summary>
public sealed class AiScopeResolver(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager,
    ILivestockAuthorizationService authService) : IAiScopeResolver
{
    /// <summary>
    /// Tăng khi ý nghĩa dữ liệu của các phạm vi mới thay đổi, để lịch sử cũ không bị dùng lại sai phạm vi.
    /// </summary>
    public const string PolicyVersion = "v1";

    public async Task<AiScopeResolution> ResolveAsync(ClaimsPrincipal user, string? mode, long? loId, CancellationToken ct)
    {
        if (user.FindFirstValue(ClaimTypes.NameIdentifier) is not { Length: > 0 } userId)
            return AiScopeResolution.Fail(AiScopeFailure.Unauthenticated);

        var account = await userManager.FindByIdAsync(userId);
        if (account == null) return AiScopeResolution.Fail(AiScopeFailure.Unauthenticated);
        if (!account.DangHoatDong)
            return AiScopeResolution.Fail(AiScopeFailure.Denied, "Tài khoản đang bị vô hiệu hóa.");

        var roles = await userManager.GetRolesAsync(account);
        // Quản trị viên bị chặn khỏi trợ lý nghiệp vụ, kể cả khi có thêm vai trò khác.
        if (roles.Contains(AppRoles.Admin))
            return AiScopeResolution.Fail(AiScopeFailure.Forbidden);

        AiRole? role = roles.Contains(AppRoles.ChuTrai) ? AiRole.ChuTrai
            : roles.Contains(AppRoles.QuanLy) ? AiRole.QuanLy
            : roles.Contains(AppRoles.NhanVien) ? AiRole.NhanVien
            : null;
        if (role == null) return AiScopeResolution.Fail(AiScopeFailure.Forbidden);

        var code = string.IsNullOrWhiteSpace(mode) ? PhamViAIConstants.Chung : mode.Trim().ToUpperInvariant();
        if (AiScopeCatalog.Find(code) == null)
            return AiScopeResolution.Fail(AiScopeFailure.BadRequest, "Phạm vi phân tích không hợp lệ.");
        if (!AiScopeCatalog.IsAllowed(role.Value, code))
            return AiScopeResolution.Fail(AiScopeFailure.Denied, "Phạm vi này không dành cho vai trò của bạn.");

        var now = DateTime.Now;
        List<long> loIds = [];
        long? selectedLot = null;
        switch (code)
        {
            case PhamViAIConstants.MotLo:
                if (loId is null or <= 0)
                    return AiScopeResolution.Fail(AiScopeFailure.BadRequest, "Vui lòng chọn một lô để phân tích.");
                // Thông báo chung để không lộ sự tồn tại của lô ngoài phạm vi.
                if (!await authService.CanAccessLoAsync(user, loId.Value))
                    return AiScopeResolution.Fail(AiScopeFailure.Denied, "Bạn không có quyền xem dữ liệu lô này.");
                if (!await context.LoNuois.AnyAsync(l => l.LoId == loId.Value, ct))
                    return AiScopeResolution.Fail(AiScopeFailure.NotFound, "Không tìm thấy lô nuôi.");
                selectedLot = loId.Value;
                loIds.Add(loId.Value);
                break;

            case PhamViAIConstants.LoPhuTrach:
            case PhamViAIConstants.ViecCuaToi:
                // Chỉ phân công đang hiệu lực tại thời điểm tra cứu.
                loIds = await context.PhanCongs.AsNoTracking()
                    .Where(p => p.NguoiDungId == userId && p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                    .Select(p => p.LoId).Distinct().OrderBy(id => id).ToListAsync(ct);
                break;

            case PhamViAIConstants.HeThong:
                loIds = await context.LoNuois.AsNoTracking().Select(l => l.LoId).OrderBy(id => id).ToListAsync(ct);
                break;

            case PhamViAIConstants.ToanTrai:
                var permitted = await authService.GetPermittedLoIdsAsync(user);
                loIds = await context.LoNuois.AsNoTracking()
                    .Where(l => permitted.Contains(l.LoId) && l.DangHoatDong)
                    .Select(l => l.LoId).OrderBy(id => id).ToListAsync(ct);
                break;
        }

        var roleText = string.Join(",", AppRoles.AllRoles.Where(roles.Contains));
        var key = BuildAccessKey(roleText, code, loIds);
        return new AiScopeResolution(new AiScope(userId, role.Value, code, selectedLot, loIds, key, now), AiScopeFailure.None, null);
    }

    /// <summary>
    /// CHUNG, MOT_LO và mã tổng hợp cũ giữ định dạng khóa trước đây để lịch sử hiện có vẫn đọc được.
    /// Các phạm vi mới thêm mã phạm vi và phiên bản chính sách. Chủ trại xem toàn hệ thống nên khóa
    /// không phụ thuộc danh sách lô, tránh mất lịch sử mỗi khi tạo lô mới.
    /// </summary>
    public static string BuildAccessKey(string roles, string mode, IReadOnlyList<long> loIds)
    {
        var raw = mode switch
        {
            PhamViAIConstants.Chung or PhamViAIConstants.MotLo or PhamViAIConstants.ToanTrai =>
                $"{roles}:{string.Join(",", loIds)}",
            PhamViAIConstants.HeThong => $"{roles}:{mode}:{PolicyVersion}",
            _ => $"{roles}:{mode}:{PolicyVersion}:{string.Join(",", loIds)}"
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
}
