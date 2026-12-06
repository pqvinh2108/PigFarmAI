using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace PigFarmAI.Web.Models.Entities;

public sealed class DeXuatCamTuan
{
    public Guid Id { get; set; }
    public long LoId { get; set; }
    public LoNuoi Lo { get; set; } = null!;
    public DateTime Thang { get; set; }
    public int Tuan { get; set; }
    [Precision(12, 1)]
    public decimal SoKg { get; set; }
    [Precision(12, 1)]
    public decimal? SoKgDuyet { get; set; }
    [MaxLength(500)]
    public string LyDo { get; set; } = "";
    [MaxLength(450)]
    public string NguoiGuiId { get; set; } = "";
    [MaxLength(450)]
    public string? NguoiXetId { get; set; }
    public DateTime GuiLuc { get; set; }
    public DateTime? XetLuc { get; set; }
    public bool? DaDuyet { get; set; }
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
