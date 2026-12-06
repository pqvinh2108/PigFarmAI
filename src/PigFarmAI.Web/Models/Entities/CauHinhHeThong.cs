using System.ComponentModel.DataAnnotations;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Models.Entities;

public sealed class CauHinhHeThong
{
    public const int SingletonId = 1;
    public int Id { get; set; } = SingletonId;
    public bool BatTroLyAI { get; set; } = true;
    [MaxLength(100)]
    public string? MoHinhAI { get; set; }
    public int SucChuaTongTrai { get; set; } = FarmCapacityConstants.DefaultTotalFarmCapacity;
    public Guid PhienBan { get; set; } = Guid.NewGuid();
}
