using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public sealed class TepDinhKem
{
    public Guid TepId { get; set; } = Guid.NewGuid();
    public long PhieuId { get; set; }
    public PhieuNghiepVu Phieu { get; set; } = null!;

    [MaxLength(180)]
    public string TenTep { get; set; } = "";

    [MaxLength(30)]
    public string ContentType { get; set; } = "";

    public long KichThuoc { get; set; }
    public DateTime TaiLenLuc { get; set; }
    public byte[] NoiDung { get; set; } = [];
}
