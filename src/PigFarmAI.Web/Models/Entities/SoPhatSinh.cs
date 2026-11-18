namespace PigFarmAI.Web.Models.Entities;

public class SoPhatSinh
{
    public long ButToanId { get; set; }

    public long? ChiTietNguonId { get; set; }

    public long? DaoButToanId { get; set; }

    public long PhieuCanCuId { get; set; }

    // Effective time of a reversal, independent of when it was recorded.
    public DateTime? PhatSinhLuc { get; set; }

    public DateTime GhiSoLuc { get; set; } = DateTime.Now;

    // Navigation properties
    public ChiTietGhiNhan? ChiTietNguon { get; set; }
    public SoPhatSinh? DaoButToan { get; set; }
    public PhieuNghiepVu? PhieuCanCu { get; set; }
}

