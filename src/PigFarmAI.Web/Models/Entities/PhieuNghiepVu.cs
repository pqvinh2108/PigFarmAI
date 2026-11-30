using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class PhieuNghiepVu
{
    public long PhieuId { get; set; }

    [Required]
    [MaxLength(50)]
    public string MaPhieu { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? MaPhieuCu { get; set; }

    public long LoId { get; set; }
    public long? LoGocId { get; set; }
    public PhieuDieuChinh? LienKetDieuChinh { get; set; }
    public long? PhieuGocId
    {
        get => LienKetDieuChinh?.PhieuGocId;
        set => LienKetDieuChinh = value is { } id ? new PhieuDieuChinh { PhieuGocId = id } : null;
    }

    [Required]
    [MaxLength(450)]
    public string NguoiLapId { get; set; } = string.Empty;

    public long? DotNhapId { get; set; }

    [MaxLength(450)]
    public string? NguoiXacNhanId { get; set; }

    public DateTime? XacNhanLuc { get; set; }

    [Required]
    [MaxLength(30)]
    public string LoaiPhieu { get; set; } = string.Empty;

    public DateTime TaoLuc { get; set; } = DateTime.Now;

    [Required]
    [MaxLength(30)]
    public string TrangThai { get; set; } = string.Empty;

    public Guid RequestKey { get; set; } = Guid.NewGuid();

    [Timestamp]
    public byte[]? RowVersion { get; set; }

    [MaxLength(1000)]
    public string? GhiChu { get; set; }

    [MaxLength(200)]
    public string? BenNhan { get; set; }

    [MaxLength(100)]
    public string? SoChungTu { get; set; }

    public DateTime? DuKienLuc { get; set; }

    public DateTime? ThoiDiemThucHien { get; set; }

    [MaxLength(1000)]
    public string? PhuongPhap { get; set; }

    [MaxLength(200)]
    public string? MaNguonNgoai { get; set; }

    public int? SucChuaTaiMo { get; set; }

    // Navigation properties
    public LoNuoi? LoNuoi { get; set; }
    public ApplicationUser? NguoiLap { get; set; }
    public ApplicationUser? NguoiXacNhan { get; set; }
    public ICollection<ChiTietGhiNhan> ChiTietGhiNhans { get; set; } = new List<ChiTietGhiNhan>();
    public ICollection<SoPhatSinh> SoPhatSinhs { get; set; } = new List<SoPhatSinh>();
    public ICollection<LichSuXuLy> LichSuXuLys { get; set; } = new List<LichSuXuLy>();
}

public sealed class PhieuDieuChinh
{
    public long PhieuId { get; set; }
    public long PhieuGocId { get; set; }
}

