using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class Chuong
{
    public long ChuongId { get; set; }

    [Required(ErrorMessage = "Mã chuồng không được để trống")]
    [MaxLength(50)]
    [Display(Name = "Mã chuồng")]
    public string MaChuong { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên chuồng không được để trống")]
    [MaxLength(150)]
    [Display(Name = "Tên chuồng")]
    public string TenChuong { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Sức chứa phải lớn hơn 0")]
    [Display(Name = "Sức chứa tối đa (con)")]
    public int SucChua { get; set; } = 100;

    [Display(Name = "Đang hoạt động")]
    public bool DangHoatDong { get; set; } = true;

    // Navigation properties
    public ICollection<LoNuoi> LoNuois { get; set; } = new List<LoNuoi>();
}
