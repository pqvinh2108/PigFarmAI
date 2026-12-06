using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Services.AiAssistant;

/// <summary>Vai trò nghiệp vụ dùng trong luồng AI. Quản trị viên không có vai trò AI.</summary>
public enum AiRole
{
    ChuTrai,
    QuanLy,
    NhanVien
}

/// <summary>Mô tả một phạm vi hỏi đáp hiển thị trên trang trợ lý và widget.</summary>
public sealed record AiScopeOption(
    string Code,
    string Label,
    string ShortLabel,
    string Icon,
    string Description,
    bool RequiresLot,
    bool ReadsFarmData);

/// <summary>
/// Danh mục phạm vi hỏi đáp dùng chung cho máy chủ, trang trợ lý và widget.
/// Quy tắc vai trò ở đây là nguồn duy nhất; giao diện chỉ hiển thị kết quả.
/// </summary>
public static class AiScopeCatalog
{
    public static readonly AiScopeOption Chung = new(PhamViAIConstants.Chung,
        "Hỏi đáp chung", "Chung", "bi-globe",
        "Kiến thức kỹ thuật và hướng dẫn thao tác theo quyền. Không đọc dữ liệu nghiệp vụ.", false, false);

    public static readonly AiScopeOption MotLo = new(PhamViAIConstants.MotLo,
        "Theo 1 lô cụ thể", "Một lô", "bi-collection",
        "Phân tích một lô bạn được phép xem: số đàn, cám, cân mẫu, phân công, nhật ký và phiếu.", true, true);

    public static readonly AiScopeOption LoPhuTrach = new(PhamViAIConstants.LoPhuTrach,
        "Các lô tôi phụ trách", "Lô phụ trách", "bi-diagram-3",
        "Tổng hợp các lô có phân công đang hiệu lực: nhân sự, tiến độ, phiếu chờ duyệt và chỉ số.", false, true);

    public static readonly AiScopeOption ViecCuaToi = new(PhamViAIConstants.ViecCuaToi,
        "Công việc của tôi", "Việc của tôi", "bi-list-check",
        "Phân công của bạn, mục kiểm tra chưa hoàn tất, nhật ký cần bổ sung và phiếu do bạn lập.", false, true);

    public static readonly AiScopeOption HeThong = new(PhamViAIConstants.HeThong,
        "Toàn hệ thống", "Toàn hệ thống", "bi-buildings",
        "Toàn trại gồm lô đã kết thúc, phân công, phiếu, kỳ khóa, kế hoạch cám và thống kê tài khoản.", false, true);

    /// <summary>Phạm vi tổng hợp cũ. Không hiển thị trên giao diện mới, chỉ giữ để đọc lịch sử.</summary>
    public static readonly AiScopeOption ToanTraiLegacy = new(PhamViAIConstants.ToanTrai,
        "Tổng hợp lô đang nuôi (cũ)", "Tổng hợp (cũ)", "bi-clock-history",
        "Chế độ tổng hợp của phiên bản trước, giữ lại để xem lịch sử.", false, true);

    private static readonly AiScopeOption[] Known = [Chung, MotLo, LoPhuTrach, ViecCuaToi, HeThong, ToanTraiLegacy];

    public static AiScopeOption? Find(string? code) =>
        Known.FirstOrDefault(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>Các phạm vi hiển thị cho vai trò, theo thứ tự trên giao diện.</summary>
    public static IReadOnlyList<AiScopeOption> ForRole(AiRole role) => role switch
    {
        AiRole.ChuTrai => [HeThong, MotLo, Chung],
        AiRole.QuanLy => [LoPhuTrach, MotLo, Chung],
        _ => [ViecCuaToi, MotLo, Chung]
    };

    /// <summary>Phạm vi mặc định khi mở Trợ lý AI theo vai trò.</summary>
    public static AiScopeOption DefaultScope(AiRole role) => role switch
    {
        AiRole.ChuTrai => HeThong,
        AiRole.QuanLy => LoPhuTrach,
        _ => ViecCuaToi
    };

    /// <summary>Phạm vi máy chủ chấp nhận cho vai trò. Mã tổng hợp cũ vẫn được chấp nhận để giữ lịch sử.</summary>
    public static bool IsAllowed(AiRole role, string code) =>
        code == PhamViAIConstants.ToanTrai || ForRole(role).Any(s => s.Code == code);

    public static string RoleTitle(AiRole role) => role switch
    {
        AiRole.ChuTrai => "Chủ trại",
        AiRole.QuanLy => "Quản lý",
        _ => "Nhân viên"
    };

    /// <summary>Câu lệnh tóm tắt nhanh 1 chạm theo vai trò (dùng cho nút "Tóm tắt hôm nay").</summary>
    public static string QuickBriefingPrompt(AiRole role) => role switch
    {
        AiRole.ChuTrai => "Tóm tắt nhanh tình hình toàn trại hôm nay: tồn đàn, lô hao hụt cao (>3%), phiếu chờ duyệt, lô chưa chốt nhật ký và các điểm cần ưu tiên xử lý.",
        AiRole.QuanLy => "Tóm tắt nhanh các lô tôi đang phụ trách hôm nay: tồn đàn, nhân sự phụ trách, phiếu chờ duyệt, nhật ký chưa chốt và các cảnh báo cần kiểm tra.",
        _ => "Tóm tắt nhanh công việc hôm nay của tôi: các lô đang phân công, mục kiểm tra 3 cờ còn thiếu, nhật ký cần bổ sung và trạng thái phiếu do tôi lập."
    };

    /// <summary>Gợi ý câu hỏi theo vai trò và phạm vi, dùng chung cho trang và widget.</summary>
    public static IReadOnlyList<string> Suggestions(AiRole role, string scope) => (role, scope) switch
    {
        (_, PhamViAIConstants.Chung) when role == AiRole.NhanVien =>
        [
            "Dấu hiệu nhận biết heo ốm, bỏ ăn và cách ly kịp thời?",
            "Quy trình lập phiếu chăm sóc cấp cám đúng quy định?",
            "Cách chọn heo cân mẫu đại diện cho cả đàn?"
        ],
        (_, PhamViAIConstants.Chung) when role == AiRole.QuanLy =>
        [
            "Quy trình chốt nhật ký ngày và điều kiện đủ 3 cờ kiểm tra?",
            "Khi nào cần lập phiếu điều chỉnh thay vì sửa phiếu?",
            "Các biện pháp giảm FCR cho heo thịt giai đoạn vỗ béo?"
        ],
        (_, PhamViAIConstants.Chung) =>
        [
            "Các biện pháp giảm FCR và tiết kiệm thức ăn?",
            "Quy trình khóa kỳ tháng và ảnh hưởng tới phiếu?",
            "Chỉ số hao hụt bao nhiêu là cần cảnh báo?"
        ],
        (_, PhamViAIConstants.MotLo) when role == AiRole.NhanVien =>
        [
            "Hôm nay lô này còn mục kiểm tra nào chưa hoàn tất?",
            "Tồn đàn và hao hụt hiện tại của lô này?",
            "Phiếu tôi lập ở lô này đang ở trạng thái nào?"
        ],
        (_, PhamViAIConstants.MotLo) =>
        [
            "Đánh giá tổng quan lô này: tồn đàn, hao hụt, ADG, FCR?",
            "Ai đang phụ trách lô này và còn phiếu nào chờ duyệt?",
            "Kế hoạch cám tháng này so với thực tế cấp ra sao?"
        ],
        (AiRole.QuanLy, PhamViAIConstants.LoPhuTrach) =>
        [
            "Nhân viên nào đang phụ trách từng lô của tôi?",
            "Lô nào còn phiếu chờ duyệt hoặc chưa chốt nhật ký hôm nay?",
            "So sánh hao hụt và cám tiêu thụ giữa các lô tôi phụ trách?"
        ],
        (AiRole.NhanVien, PhamViAIConstants.ViecCuaToi) =>
        [
            "Hôm nay tôi còn việc gì cần hoàn thành?",
            "Nhật ký ngày nào của tôi cần bổ sung?",
            "Các phiếu tôi lập đang chờ duyệt hoặc bị trả lại?"
        ],
        (AiRole.ChuTrai, PhamViAIConstants.HeThong) =>
        [
            "Hôm nay mỗi Quản lý phụ trách lô nào và lô nào còn phiếu chờ duyệt?",
            "Tổng hợp tồn đàn, hao hụt và cám của toàn trại, gồm lô đã kết thúc?",
            "Thống kê tài khoản theo vai trò và trạng thái?",
            "Trạng thái kỳ khóa và kế hoạch cám tháng này của các lô?"
        ],
        _ => []
    };
}
