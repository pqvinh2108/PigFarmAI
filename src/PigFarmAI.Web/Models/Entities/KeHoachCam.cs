using System.ComponentModel.DataAnnotations;

namespace PigFarmAI.Web.Models.Entities;

public class KeHoachCam
{
    public long KeHoachId { get; set; }

    public long LoId { get; set; }

    /// <summary>
    /// Ngày đầu tiên của tháng kế hoạch (yyyy-MM-01).
    /// </summary>
    public DateTime Thang { get; set; }

    /// <summary>
    /// Quỹ cám tháng do Chủ trại cấp (kg).
    /// </summary>
    public decimal QuotaKg { get; set; }

    [MaxLength(450)]
    public string? NguoiCapNhatId { get; set; }

    [MaxLength(150)]
    public string TenKhiCapNhat { get; set; } = string.Empty;

    public DateTime CapNhatLuc { get; set; } = DateTime.Now;

    // Phân bổ 4 tuần do Quản lý chia từ Quỹ Tháng
    public List<KeHoachCamTuan> CacTuan { get; set; } = [];
    public int? WeekBaselineStock { get; set; }

    [MaxLength(450)]
    public string? NguoiPhanChiaId { get; set; }

    [MaxLength(150)]
    public string? TenKhiPhanChia { get; set; }

    public DateTime? PhanChiaLuc { get; set; }

    /// <summary>
    /// Concurrency token (RowVersion) chống ghi đè khi nhiều người cùng lưu đồng thời.
    /// </summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }

    public LoNuoi? LoNuoi { get; set; }

}

public sealed class KeHoachCamTuan
{
    public long KeHoachId { get; set; }
    public int TuanSo { get; set; }
    public decimal SoKg { get; set; }
    public KeHoachCam? KeHoach { get; set; }
}
