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
    public string NguoiCapNhatId { get; set; } = string.Empty;

    [MaxLength(150)]
    public string NguoiCapNhatTen { get; set; } = string.Empty;

    public DateTime CapNhatLuc { get; set; } = DateTime.Now;

    // Phân bổ 4 tuần do Quản lý chia từ Quỹ Tháng
    public decimal? Week1Kg { get; set; }
    public decimal? Week2Kg { get; set; }
    public decimal? Week3Kg { get; set; }
    public decimal? Week4Kg { get; set; }
    public int? WeekBaselineStock { get; set; }

    [MaxLength(450)]
    public string? NguoiPhanChiaId { get; set; }

    [MaxLength(150)]
    public string? NguoiPhanChiaTen { get; set; }

    public DateTime? PhanChiaLuc { get; set; }

    /// <summary>
    /// Concurrency token (RowVersion) chống ghi đè khi nhiều người cùng lưu đồng thời.
    /// </summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }

    public LoNuoi? LoNuoi { get; set; }

    public decimal TotalWeeklyAllocated => (Week1Kg ?? 0m) + (Week2Kg ?? 0m) + (Week3Kg ?? 0m) + (Week4Kg ?? 0m);
}
