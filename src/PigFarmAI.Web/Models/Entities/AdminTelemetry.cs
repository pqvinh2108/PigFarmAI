using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace PigFarmAI.Web.Models.Entities;

[Table("NhatKyDangNhaps")]
[Index(nameof(OccurredUtc), nameof(Id))]
[Index(nameof(UserId), nameof(Succeeded), nameof(OccurredUtc))]
public sealed class LoginAuditEvent
{
    public long Id { get; set; }
    [MaxLength(450)] public string? UserId { get; set; }
    public DateTime OccurredUtc { get; set; }
    public bool Succeeded { get; set; }
    [MaxLength(24)] public string Result { get; set; } = "";
    [MaxLength(32)] public string Device { get; set; } = "";
    [MaxLength(32)] public string Browser { get; set; } = "";
    [MaxLength(32)] public string OperatingSystem { get; set; } = "";
}

[Table("NhatKySuDungAIs")]
[Index(nameof(OccurredUtc), nameof(Id))]
[Index(nameof(UserId), nameof(OccurredUtc))]
public sealed class AiUsageEvent
{
    public long Id { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = "";
    public DateTime OccurredUtc { get; set; }
    public int StatusCode { get; set; }
    [MaxLength(128)] public string? Model { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int? TotalTokens { get; set; }
}
