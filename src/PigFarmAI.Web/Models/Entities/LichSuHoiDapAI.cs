using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public sealed class LichSuHoiDapAI
{
    public long Id { get; set; }
    [MaxLength(450)]
    public string NguoiDungId { get; set; } = "";
    [MaxLength(12)]
    public string PhamVi { get; set; } = "";
    public long? LoId { get; set; }
    [MaxLength(64)]
    public string KhoaQuyen { get; set; } = "";
    [MaxLength(2000)]
    public string CauHoi { get; set; } = "";
    public string TraLoi { get; set; } = "";
    public string NguonJson { get; set; } = "[]";
    public DateTimeOffset TaoLuc { get; set; }
}
