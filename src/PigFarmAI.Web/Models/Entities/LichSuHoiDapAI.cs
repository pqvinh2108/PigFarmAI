using System.ComponentModel.DataAnnotations;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Models.Entities;

public sealed class LichSuHoiDapAI
{
    public long Id { get; set; }
    [MaxLength(450)]
    public string NguoiDungId { get; set; } = "";
    [MaxLength(12)]
    public string PhamVi { get; set; } = "";
    public long? LoId { get; set; }
    [MaxLength(64)]
    public string KhoaQuyen { get; set; } = "";
    [MaxLength(2000)]
    public string CauHoi { get; set; } = "";
    public string TraLoi { get; set; } = "";
    public List<NguonHoiDapAI> CacNguon { get; set; } = [];
    public DateTimeOffset TaoLuc { get; set; }
}

/// <summary>
/// Bản tóm tắt nguồn kiểm chứng đã dùng khi trả lời. Giá trị hiển thị được chụp tại thời điểm trả lời
/// để người dùng đối chiếu, kể cả khi dữ liệu gốc thay đổi sau đó.
/// </summary>
public sealed class NguonHoiDapAI
{
    public long LichSuId { get; set; }
    public int ThuTu { get; set; }
    /// <summary>Loại nguồn: phiếu/sổ phát sinh, phân công, nhật ký, kỳ khóa, kế hoạch cám, tài khoản hoặc tổng hợp.</summary>
    [MaxLength(20)]
    public string LoaiNguon { get; set; } = LoaiNguonAIConstants.Phieu;
    /// <summary>Lô liên quan. Để trống với nguồn tổng hợp hoặc thống kê tài khoản.</summary>
    public long? LoId { get; set; }
    // Display values captured when the answer was produced.
    public string? MaLoKhiTraLoi { get; set; }
    public DateTime Ngay { get; set; }
    public required string Nguon { get; set; }
    public long? PhieuId { get; set; }
    public string? MaPhieuKhiTraLoi { get; set; }
    /// <summary>Mã tham chiếu của nguồn không phải phiếu, ví dụ mã phân công hoặc kỳ khóa.</summary>
    [MaxLength(64)]
    public string? MaThamChieu { get; set; }
    /// <summary>Phạm vi và kỳ tính của nguồn tổng hợp để người dùng đối chiếu.</summary>
    [MaxLength(200)]
    public string? PhamViKhiTraLoi { get; set; }
    /// <summary>Trạng thái của nguồn khi trả lời (với phiếu là trạng thái phiếu).</summary>
    public required string TrangThaiPhieuKhiTraLoi { get; set; }
    public string? TrangThaiNhatKyKhiTraLoi { get; set; }
}
