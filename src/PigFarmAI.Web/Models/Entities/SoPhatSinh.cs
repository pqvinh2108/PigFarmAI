namespace PigFarmAI.Web.Models.Entities;

public abstract class SoPhatSinh
{
    public long ButToanId { get; set; }

    public long PhieuCanCuId { get; set; }
    public DateTime GhiSoLuc { get; set; } = DateTime.Now;
    public PhieuNghiepVu? PhieuCanCu { get; set; }

    public long? ChiTietNguonId => (this as ButToanGoc)?.ChiTietId;
    public ChiTietGhiNhan? ChiTietNguon => (this as ButToanGoc)?.ChiTiet;
    public long? DaoButToanId => (this as ButToanDao)?.ButToanGocId;
    public ButToanGoc? DaoButToan => (this as ButToanDao)?.ButToanGoc;
}

public sealed class ButToanGoc : SoPhatSinh
{
    public long ChiTietId { get; set; }
    public ChiTietGhiNhan? ChiTiet { get; set; }
}

public sealed class ButToanDao : SoPhatSinh
{
    public long ButToanGocId { get; set; }
    public ButToanGoc? ButToanGoc { get; set; }

    // Effective time is independent of when the reversal was recorded.
    public DateTime? PhatSinhLuc { get; set; }
}

