using System.ComponentModel.DataAnnotations;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Models.ViewModels;

public sealed record TaiChinhLoOption(long LoId, string MaLo, string TenChuong, bool DangHoatDong);

public class HoSoTaiChinhInputModel
{
    [Required]
    public long LoId { get; set; }

    [Range(0, 100000000000, ErrorMessage = "Tiền giống phải từ 0 trở lên")]
    [Display(Name = "Tiền mua heo giống (VNĐ)")]
    public decimal TienGiong { get; set; }

    [Range(0, 10000000, ErrorMessage = "Đơn giá bán/kg không hợp lệ")]
    [Display(Name = "Giá bán heo hơi (VNĐ/kg)")]
    public decimal? DonGiaBanKg { get; set; }

    [Range(0, 1000000, ErrorMessage = "Tổng kg bán không hợp lệ")]
    [Display(Name = "Khối lượng heo bán (kg)")]
    public decimal? SoKgBanTuyChon { get; set; }

    [Range(0, 100000000000, ErrorMessage = "Tổng tiền bán heo phải từ 0 trở lên")]
    [Display(Name = "Tổng tiền bán heo thực thu (VNĐ)")]
    public decimal TienBanHeo { get; set; }

    [MaxLength(1000)]
    [Display(Name = "Ghi chú quyết toán tài chính")]
    public string? GhiChu { get; set; }
}

public class KhoanChiPhiCreateViewModel
{
    [Required]
    public long LoId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn loại chi phí")]
    [Display(Name = "Loại chi phí")]
    public string LoaiChiPhi { get; set; } = LoaiChiPhiConstants.Cam;

    [Required(ErrorMessage = "Vui lòng chọn ngày phát sinh")]
    [Display(Name = "Ngày phát sinh / kêu cám")]
    public DateTime NgayPhatSinh { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Vui lòng nhập nội dung khoản chi")]
    [MaxLength(300, ErrorMessage = "Nội dung tối đa 300 ký tự")]
    [Display(Name = "Nội dung / Tên cám / Lý do chi")]
    public string NoiDung { get; set; } = string.Empty;

    [Range(0.01, 100000, ErrorMessage = "Số lượng bao cám phải lớn hơn 0")]
    [Display(Name = "Số lượng bao cám")]
    public decimal? SoLuongBao { get; set; }

    [Range(1, 500, ErrorMessage = "Quy cách kg/bao phải từ 1 đến 500")]
    [Display(Name = "Quy cách (kg/bao)")]
    public decimal? KgMoiBao { get; set; } = 25m;

    [Range(0, 100000000, ErrorMessage = "Giá mỗi bao cám phải từ 0 trở lên")]
    [Display(Name = "Giá 1 bao cám lần này (VNĐ)")]
    public decimal? DonGia { get; set; }

    [Range(0, 100000000000, ErrorMessage = "Số tiền chi phải từ 0 trở lên")]
    [Display(Name = "Số tiền chi (VNĐ)")]
    public decimal? ThanhTien { get; set; }

    [MaxLength(500)]
    [Display(Name = "Ghi chú thêm")]
    public string? GhiChu { get; set; }
}

public class KhoanChiPhiItemViewModel
{
    public long ChiPhiId { get; set; }
    public string LoaiChiPhi { get; set; } = string.Empty;
    public string LoaiChiPhiLabel => LoaiChiPhiConstants.GetLabel(LoaiChiPhi);
    public DateTime NgayPhatSinh { get; set; }
    public string NoiDung { get; set; } = string.Empty;
    public decimal? SoLuongBao { get; set; }
    public decimal? KgMoiBao { get; set; }
    public decimal? DonGia { get; set; }
    public decimal ThanhTien { get; set; }
    public string? GhiChu { get; set; }
    public string NguoiTaoId { get; set; } = string.Empty;
    public string NguoiTaoTen { get; set; } = string.Empty;
    public DateTime TaoLuc { get; set; }
    public bool CanDelete { get; set; }
}

public class TaiChinhAuditItemViewModel
{
    public long LichSuId { get; set; }
    public DateTime ThoiDiem { get; set; }
    public string HanhDong { get; set; } = string.Empty;
    public string MaLo { get; set; } = string.Empty;
    public long? LoId { get; set; }
    public string NguoiThucHien { get; set; } = string.Empty;
    public string NoiDung { get; set; } = string.Empty;

    public string HanhDongLabel => GetActionLabel(HanhDong);
    public string BadgeClass => GetBadgeClass(HanhDong);

    public static string GetActionLabel(string hanhDong) => hanhDong switch
    {
        LichSuHanhDongConstants.CapNhatTaiChinhLo => "Cập nhật thu & giống",
        LichSuHanhDongConstants.ThemChiPhiLo => "Thêm khoản chi",
        LichSuHanhDongConstants.XoaChiPhiLo => "Xóa khoản chi",
        LichSuHanhDongConstants.NhapExcel => "Nhập Excel",
        _ => hanhDong
    };

    public static string GetBadgeClass(string hanhDong) => hanhDong switch
    {
        LichSuHanhDongConstants.CapNhatTaiChinhLo => "bg-primary-subtle text-primary-emphasis border border-primary-subtle",
        LichSuHanhDongConstants.ThemChiPhiLo => "bg-success-subtle text-success-emphasis border border-success-subtle",
        LichSuHanhDongConstants.XoaChiPhiLo => "bg-danger-subtle text-danger-emphasis border border-danger-subtle",
        LichSuHanhDongConstants.NhapExcel => "bg-info-subtle text-info-emphasis border border-info-subtle",
        _ => "bg-light text-secondary border"
    };
}

public class TaiChinhBatchSummaryRowViewModel
{
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; }
    public DateTime NgayTao { get; set; }
    public decimal DoanhThu { get; set; }
    public decimal TienGiong { get; set; }
    public decimal TienCam { get; set; }
    public decimal TienChuaBenh { get; set; }
    public decimal TienNhanCong { get; set; }
    public decimal ChiPhiKhac { get; set; }
    public int SoKhoanChi { get; set; }

    public decimal TongChiPhi => TienGiong + TienCam + TienChuaBenh + TienNhanCong + ChiPhiKhac;
    public decimal LoiNhuan => DoanhThu - TongChiPhi;
    public bool HasData => DoanhThu > 0 || TongChiPhi > 0;
    public decimal? TySuatLoiNhuan => TongChiPhi > 0 ? Math.Round(LoiNhuan / TongChiPhi * 100m, 1) : null;
}

public class TaiChinhLoPageViewModel
{
    public string ActiveTab { get; set; } = "detail"; // "detail" | "overview"
    public bool IsChuTrai { get; set; }
    public List<TaiChinhLoOption> LoOptions { get; set; } = new();
    public long? SelectedLoId { get; set; }
    public string? MaLo { get; set; }
    public string? TenChuong { get; set; }
    public bool DangHoatDong { get; set; }
    public DateTime? NgayTaoLo { get; set; }
    public bool CanEditHoSo { get; set; }
    public bool CanAddExpense { get; set; }
    public bool CanImportExcel { get; set; }
    public List<DateTime> LockedMonths { get; set; } = new();

    // Đối chiếu số liệu từ sổ nghiệp vụ của lô
    public int TongMoDan { get; set; }
    public int TongChet { get; set; }
    public int SoDanHienTai { get; set; }
    public int TongXuatBanCon { get; set; }
    public decimal TongKgXuatThucTe { get; set; }
    public decimal TongCamKgTrenSo { get; set; }

    // Đầu vào doanh thu & tiền giống
    public HoSoTaiChinhInputModel HoSo { get; set; } = new();
    public KhoanChiPhiCreateViewModel NewExpense { get; set; } = new();

    // Danh sách chi tiết các khoản chi
    public List<KhoanChiPhiItemViewModel> ChiPhiItems { get; set; } = new();

    // Lịch sử thay đổi tài chính của lô (từ LichSuXuLys)
    public List<TaiChinhAuditItemViewModel> LichSuThayDoi { get; set; } = new();

    // Tổng hợp tài chính tất cả các lô trong phạm vi quyền xem & lịch sử toàn trại
    public List<TaiChinhBatchSummaryRowViewModel> AllBatchSummaries { get; set; } = new();
    public List<TaiChinhAuditItemViewModel> AllBatchAudits { get; set; } = new();

    public decimal FarmTongDoanhThu => AllBatchSummaries.Sum(x => x.DoanhThu);
    public decimal FarmTongTienGiong => AllBatchSummaries.Sum(x => x.TienGiong);
    public decimal FarmTongTienCam => AllBatchSummaries.Sum(x => x.TienCam);
    public decimal FarmTongTienChuaBenh => AllBatchSummaries.Sum(x => x.TienChuaBenh);
    public decimal FarmTongTienNhanCong => AllBatchSummaries.Sum(x => x.TienNhanCong);
    public decimal FarmTongChiPhiKhac => AllBatchSummaries.Sum(x => x.ChiPhiKhac);
    public decimal FarmTongChiPhi => AllBatchSummaries.Sum(x => x.TongChiPhi);
    public decimal FarmLoiNhuan => FarmTongDoanhThu - FarmTongChiPhi;
    public bool FarmHasData => FarmTongDoanhThu > 0 || FarmTongChiPhi > 0;
    public decimal? FarmTySuatLoiNhuan => FarmTongChiPhi > 0 ? Math.Round(FarmLoiNhuan / FarmTongChiPhi * 100m, 1) : null;
    public int FarmSoLoCoDuLieu => AllBatchSummaries.Count(x => x.HasData);
    public int FarmSoLoLoi => AllBatchSummaries.Count(x => x.HasData && x.LoiNhuan >= 0);
    public int FarmSoLoLo => AllBatchSummaries.Count(x => x.HasData && x.LoiNhuan < 0);

    // Tổng hợp chi phí
    public decimal TongSoBaoCam => ChiPhiItems
        .Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Cam)
        .Sum(x => x.SoLuongBao ?? 0m);

    public decimal TongKgCamTheoBao => ChiPhiItems
        .Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Cam)
        .Sum(x => (x.SoLuongBao ?? 0m) * (x.KgMoiBao ?? 25m));

    public decimal TongTienCam => ChiPhiItems
        .Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Cam)
        .Sum(x => x.ThanhTien);

    public decimal TongTienChuaBenh => ChiPhiItems
        .Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.ChuaBenh)
        .Sum(x => x.ThanhTien);

    public decimal TongTienNhanCong => ChiPhiItems
        .Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.NhanCong)
        .Sum(x => x.ThanhTien);

    public decimal TongChiPhiKhac => ChiPhiItems
        .Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Khac)
        .Sum(x => x.ThanhTien);

    public decimal TongChiPhi => HoSo.TienGiong + TongTienCam + TongTienChuaBenh + TongTienNhanCong + TongChiPhiKhac;

    public decimal DoanhThuBanHeo => HoSo.TienBanHeo;

    public bool HasFinancialData => DoanhThuBanHeo > 0 || TongChiPhi > 0;

    public decimal LoiNhuan => DoanhThuBanHeo - TongChiPhi;

    public decimal SoKgBanHienHanh => HoSo.SoKgBanTuyChon ?? TongKgXuatThucTe;

    public decimal? GiaThanhMoiKg => SoKgBanHienHanh > 0 ? Math.Round(TongChiPhi / SoKgBanHienHanh, 0) : null;

    public decimal? TySuatLoiNhuan => TongChiPhi > 0 ? Math.Round(LoiNhuan / TongChiPhi * 100m, 1) : null;
}

