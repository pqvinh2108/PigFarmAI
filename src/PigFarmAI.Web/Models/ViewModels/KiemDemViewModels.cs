using System.ComponentModel.DataAnnotations;
namespace PigFarmAI.Web.Models.ViewModels;
public class KiemDemCreateViewModel
{
    public long? PhieuId { get; set; }
    public long LoId { get; set; }
    [Required, StringLength(50)] public string MaPhieu { get; set; } = string.Empty;
    public Guid RequestKey { get; set; } = Guid.NewGuid();
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;
    [Required, Range(0, 100000)] public int? SoThucTe { get; set; }
    [Required, StringLength(1000)] public string PhuongPhap { get; set; } = "";
}

public sealed record KiemDemPhieuHaoHut(long PhieuId, string MaPhieu, int SoCon);

public sealed record KiemDemDoiChieu(int TonSo, IReadOnlyList<KiemDemPhieuHaoHut> PhieuHaoHut)
{
    public int HaoHutChoDuyet => PhieuHaoHut.Sum(p => p.SoCon);
    public int TonDuKien => TonSo - HaoHutChoDuyet;
}

public sealed record KiemDemLucGui(KiemDemDoiChieu DoiChieu, int ThucTe)
{
    public const string HanhDong = "GUI_KIEM_DEM_DOI_CHIEU";
}
public sealed record KiemDemItem(long PhieuId, string MaPhieu, long LoId, string MaLo, string TrangThai,
    DateTime PhatSinhLuc, int ThucTe, int SoSachHienTai, int? SoSachTaiDuyet, DateTime? DoiChieuLuc);
