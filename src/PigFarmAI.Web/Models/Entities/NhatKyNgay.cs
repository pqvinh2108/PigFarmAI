using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class NhatKyNgay
{
    public long NhatKyId { get; set; }

    public long LoId { get; set; }

    public DateTime Ngay { get; set; }

    public bool DaKiemTraCam { get; set; } = false;

    public bool DaKiemTraChet { get; set; } = false;

    public bool DaKiemTraQuanSat { get; set; } = false;

    [MaxLength(450)]
    public string? NguoiChotId { get; set; }

    public DateTime? ChotLuc { get; set; }

    [MaxLength(1000)]
    public string? GhiChu { get; set; }

    // Navigation properties
    public LoNuoi? LoNuoi { get; set; }
    public ApplicationUser? NguoiChot { get; set; }
}

