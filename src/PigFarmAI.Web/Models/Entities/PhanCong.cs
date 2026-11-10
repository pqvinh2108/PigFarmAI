using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class PhanCong
{
    public long PhanCongId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn lô nuôi")]
    [Display(Name = "Lô nuôi")]
    public long LoId { get; set; }

    [Required(ErrorMessage = "Người dùng không được để trống")]
    [MaxLength(450)]
    [Display(Name = "Người phụ trách")]
    public string NguoiDungId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Thời gian bắt đầu không được để trống")]
    [Display(Name = "Bắt đầu từ")]
    public DateTime TuLuc { get; set; } = DateTime.Now;

    [Display(Name = "Kết thúc lúc")]
    public DateTime? DenLuc { get; set; }

    [MaxLength(500)]
    [Display(Name = "Ghi chú phân công")]
    public string? GhiChu { get; set; }

    // Navigation properties
    public LoNuoi? LoNuoi { get; set; }
    public ApplicationUser? NguoiDung { get; set; }
}

