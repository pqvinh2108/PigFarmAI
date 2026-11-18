using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class ChiTietGhiNhan
{
    public long ChiTietId { get; set; }

    public long PhieuId { get; set; }

    public int STT { get; set; }

    [Required]
    [MaxLength(30)]
    public string LoaiGhiNhan { get; set; } = string.Empty;

    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;

    public int? SoCon { get; set; }

    public decimal? SoKg { get; set; }

    [MaxLength(1000)]
    public string? NoiDung { get; set; }

    public int? SoSachTaiKiemDem { get; set; }
    public DateTime? DoiChieuLuc { get; set; }

    // Navigation properties
    public PhieuNghiepVu? PhieuNghiepVu { get; set; }
    public SoPhatSinh? SoPhatSinh { get; set; }
}

