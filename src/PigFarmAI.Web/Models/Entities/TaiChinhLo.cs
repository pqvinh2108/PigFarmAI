using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class HoSoTaiChinhLo
{
    public long HoSoId { get; set; }

    public long LoId { get; set; }

    [Display(Name = "Tiền mua heo giống (VNĐ)")]
    public decimal TienGiong { get; set; }

    [Display(Name = "Đơn giá bán heo hơi (VNĐ/kg)")]
    public decimal? DonGiaBanKg { get; set; }

    [Display(Name = "Tổng kg heo bán áp dụng")]
    public decimal? SoKgBanTuyChon { get; set; }

    [Display(Name = "Tổng tiền thu từ bán heo (VNĐ)")]
    public decimal TienBanHeo { get; set; }

    [MaxLength(1000)]
    [Display(Name = "Ghi chú tài chính lô")]
    public string? GhiChu { get; set; }

    [Required]
    [MaxLength(450)]
    public string NguoiCapNhatId { get; set; } = string.Empty;

    public DateTime CapNhatLuc { get; set; } = DateTime.Now;

    public LoNuoi? LoNuoi { get; set; }
    public ApplicationUser? NguoiCapNhat { get; set; }
}

public class KhoanChiPhiLo
{
    public long ChiPhiId { get; set; }

    public long LoId { get; set; }

    [Required]
    [MaxLength(30)]
    public string LoaiChiPhi { get; set; } = string.Empty;

    public DateTime NgayPhatSinh { get; set; } = DateTime.Today;

    [Required]
    [MaxLength(300)]
    public string NoiDung { get; set; } = string.Empty;

    public decimal? SoLuongBao { get; set; }

    public decimal? KgMoiBao { get; set; }

    public decimal? DonGia { get; set; }

    public decimal? SoTienNhap { get; set; }
    public decimal ThanhTien { get; private set; }

    [MaxLength(500)]
    public string? GhiChu { get; set; }

    [Required]
    [MaxLength(450)]
    public string NguoiTaoId { get; set; } = string.Empty;

    public DateTime TaoLuc { get; set; } = DateTime.Now;

    public LoNuoi? LoNuoi { get; set; }
    public ApplicationUser? NguoiTao { get; set; }
}

