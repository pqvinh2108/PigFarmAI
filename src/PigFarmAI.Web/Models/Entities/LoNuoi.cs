using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class LoNuoi
{
    public long LoId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn chuồng nuôi")]
    [Display(Name = "Chuồng nuôi")]
    public long ChuongId { get; set; }

    [Required(ErrorMessage = "Mã lô không được để trống")]
    [MaxLength(50)]
    [Display(Name = "Mã lô")]
    public string MaLo { get; set; } = string.Empty;

    [MaxLength(1000)]
    [Display(Name = "Ghi chú")]
    public string? GhiChu { get; set; }

    [Display(Name = "Ngày tạo hồ sơ")]
    public DateTime NgayTao { get; set; } = DateTime.Now;

    [Display(Name = "Đang hoạt động")]
    public bool DangHoatDong { get; set; } = true;

    // Navigation properties
    public Chuong? Chuong { get; set; }
    public ICollection<PhanCong> PhanCongs { get; set; } = new List<PhanCong>();
    public ICollection<PhieuNghiepVu> PhieuNghiepVus { get; set; } = new List<PhieuNghiepVu>();
    public ICollection<NhatKyNgay> NhatKyNgays { get; set; } = new List<NhatKyNgay>();
}

