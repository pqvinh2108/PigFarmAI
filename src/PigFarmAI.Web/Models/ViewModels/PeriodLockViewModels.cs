using PigFarmAI.Web.Models.Entities;
namespace PigFarmAI.Web.Models.ViewModels;
public sealed record PeriodLockBatch(long LoId, string MaLo);
public sealed record PeriodLockViewModel(IReadOnlyList<PeriodLockBatch> Batches, IReadOnlyList<KyKhoa> Locks,
    bool IsOwner, long? LoId, int Page, int TotalPages);
