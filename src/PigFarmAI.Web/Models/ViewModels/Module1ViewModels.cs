using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.ViewModels;

public class ChuongViewModel
{
    public long ChuongId { get; set; }
    public bool DaXacNhanTonChuong { get; set; } = true;
    public long? LoDangNuoiId { get; set; }
    public string? MaLoDangNuoi { get; set; }

    [Display(Name = "Mã lô (không bắt buộc)")]
    public long? LoId { get; set; }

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
    public int SucChua { get; set; } = 100;

    [Display(Name = "Đang hoạt động")]
    public bool DangHoatDong { get; set; } = true;

    public int SoLoDangNuoi { get; set; }
    public bool CoHoSoLo { get; set; }

    [Display(Name = "Số heo hiện tại")]
    public int SoHeoHienTai { get; set; }

    [Display(Name = "Tỷ lệ lấp đầy (%)")]
    public double TyLeLapDay => SucChua > 0 ? Math.Clamp(100.0 * SoHeoHienTai / SucChua, 0, 100) : 0;
}

public sealed record BarnOptionItem(long ChuongId, string MaChuong, string TenChuong, int SucChua, bool Selected);

public sealed record LoNuoiIndexViewModel(
    IReadOnlyList<LoNuoiViewModel> Items,
    string? Query,
    string? Status,
    int Page,
    int PageCount,
    int Total,
    int PageSize = 10,
    int ActiveCount = 0,
    int ClosedCount = 0,
    int PageTotalPigs = 0,
    int PageTotalCapacity = 0,
    int PageTotalBarns = 0,
    int PageUnconfirmedSplitCount = 0);

public sealed class PhanDanViewModel
{
    public long LoId { get; set; }
    public long ButToanTonId { get; set; }
    public string MaLo { get; set; } = "";
    public int TonDan { get; set; }
    public List<PhanDanChuongInput> Chuongs { get; set; } = [];
}

public sealed class PhanDanChuongInput
{
    public long ChuongId { get; set; }
    public string? TenChuong { get; set; }
    public int SucChua { get; set; }
    public int? SoCon { get; set; }
}

public class LoNuoiViewModel
{
    public long LoId { get; set; }

    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất một chuồng nuôi")]
    [Display(Name = "Chuồng nuôi")]
    public List<long> ChuongIds { get; set; } = [];

    public string? TenChuong { get; set; }
    public string? MaChuong { get; set; }
    public int SucChuaChuong { get; set; }
    public int SoConHienTai { get; set; }
    public IReadOnlyList<PigFarmAI.Web.Services.BarnStockRow> BarnStocks { get; set; } = [];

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
    public DateTime? LastLoginUtc { get; set; }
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

public class AdminCreateUserViewModel
{
    [Required(ErrorMessage = "Tên đăng nhập là bắt buộc")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Tên đăng nhập từ 3 đến 50 ký tự")]
    [Display(Name = "Tên đăng nhập")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email là bắt buộc")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [Display(Name = "Địa chỉ Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Họ và tên là bắt buộc")]
    [StringLength(100, ErrorMessage = "Họ và tên tối đa 100 ký tự")]
    [Display(Name = "Họ và tên")]
    public string HoTen { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mật khẩu là bắt buộc")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu khởi tạo")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn vai trò")]
    [Display(Name = "Vai trò hệ thống")]
    public string Role { get; set; } = string.Empty;
}

public class AdminResetPasswordViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mật khẩu mới là bắt buộc")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu mới")]
    public string NewPassword { get; set; } = string.Empty;
}

public class AdminDashboardViewModel
{
    public int SuccessfulLogins { get; set; }
    public int FailedLogins { get; set; }
    public int AiRequests { get; set; }
    public long? AiTokens { get; set; }
    public int TongSoUsers { get; set; }
    public int SoAdmin { get; set; }
    public int SoChuTrai { get; set; }
    public int SoQuanLy { get; set; }
    public int SoNhanVien { get; set; }
    public int SoChuaPhanQuyen { get; set; }
    public int SoBiKhoa { get; set; }

    public bool OpenAiConfigured { get; set; }
    public bool AiEnabled { get; set; } = true;
    public string OpenAiModel { get; set; } = string.Empty;

    public int TongSoChuong { get; set; }
    public int TongSoLo { get; set; }

    public List<AdminAuditLogItemViewModel> RecentAuditLogs { get; set; } = new();
}

public class AdminAuditLogItemViewModel
{
    public DateTime ThoiGian { get; set; }
    public string NguoiThucHien { get; set; } = string.Empty;
    public string HanhDong { get; set; } = string.Empty;
    public string NoiDung { get; set; } = string.Empty;
}


