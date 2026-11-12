using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.ViewModels;

public class SoPhatSinhHistoryItemViewModel
{
    public long ButToanId { get; set; }
    public DateTime GhiSoLuc { get; set; }
    public DateTime PhatSinhLuc { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public string LoaiBienDong { get; set; } = string.Empty;
    public int BienDong { get; set; }
    public int SoDanSauBienDong { get; set; }
    public string NoiDung { get; set; } = string.Empty;
}

public class MoLoCreateViewModel
{
    public long? PhieuId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn lô nuôi")]
    [Display(Name = "Lô nuôi")]
    public long LoId { get; set; }

    public string? MaLo { get; set; }
    public string? TenChuong { get; set; }
    public int SucChuaChuong { get; set; }

    [Required(ErrorMessage = "Mã phiếu là bắt buộc")]
    [MaxLength(50)]
    [Display(Name = "Mã phiếu mở lô")]
    public string MaPhieu { get; set; } = string.Empty;

    [Required(ErrorMessage = "Số lượng nhập đàn là bắt buộc")]
    [Range(1, 100000, ErrorMessage = "Số lượng nhập đàn phải lớn hơn 0")]
    [Display(Name = "Số lượng heo nhập đàn (con)")]
    public int SoLuongHeo { get; set; }

    [Required(ErrorMessage = "Thời điểm phát sinh là bắt buộc")]
    [Display(Name = "Thời điểm mở đàn")]
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;

    [MaxLength(1000)]
    [Display(Name = "Nguồn gốc & Ghi chú")]
    public string? GhiChu { get; set; }

    public Guid RequestKey { get; set; } = Guid.NewGuid();

    [Display(Name = "Xác nhận chính thức ngay (Dành cho Chủ trại)")]
    public bool XacNhanNgay { get; set; }
}

public class ChamSocCreateViewModel
{
    public long? PhieuId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn lô nuôi")]
    [Display(Name = "Lô nuôi")]
    public long LoId { get; set; }

    public string? MaLo { get; set; }
    public string? TenChuong { get; set; }
    public int SoDanHienTai { get; set; }

    [Required(ErrorMessage = "Mã phiếu là bắt buộc")]
    [MaxLength(50)]
    [Display(Name = "Mã phiếu")]
    public string MaPhieu { get; set; } = string.Empty;

    [Required(ErrorMessage = "Thời điểm ghi nhận là bắt buộc")]
    [Display(Name = "Ngày giờ ghi nhận")]
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;

    // 1. Cám cấp
    [Range(0, 10000, ErrorMessage = "Lượng cám cấp không hợp lệ")]
    [Display(Name = "Lượng cám đã cấp (kg)")]
    public decimal? SoKgCam { get; set; }

    // 2. Heo chết
    [Range(0, 1000, ErrorMessage = "Số heo chết không hợp lệ")]
    [Display(Name = "Số heo chết (con)")]
    public int? SoConChet { get; set; }

    [MaxLength(500)]
    [Display(Name = "Nguyên nhân chết (nếu có)")]
    public string? NguyenNhanChet { get; set; }

    [Display(Name = "Xác nhận: Đã kiểm tra chuồng, không phát sinh heo chết trong đợt này")]
    public bool DaKiemTraKhongChet { get; set; }

    // 3. Quan sát sức khỏe lâm sàng
    [MaxLength(1000)]
    [Display(Name = "Biểu hiện sức khỏe quan sát được (Chỉ mang tính ghi nhận lâm sàng, không thay thế chẩn đoán bệnh)")]
    public string? BieuHienQuanSat { get; set; }

    [Display(Name = "Xác nhận: Đã quan sát sức khỏe đàn, không thấy dấu hiệu bất thường")]
    public bool DaKiemTraKhongQuanSat { get; set; }

    public Guid RequestKey { get; set; } = Guid.NewGuid();

    [Display(Name = "Xác nhận chính thức ngay (Dành cho Quản lý / Chủ trại ghi việc thường ngày)")]
    public bool XacNhanNgay { get; set; }
}

public class XuatBanCreateViewModel
{
    public long? PhieuId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn lô nuôi")]
    [Display(Name = "Lô nuôi")]
    public long LoId { get; set; }

    public string? MaLo { get; set; }
    public string? TenChuong { get; set; }
    public int SoDanHienTai { get; set; }

    [Required(ErrorMessage = "Mã phiếu là bắt buộc")]
    [MaxLength(50)]
    [Display(Name = "Mã phiếu xuất bán")]
    public string MaPhieu { get; set; } = string.Empty;

    [Required(ErrorMessage = "Thời điểm xuất bán là bắt buộc")]
    [Display(Name = "Thời điểm xuất chuồng")]
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;

    [Required(ErrorMessage = "Số lượng heo xuất là bắt buộc")]
    [Range(1, 100000, ErrorMessage = "Số lượng heo xuất phải lớn hơn 0")]
    [Display(Name = "Số lượng heo xuất bán (con)")]
    public int SoLuongXuat { get; set; }

    [Required(ErrorMessage = "Tổng khối lượng xuất là bắt buộc")]
    [Range(0.1, 1000000, ErrorMessage = "Tổng khối lượng phải lớn hơn 0")]
    [Display(Name = "Tổng khối lượng (kg)")]
    public decimal TongKhoiLuongKg { get; set; }

    [MaxLength(200)]
    [Display(Name = "Thương lái / Đơn vị mua")]
    public string? ThuongLai { get; set; }

    [MaxLength(800)]
    [Display(Name = "Ghi chú xuất bán")]
    public string? GhiChu { get; set; }

    public Guid RequestKey { get; set; } = Guid.NewGuid();

    [Display(Name = "Xác nhận chính thức ngay (Dành cho Chủ trại)")]
    public bool XacNhanNgay { get; set; }
}

public class PhieuNghiepVuListViewModel
{
    public long PhieuId { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public string LoaiPhieu { get; set; } = string.Empty;
    public string TrangThai { get; set; } = string.Empty;
    public DateTime TaoLuc { get; set; }
    public string NguoiLapId { get; set; } = string.Empty;
    public string NguoiLap { get; set; } = string.Empty;
    public string? NguoiXacNhan { get; set; }
    public DateTime? XacNhanLuc { get; set; }
    public string? GhiChu { get; set; }
    public int SoLuongChiTiet { get; set; }
}

public class PhieuNghiepVuDetailViewModel
{
    public long PhieuId { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public string LoaiPhieu { get; set; } = string.Empty;
    public string TrangThai { get; set; } = string.Empty;
    public DateTime TaoLuc { get; set; }
    public string NguoiLapId { get; set; } = string.Empty;
    public string NguoiLap { get; set; } = string.Empty;
    public string? NguoiXacNhan { get; set; }
    public DateTime? XacNhanLuc { get; set; }
    public string? GhiChu { get; set; }
    public int? SucChuaTaiMo { get; set; }
    public string? RowVersionBase64 { get; set; }
    public Guid RequestKey { get; set; }

    public List<ChiTietGhiNhanItemViewModel> ChiTiets { get; set; } = new();
    public List<LichSuXuLyItemViewModel> LichSus { get; set; } = new();
}

public class LichSuXuLyItemViewModel
{
    public long LichSuId { get; set; }
    public string TenNguoiDung { get; set; } = string.Empty;
    public DateTime ThoiDiem { get; set; }
    public string HanhDong { get; set; } = string.Empty;
    public string? NoiDung { get; set; }
}

public class ChiTietGhiNhanItemViewModel
{
    public long ChiTietId { get; set; }
    public int STT { get; set; }
    public string LoaiGhiNhan { get; set; } = string.Empty;
    public DateTime PhatSinhLuc { get; set; }
    public int? SoCon { get; set; }
    public decimal? SoKg { get; set; }
    public string? NoiDung { get; set; }
}

public class NhatKyNgayViewModel
{
    public long NhatKyId { get; set; }
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public DateTime Ngay { get; set; }
    public bool DaKiemTraCam { get; set; }
    public bool DaKiemTraChet { get; set; }
    public bool DaKiemTraQuanSat { get; set; }
    public bool DaChot => ChotLuc.HasValue;
    public string? NguoiChot { get; set; }
    public DateTime? ChotLuc { get; set; }
    public string? GhiChu { get; set; }
}

