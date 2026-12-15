namespace PigFarmAI.Web.Models.ViewModels;

public class BaoCaoTongHopViewModel
{
    public string TrangThaiFilter { get; set; } = "all";
    public long? LoIdFilter { get; set; }
    public DateOnly? TuNgay { get; set; }
    public DateOnly? DenNgay { get; set; }
    public bool HasDateFilter => TuNgay.HasValue || DenNgay.HasValue;
    public List<(long Id, string Code)> LoOptions { get; set; } = [];
    public int TongSoLo { get; set; }
    public int TongMoDan { get; set; }
    public int TongChet { get; set; }
    public int TongXuatBan { get; set; }
    public int TongTonHienTai { get; set; }
    public decimal TongCamKg { get; set; }
    public decimal TongKgXuatBan { get; set; }
    public double TyLeSongChung
    {
        get
        {
            var opened = HasDateFilter ? Items.Sum(i => i.SoMoDanLuyKe ?? i.SoMoDan) : TongMoDan;
            var sold = HasDateFilter ? Items.Sum(i => i.SoXuatBanLuyKe ?? i.SoXuatBan) : TongXuatBan;
            return opened > 0 ? Math.Round(100d * (TongTonHienTai + sold) / opened, 1) : 0;
        }
    }
    
    // Chỉ số hiệu suất toàn trại (Giai đoạn 4)
    public decimal? AdgBinhQuanToanTrai { get; set; }
    public decimal? FcrBinhQuanToanTrai { get; set; }
    public decimal? TongKgTangTrong { get; set; }
    public decimal TongCamTinhFcrKg { get; set; }
    public int SoLoTinhFcr { get; set; }
    public int SoLoTinhAdg { get; set; }

    // Tổng hợp tài chính các lô trong báo cáo
    public decimal TongDoanhThu { get; set; }
    public decimal TongChiPhi { get; set; }
    public decimal TongLoiNhuan => TongDoanhThu - TongChiPhi;
    public int SoLoCoTaiChinh { get; set; }
    public bool HasFinancialData => TongDoanhThu > 0 || TongChiPhi > 0;
    public int SoLoChiSoBatThuong => Items.Count(i => i.IsMetricAbnormal);

    public List<BaoCaoLoItemViewModel> Items { get; set; } = [];
}

public class BaoCaoLoItemViewModel
{
    public long LoId { get; set; }
    public string MaLo { get; set; } = string.Empty;
    public string MaChuong { get; set; } = string.Empty;
    public string TenChuong { get; set; } = string.Empty;
    public bool DangHoatDong { get; set; }
    public DateTime NgayTao { get; set; }
    public DateTime? NgayMoDan { get; set; }
    public int SoNgayNuoi { get; set; }
    public int SoMoDan { get; set; }
    public int? SoMoDanLuyKe { get; set; }
    public int? SoXuatBanLuyKe { get; set; }
    public int SoChet { get; set; }
    public int SoXuatBan { get; set; }
    public int TonHienTai { get; set; }
    public int TonDauKy { get; set; }
    public decimal TongCamKg { get; set; }
    public decimal TongKgXuatBan { get; set; }
    public double TyLeSong => (SoMoDanLuyKe ?? SoMoDan) > 0
        ? Math.Round(100d * (TonHienTai + (SoXuatBanLuyKe ?? SoXuatBan)) / (SoMoDanLuyKe ?? SoMoDan), 1) : 0;
    public decimal TrongLuongBinhQuanXuat => SoXuatBan > 0 ? Math.Round(TongKgXuatBan / SoXuatBan, 1) : 0;

    // Bổ sung các chỉ số chuyên sâu (Mục 18 - Giai đoạn 4)
    public decimal? TongKgGiong { get; set; }
    public decimal? TrongLuongGiongBinhQuan { get; set; }
    public decimal? KhoiLuongCanMauGanNhatKg { get; set; }
    public DateTime? NgayCanMauGanNhat { get; set; }
    public decimal? TrongLuongHienTaiBinhQuan { get; set; }
    public decimal? AdgGramNgay { get; set; } // Tốc độ tăng trọng bình quân (g/con/ngày)
    public decimal? Fcr { get; set; }
    public DateTime? FcrThrough { get; set; }
    public bool FcrIsFinal { get; set; } // Hệ số tiêu tốn thức ăn (kg cám / kg tăng trọng)
    public DateTime? DuKienXuatBan { get; set; }

    // Đối soát Cám Tuần & Hạn mức Tháng (Bước 3)
    public decimal CamTuanThucTeKg { get; set; }
    public decimal CamTuanDinhMucKg { get; set; }
    public decimal HanMucCamThangKg { get; set; }
    public decimal CamDaDungTrongThangKg { get; set; }
    public decimal Week1Kg { get; set; }
    public decimal Week2Kg { get; set; }
    public decimal Week3Kg { get; set; }
    public decimal Week4Kg { get; set; }
    public decimal CamDuThangKg => HanMucCamThangKg - CamDaDungTrongThangKg;

    // Tài chính lô (kết nối /TaiChinhLo)
    public decimal DoanhThu { get; set; }
    public decimal TongChiPhi { get; set; }
    public decimal LoiNhuan => DoanhThu - TongChiPhi;
    public bool HasFinancialData => DoanhThu > 0 || TongChiPhi > 0;

    // Ngưỡng cảnh báo sinh học bất thường cho heo thịt (ADG < 0 hoặc > 1.500 g/ngày; FCR < 1.5 hoặc > 5.0)
    public bool IsAdgAbnormal => AdgGramNgay.HasValue && (AdgGramNgay.Value < 0m || AdgGramNgay.Value > 1500m);
    public bool IsFcrAbnormal => Fcr.HasValue && (Fcr.Value < 1.5m || Fcr.Value > 5.0m);
    public bool IsMetricAbnormal => IsAdgAbnormal || IsFcrAbnormal;
}
