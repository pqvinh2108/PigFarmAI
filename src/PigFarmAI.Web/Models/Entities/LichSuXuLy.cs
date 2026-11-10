using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class LichSuXuLy
{
    public long LichSuId { get; set; }

    [Required]
    [MaxLength(450)]
    public string NguoiDungId { get; set; } = string.Empty;

    public long? PhieuId { get; set; }

    public DateTime ThoiDiem { get; set; } = DateTime.Now;

    [Required]
    [MaxLength(50)]
    public string HanhDong { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? NoiDung { get; set; }

    public string? TruocJson { get; set; }

    public string? SauJson { get; set; }

    // Navigation properties
    public ApplicationUser? NguoiDung { get; set; }
    public PhieuNghiepVu? Phieu { get; set; }
}

