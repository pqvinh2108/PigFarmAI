using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.ViewModels;

public class SoPhatSinhHistoryItemViewModel
{
    public long ButToanId { get; set; }
    public long PhieuCanCuId { get; set; }
    public DateTime GhiSoLuc { get; set; }
    public DateTime PhatSinhLuc { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public string LoaiBienDong { get; set; } = string.Empty;
    public string LoaiGhiNhan { get; set; } = string.Empty;
    public bool LaButToanDao { get; set; }
    public int BienDong { get; set; }
    public int SoDanSauBienDong { get; set; }
    public string NoiDung { get; set; } = string.Empty;
}

public record MoLoBatchOption(long LoId, string MaLo, string TenChuong, int SucChua, int SoChuong = 1, string ChiTietChuong = "");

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

    [Range(0.1, 1000000, ErrorMessage = "Tổng khối lượng giống nhập phải lớn hơn 0")]
    [Display(Name = "Tổng khối lượng giống nhập (kg)")]
    public decimal? TongKhoiLuongKg { get; set; }

    [Display(Name = "Trọng lượng bình quân heo giống (kg/con)")]
    public decimal? TrongLuongBinhQuan => (TongKhoiLuongKg.HasValue && SoLuongHeo > 0) ? Math.Round(TongKhoiLuongKg.Value / SoLuongHeo, 2) : null;

    [MaxLength(200)]
    [Display(Name = "Nguồn giống / Trại cung cấp")]
    public string? NguonGiong { get; set; }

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

    [Range(0, 1000000, ErrorMessage = "Hạn mức cám tháng không hợp lệ")]
    [Display(Name = "Hạn mức cám tháng (kg)")]
    public decimal? HanMucCamThangKg { get; set; }

    [Range(0, 250000, ErrorMessage = "Lượng cám theo tuần không hợp lệ")]
    [Display(Name = "Lượng cám theo tuần (kg)")]
    public decimal? SoKgCamTuan { get; set; }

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

    [Display(Name = "Lưu nháp (chưa gửi duyệt)")]
    public bool LuuNhap { get; set; }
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

    [Display(Name = "Trọng lượng bình quân xuất (kg/con)")]
    public decimal TrongLuongBinhQuan => SoLuongXuat > 0 ? Math.Round(TongKhoiLuongKg / SoLuongXuat, 2) : 0m;

    [MaxLength(200)]
    [Display(Name = "Thương lái / Đơn vị mua")]
    public string? ThuongLai { get; set; }

    [MaxLength(100)]
    [Display(Name = "Số chứng từ / Phiếu cân xe / Hóa đơn")]
    public string? SoChungTu { get; set; }

    [Display(Name = "Ngày dự kiến xuất / giao nhận")]
    public DateTime? DuKienLuc { get; set; }

    [MaxLength(800)]
    [Display(Name = "Ghi chú xuất bán")]
    public string? GhiChu { get; set; }

    public Guid RequestKey { get; set; } = Guid.NewGuid();

    [Display(Name = "Xác nhận chính thức ngay (Dành cho Chủ trại)")]
    public bool XacNhanNgay { get; set; }
}

public class CanMauCreateViewModel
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
    [Display(Name = "Mã phiếu cân mẫu")]
    public string MaPhieu { get; set; } = string.Empty;

    [Required(ErrorMessage = "Thời điểm cân mẫu là bắt buộc")]
    [Display(Name = "Thời điểm cân")]
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;

    [Required(ErrorMessage = "Số con cân mẫu là bắt buộc")]
    [Range(1, 10000, ErrorMessage = "Số con cân mẫu phải lớn hơn 0")]
    [Display(Name = "Số con cân mẫu (con)")]
    public int SoConCanMau { get; set; } = 10;

    [Required(ErrorMessage = "Tổng khối lượng mẫu là bắt buộc")]
    [Range(0.1, 100000, ErrorMessage = "Tổng khối lượng mẫu phải lớn hơn 0")]
    [Display(Name = "Tổng khối lượng mẫu cân (kg)")]
    public decimal TongKhoiLuongMauKg { get; set; }

    [Display(Name = "Trọng lượng bình quân (kg/con)")]
    public decimal TrongLuongBinhQuan => SoConCanMau > 0 ? Math.Round(TongKhoiLuongMauKg / SoConCanMau, 2) : 0m;

    [MaxLength(200)]
    [Display(Name = "Phương pháp chọn mẫu")]
    public string? PhuongPhap { get; set; } = "Cân ngẫu nhiên ô đại diện";

    [MaxLength(1000)]
    [Display(Name = "Ghi chú & Đánh giá thể trạng")]
    public string? GhiChu { get; set; }

    public Guid RequestKey { get; set; } = Guid.NewGuid();

    [Display(Name = "Xác nhận chính thức ngay (Dành cho Quản lý / Chủ trại)")]
    public bool XacNhanNgay { get; set; }

    [Display(Name = "Lưu nháp (chưa gửi duyệt)")]
    public bool LuuNhap { get; set; }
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
    public string? BenNhan { get; set; }
    public string? SoChungTu { get; set; }
    public DateTime? DuKienLuc { get; set; }
    public string? LyDoTuChoi { get; set; }
    public int SoLuongChiTiet { get; set; }
    public bool CoHaoHutChamSoc { get; set; }
    public bool CamNhanVienChoQuanLy { get; set; }
}

public class PhieuNghiepVuDetailViewModel
{
    public KiemDemLucGui? DoiChieuKiemDemLucGui { get; set; }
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
    public string? BenNhan { get; set; }
    public string? SoChungTu { get; set; }
    public DateTime? DuKienLuc { get; set; }
    public string? PhuongPhap { get; set; }
    public string? LyDoTuChoi { get; set; }
    public decimal? TrongLuongBinhQuan { get; set; }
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
    public bool CoPhieuCamChoDuyet { get; set; }
    public bool CoPhieuCamChinhThuc { get; set; }
    public bool CoPhieuCamNhap { get; set; }
    public long? PhieuCamNhapId { get; set; }
    public long? PhieuCamChoDuyetId { get; set; }
}

public class DotCanMauHistoryItem
{
    public long PhieuId { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public DateTime NgayCan { get; set; }
    public int NgayTuoiNuoi { get; set; }
    public int SoConCanMau { get; set; }
    public decimal TongKhoiLuongMauKg { get; set; }
    public decimal TrongLuongBinhQuanKg { get; set; }
    public decimal? TangTrongKgSoVoiTruoc { get; set; }
    public decimal? AdgGramNgay { get; set; } // Tốc độ tăng trọng bình quân g/ngày
    public string? PhuongPhap { get; set; }
    public string? GhiChu { get; set; }
}

public class CongViecHangNgayItemViewModel
{
    public bool DaMoDan { get; set; }
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public int SoDanHienTai { get; set; }
    public long NhatKyId { get; set; }
    public DateTime Ngay { get; set; }
    public string QuanLyPhuTrach { get; set; } = string.Empty;
    public string NhanVienPhuTrach { get; set; } = string.Empty;
    public decimal DinhMucCamNgayKg { get; set; }

    // 1. Cấp cám
    public bool DaCapCam { get; set; }
    public decimal? SoKgCamDaCap { get; set; }
    public string TrangThaiCam { get; set; } = string.Empty; // "DA_CAP", "CHO_DUYET", "NHAP", "CHUA_GHI"
    public long? PhieuCamChoDuyetId { get; set; }
    public long? PhieuCamNhapId { get; set; }
    public decimal? SoKgCamTamTinh { get; set; }

    // 2. Kiểm tra heo chết
    public bool DaKiemTraChet { get; set; }
    public int? SoConChetTrongNgay { get; set; }
    public string TrangThaiChet { get; set; } = string.Empty;

    // 3. Quan sát lâm sàng
    public bool DaQuanSat { get; set; }
    public string? BieuHienQuanSat { get; set; }
    public string TrangThaiQuanSat { get; set; } = string.Empty;

    // 4. Cân mẫu định kỳ (nếu trong lịch)
    public bool DaCanMauHomNay { get; set; }
    public decimal? TrongLuongMauHomNay { get; set; }

    // Chốt ngày
    public bool DaChotNgay { get; set; }
    public string? NguoiChot { get; set; }
    public DateTime? ChotLuc { get; set; }

    // Đếm số việc
    public int TongSoViec => 3;
    public int SoViecHoanThanh
    {
        get
        {
            int c = 0;
            if (DaCapCam) c++;
            if (DaKiemTraChet) c++;
            if (DaQuanSat) c++;
            return c;
        }
    }
    public double TyLeHoanThanh => TongSoViec > 0 ? Math.Round((double)SoViecHoanThanh / TongSoViec * 100, 0) : 0;
}

public class DieuChinhCreateViewModel
{
    public long? PhieuDieuChinhId { get; set; }
    public string? RowVersionBase64 { get; set; }
    public long PhieuGocId { get; set; }
    public string MaPhieuGoc { get; set; } = string.Empty;
    public string LoaiPhieuGoc { get; set; } = string.Empty;
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng nhập mã phiếu điều chỉnh.")]
    [System.ComponentModel.DataAnnotations.MaxLength(50)]
    public string MaPhieu { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng chọn thời điểm phát sinh.")]
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;

    public int? SoConCu { get; set; }
    public decimal? SoKgCu { get; set; }

    [System.ComponentModel.DataAnnotations.Range(0, 100000, ErrorMessage = "Số con không hợp lệ.")]
    public int? SoConMoi { get; set; }

    [System.ComponentModel.DataAnnotations.Range(0, 1000000, ErrorMessage = "Khối lượng không hợp lệ.")]
    public decimal? SoKgMoi { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(1000)]
    public string? BieuHienQuanSatMoi { get; set; }

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng nhập lý do điều chỉnh số liệu.")]
    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string LyDoDieuChinh { get; set; } = string.Empty;

    public Guid RequestKey { get; set; } = Guid.NewGuid();
    public bool XacNhanNgay { get; set; }
}

public class QuickFeedBatchRowViewModel
{
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public int SoConHienTai { get; set; }
    public int SoNgayNuoi { get; set; }

    public bool CoBienDong { get; set; }
    public string? LyDoBienDong { get; set; }

    public decimal? HanMucCamThangKg { get; set; }
    public int TuanHienTai { get; set; }
    public decimal? QuyCamTuanHienTaiKg { get; set; }
    public decimal DaCapHomNayKg { get; set; }

    public decimal DeXuatKg { get; set; }
    public decimal Bao25Kg => Math.Round(DeXuatKg / 25m, 1);

    public bool DuDieuKien { get; set; }
    public string? LyDoKhongDuDieuKien { get; set; }
    public bool Chon { get; set; }
    public decimal SoKgNhap { get; set; }
}

public class QuickFeedViewModel
{
    public string RoleMode { get; set; } = "NHANVIEN"; // CHUTRAI | QUANLY | NHANVIEN
    public int TuanHienTai { get; set; }
    public string ThangHienTai { get; set; } = DateTime.Today.ToString("MM/yyyy");
    public List<QuickFeedBatchRowViewModel> Items { get; set; } = [];
}


