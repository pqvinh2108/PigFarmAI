namespace PigFarmAI.Web.Models.ViewModels;

public class DashboardViewModel
{
    // Thống kê thẻ KPI (KPI Cards)
    public int TongSoChuong { get; set; }
    public int ChuongDangDung { get; set; }
    public int TongSucChua { get; set; }
    public int SucChuaTongTraiMacDinh { get; set; } = PigFarmAI.Web.Models.Constants.FarmCapacityConstants.DefaultTotalFarmCapacity;
    public int SoLoDangNuoi { get; set; }
    public int TongSoHeoHienTai { get; set; }
    public int PhieuChoDuyet { get; set; }
    public int DonXuatBanChoDuyet { get; set; }
    public int PhieuTraLaiCanSua { get; set; }
    public int LoChuaChotHomNay { get; set; }
    public decimal TongCamTieuThuKg { get; set; }
    public double TyLeSongTrungBinh { get; set; }

    // Chỉ số bổ sung Giai đoạn 4
    public decimal? AdgBinhQuan { get; set; }
    public decimal? FcrUocTinh { get; set; }
    public int SoLoHoanThanhChecklistHomNay { get; set; }
    public int TongLoChecklistHomNay { get; set; }
    public int SoLoCanhBaoChetCao { get; set; }
    public int SoLoSapXuatBan { get; set; }

    // Phân quyền Dashboard
    public bool IsChuTrai { get; set; }
    public bool IsQuanLy { get; set; }
    public bool IsNhanVien { get; set; }

    // Cảnh báo vận hành thông minh trong ngày (Mục 17)
    public List<DashboardAlertViewModel> Alerts { get; set; } = [];

    // Danh sách lô đang nuôi
    public List<ActiveBatchItemViewModel> ActiveBatches { get; set; } = [];

    // Phiếu ca trực (Chăm sóc / Cân mẫu) chờ Quản lý duyệt
    public List<PendingShiftTicketViewModel> PendingShiftTickets { get; set; } = [];

    // Hoạt động gần đây
    public List<RecentActivityViewModel> RecentActivities { get; set; } = [];

    // Tổng quan tài chính toàn trại (chỉ dành cho Chủ trại)
    public DashboardFinanceSummaryViewModel? FinanceSummary { get; set; }

    // Nhãn cờ dữ liệu
    public bool HasRealData { get; set; } = true;
}

public class DashboardFinanceSummaryViewModel
{
    public int TongSoLo { get; set; }
    public int SoLoCoDuLieu { get; set; }
    public int SoLoDangLoi { get; set; }
    public int SoLoDangLo { get; set; }
    public decimal TongDoanhThu { get; set; }
    public decimal TongTienGiong { get; set; }
    public decimal TongTienCam { get; set; }
    public decimal TongTienChuaBenh { get; set; }
    public decimal TongTienNhanCong { get; set; }
    public decimal TongChiPhiKhac { get; set; }

    public decimal TongChiPhi => TongTienGiong + TongTienCam + TongTienChuaBenh + TongTienNhanCong + TongChiPhiKhac;
    public decimal LoiNhuanRong => TongDoanhThu - TongChiPhi;
    public bool HasData => TongDoanhThu > 0 || TongChiPhi > 0;
    public decimal? TySuatLoiNhuan => TongChiPhi > 0 ? Math.Round(LoiNhuanRong / TongChiPhi * 100m, 1) : null;
}

public class DashboardAlertViewModel
{
    public string Level { get; set; } = "warning"; // danger, warning, info, success
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Controller { get; set; } = "Home";
    public string Action { get; set; } = "Index";
    public string ActionText { get; set; } = "Kiểm tra";
    public string? BatchCode { get; set; }
    public long? LoId { get; set; }
    public string? Badge { get; set; }
    public bool CanAcknowledgeVet { get; set; }
    public long? MortalityRevision { get; set; }
}

public class ActiveBatchItemViewModel
{
    public IReadOnlyList<PigFarmAI.Web.Services.BarnStockRow> BarnStocks { get; set; } = [];
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public string MaChuong { get; set; } = string.Empty;
    public DateTime NgayBatDau { get; set; }
    public int SoNgayNuoi => Math.Max(0, (DateTime.Today - NgayBatDau.Date).Days);
    public int SoConBanDau { get; set; }
    public int SoConHienTai { get; set; }
    public double TyLeSong => SoConBanDau > 0 ? Math.Round((double)SoConHienTai / SoConBanDau * 100, 1) : 0;
    public decimal TyLeHaoHut => SoConBanDau > 0 ? Math.Round((decimal)(SoConBanDau - SoConHienTai) / SoConBanDau * 100, 1) : 0m;
    public bool DaChotHomNay { get; set; }
    public bool DaCapCamHomNay { get; set; }
    public string QuanLyPhuTrach { get; set; } = string.Empty;
    public string NhanVienPhuTrach { get; set; } = string.Empty;
    public string TrangThai { get; set; } = "Đang nuôi";
    public int SucChuaChuong { get; set; }

    // Thông tin kỹ thuật & ngày xuất (Giai đoạn 4)
    public decimal? TrongLuongBinhQuanKg { get; set; }
    public DateTime? DuKienXuatBan { get; set; }
    public int? SoNgayConLaiDenHanXuat => DuKienXuatBan.HasValue ? (int)(DuKienXuatBan.Value.Date - DateTime.Today).TotalDays : null;

    // Lệnh cám hôm nay (chia từ Quỹ Tuần & số heo chốt hôm qua)
    public decimal LenhCamHomNayKg { get; set; }
    public bool LenhCamTuKeHoachTuan { get; set; }
    public decimal? HanMucCamThangKg { get; set; }
    public int TuanCamHienTai { get; set; }
    public decimal? QuyCamTuanHienTaiKg { get; set; }
}

public class RecentActivityViewModel
{
    public DateTime ThoiGian { get; set; }
    public string TieuDe { get; set; } = string.Empty;
    public string MoTa { get; set; } = string.Empty;
    public string NguoiThucHien { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-activity";
    public string BadgeColor { get; set; } = "success";
    public string LoaiHanhDong { get; set; } = string.Empty;
}

public class PendingShiftTicketViewModel
{
    public bool CoHaoHutChamSoc { get; set; }
    public long PhieuId { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public string LoaiPhieu { get; set; } = string.Empty;
    public string MaLo { get; set; } = string.Empty;
    public string NguoiLap { get; set; } = string.Empty;
    public DateTime NgayNghiepVu { get; set; }
    public string? GhiChu { get; set; }
    public string TrangThai { get; set; } = string.Empty;
}
