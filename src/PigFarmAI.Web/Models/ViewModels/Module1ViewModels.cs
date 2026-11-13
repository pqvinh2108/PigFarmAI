using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.ViewModels;

public class ChuongViewModel
{
    public long ChuongId { get; set; }

    [Required(ErrorMessage = "Mã chuồng là bắt buộc")]
    [MaxLength(50, ErrorMessage = "Mã chuồng tối đa 50 ký tự")]
    [Display(Name = "Mã chuồng")]
    public string MaChuong { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên chuồng là bắt buộc")]
    [MaxLength(150, ErrorMessage = "Tên chuồng tối đa 150 ký tự")]
    [Display(Name = "Tên chuồng")]
    public string TenChuong { get; set; } = string.Empty;

    [Required(ErrorMessage = "Sức chứa là bắt buộc")]
    [Range(1, 100000, ErrorMessage = "Sức chứa phải lớn hơn 0")]
    [Display(Name = "Sức chứa tối đa (con)")]
    public int SucChua { get; set; }

    [Display(Name = "Đang hoạt động")]
    public bool DangHoatDong { get; set; } = true;

    public int SoLoDangNuoi { get; set; }

    [Display(Name = "Số heo hiện tại")]
    public int SoHeoHienTai { get; set; }

    [Display(Name = "Tỷ lệ lấp đầy (%)")]
    public double TyLeLapDay => SucChua > 0 ? Math.Clamp(100.0 * SoHeoHienTai / SucChua, 0, 100) : 0;
}

public class LoNuoiViewModel
{
    public long LoId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn chuồng nuôi")]
    [Display(Name = "Chuồng nuôi")]
    public long ChuongId { get; set; }

    public string? TenChuong { get; set; }
    public string? MaChuong { get; set; }
    public int SucChuaChuong { get; set; }

    [Required(ErrorMessage = "Mã lô là bắt buộc")]
    [MaxLength(50, ErrorMessage = "Mã lô tối đa 50 ký tự")]
    [Display(Name = "Mã lô")]
    public string MaLo { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Ghi chú tối đa 1000 ký tự")]
    [Display(Name = "Ghi chú")]
    public string? GhiChu { get; set; }

    [Display(Name = "Ngày tạo")]
    public DateTime NgayTao { get; set; } = DateTime.Now;

    [Display(Name = "Trạng thái")]
    public bool DangHoatDong { get; set; } = true;

    public int SoNhanSuPhanCong { get; set; }
}

public class PhanCongViewModel
{
    public long PhanCongId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn lô nuôi")]
    [Display(Name = "Lô nuôi")]
    public long LoId { get; set; }

    public string? MaLo { get; set; }
    public string? TenChuong { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn người phụ trách")]
    [Display(Name = "Người phụ trách")]
    public string NguoiDungId { get; set; } = string.Empty;

    public string? TenNguoiDung { get; set; }
    public string? EmailNguoiDung { get; set; }
    public string? VaiTroNguoiDung { get; set; }

    [Required(ErrorMessage = "Thời gian bắt đầu là bắt buộc")]
    [Display(Name = "Thời gian bắt đầu")]
    public DateTime TuLuc { get; set; } = DateTime.Now;

    [Display(Name = "Thời gian kết thúc")]
    public DateTime? DenLuc { get; set; }

    [MaxLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự")]
    [Display(Name = "Ghi chú công việc")]
    public string? GhiChu { get; set; }

    public bool DangHieuLuc => DenLuc == null || DenLuc > DateTime.Now;
}

public class UserRoleViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string HoTen { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; }
    public List<string> Roles { get; set; } = new();
    public string SelectedRole { get; set; } = string.Empty;
}

public class StaffWorkloadViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string HoTen { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; }
    public int SoLoDangPhuTrach { get; set; }
    public List<string> DanhSachMaLo { get; set; } = new();
}

public class BatchAssignmentDiagramViewModel
{
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public long ChuongId { get; set; }
    public string TenChuong { get; set; } = string.Empty;
    public string MaChuong { get; set; } = string.Empty;
    public int SoHeoHienTai { get; set; }
    public int SucChuaChuong { get; set; }
    public bool DangHoatDong { get; set; }
    public PhanCongViewModel? QuanLyPhuTrach { get; set; }
    public List<PhanCongViewModel> NhanVienPhuTrach { get; set; } = new();
}

public class PhanCongIndexViewModel
{
    public List<PhanCongViewModel> DanhSachPhanCong { get; set; } = new();
    public List<BatchAssignmentDiagramViewModel> SoDoPhanCong { get; set; } = new();
    public List<StaffWorkloadViewModel> TaiCongViecNhanSu { get; set; } = new();
    public long? SelectedLoId { get; set; }
}


