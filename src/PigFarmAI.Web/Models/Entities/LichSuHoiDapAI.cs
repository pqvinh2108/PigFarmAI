using System.ComponentModel.DataAnnotations;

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

public sealed class NguonHoiDapAI
{
    public long LichSuId { get; set; }
    public int ThuTu { get; set; }
    public long LoId { get; set; }
    // Display values captured when the answer was produced.
    public required string MaLoKhiTraLoi { get; set; }
    public DateTime Ngay { get; set; }
    public required string Nguon { get; set; }
    public long? PhieuId { get; set; }
    public string? MaPhieuKhiTraLoi { get; set; }
    public required string TrangThaiPhieuKhiTraLoi { get; set; }
    public required string TrangThaiNhatKyKhiTraLoi { get; set; }
}
