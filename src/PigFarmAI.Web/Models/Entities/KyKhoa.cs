using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class KyKhoa
{
    public long KyId { get; set; }
    public long LoId { get; set; }
    public DateTime Thang { get; set; }
    [Required, MaxLength(450)] public string NguoiKhoaId { get; set; } = "";
    public DateTime KhoaLuc { get; set; } = DateTime.Now;
    [Required, MaxLength(500)] public string LyDo { get; set; } = "";
    public LoNuoi? LoNuoi { get; set; }
    public ApplicationUser? NguoiKhoa { get; set; }
}