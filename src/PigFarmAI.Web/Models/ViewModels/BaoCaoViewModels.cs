namespace PigFarmAI.Web.Models.ViewModels;

public class BaoCaoTongHopViewModel
{
    public string TrangThaiFilter { get; set; } = "all";
    public int TongSoLo { get; set; }
    public int TongMoDan { get; set; }
    public int TongChet { get; set; }
    public int TongXuatBan { get; set; }
    public int TongTonHienTai { get; set; }
    public decimal TongCamKg { get; set; }
    public decimal TongKgXuatBan { get; set; }
    public double TyLeSongChung => TongMoDan > 0 ? Math.Round(100d * (TongTonHienTai + TongXuatBan) / TongMoDan, 1) : 0;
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
    public int SoChet { get; set; }
    public int SoXuatBan { get; set; }
    public int TonHienTai { get; set; }
    public decimal TongCamKg { get; set; }
    public decimal TongKgXuatBan { get; set; }
    public double TyLeSong => SoMoDan > 0 ? Math.Round(100d * (TonHienTai + SoXuatBan) / SoMoDan, 1) : 0;
    public decimal TrongLuongBinhQuanXuat => SoXuatBan > 0 ? Math.Round(TongKgXuatBan / SoXuatBan, 1) : 0;
}

