namespace PigFarmAI.Web.Models.ViewModels;

public sealed class LichSuPhieuFilter
{
    public string? TicketType { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public int PageNumber { get; set; } = 1;
}

public sealed record LichSuPhieuItem(long PhieuId, string MaPhieu, string MaLo, string LoaiPhieu,
    string NguoiDuyet, DateTime DuyetLuc, string TrangThai);

public sealed record LichSuPhieuViewModel(IReadOnlyList<LichSuPhieuItem> Items, IReadOnlyList<PeriodLockBatch> Batches,
    long? LoId, LichSuPhieuFilter Filter, int Page, int PageCount, int Total);
