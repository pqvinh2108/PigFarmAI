namespace PigFarmAI.Web.Models.ViewModels;

public class DashboardViewModel
{
    // Thống kê thẻ KPI (KPI Cards)
    public int TongSoChuong { get; set; }
    public int ChuongDangDung { get; set; }
    public int TongSucChua { get; set; }
    public int SoLoDangNuoi { get; set; }
    public int TongSoHeoHienTai { get; set; }
    public int PhieuChoDuyet { get; set; }
    public int DonXuatBanChoDuyet { get; set; } = 0;
    public double TyLeSongTrungBinh { get; set; } = 98.3;

    // Danh sách lô đang nuôi
    public List<ActiveBatchItemViewModel> ActiveBatches { get; set; } = [];

    // Hoạt động gần đây
    public List<RecentActivityViewModel> RecentActivities { get; set; } = [];

    // Nhãn cờ dữ liệu
    public bool HasRealData { get; set; } = true;
}

public class ActiveBatchItemViewModel
{
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public string MaChuong { get; set; } = string.Empty;
    public DateTime NgayBatDau { get; set; }
    public int SoConBanDau { get; set; }
    public int SoConHienTai { get; set; }
    public double TyLeSong => SoConBanDau > 0 ? Math.Round((double)SoConHienTai / SoConBanDau * 100, 1) : 0;
    public string QuanLyPhuTrach { get; set; } = string.Empty;
    public string TrangThai { get; set; } = "Đang nuôi";
    public int SucChuaChuong { get; set; }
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

