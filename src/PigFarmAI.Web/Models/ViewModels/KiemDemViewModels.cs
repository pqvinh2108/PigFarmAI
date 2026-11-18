using System.ComponentModel.DataAnnotations;
namespace PigFarmAI.Web.Models.ViewModels;
public class KiemDemCreateViewModel
{
    public long? PhieuId { get; set; }
    public long LoId { get; set; }
    [Required, StringLength(50)] public string MaPhieu { get; set; } = "KD-" + Guid.NewGuid().ToString("N");
    public Guid RequestKey { get; set; } = Guid.NewGuid();
    public DateTime PhatSinhLuc { get; set; } = DateTime.Now;
    [Range(0, 100000)] public int SoThucTe { get; set; }
    [Required, StringLength(1000)] public string PhuongPhap { get; set; } = "";
}
public sealed record KiemDemItem(long PhieuId, string MaPhieu, long LoId, string MaLo, string TrangThai,
    DateTime PhatSinhLuc, int ThucTe, int SoSachHienTai, int? SoSachTaiDuyet, DateTime? DoiChieuLuc);