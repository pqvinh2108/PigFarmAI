using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Models.ViewModels;

public record BatchChange(long LoId, DateTime At, bool Reopened);
public record BatchPeriod(LoNuoi Batch, DateTime Start, DateTime End);

public record ClosureRow(LoNuoi Batch, DateTime Day, NhatKyNgay? Journal, bool Locked)
{
    public string Status => Journal?.ChotLuc is DateTime closed
        ? closed.Date > Day ? "late" : "closed"
        : Journal == null ? "missing" : "open";
}

public record ClosureHistory(List<LoNuoi> Batches, List<ClosureRow> Rows,
    long? LoId, long? BarnId, DateTime? From, DateTime? To, string State,
    int Page, int Pages, int Total, int Overdue, bool CanClose, bool Owner, bool ActiveOnly)
{
    public const int PageSize = 30;

    // End and reopening dates both count. A same-day reopening must not duplicate a day.
    public static IEnumerable<BatchPeriod> Periods(LoNuoi batch, IEnumerable<BatchChange> changes, DateTime today)
    {
        var start = batch.NgayTao.Date;
        DateTime? end = null;
        foreach (var change in changes.OrderBy(c => c.At))
        {
            if (change.At.Date < start || change.At.Date > today) continue;
            if (!change.Reopened) end ??= change.At.Date;
            else if (end.HasValue)
            {
                if (change.At.Date > end.Value)
                {
                    yield return new(batch, start, end.Value);
                    start = change.At.Date;
                }
                end = null;
            }
        }
        if (start <= today && (end.HasValue || batch.DangHoatDong))
            yield return new(batch, start, end ?? today);
    }

    public static bool Matches(string state, ClosureRow row, DateTime today) => state switch
    {
        "overdue" => row.Day < today && row.Journal?.ChotLuc == null,
        "open" => row.Journal?.ChotLuc == null,
        "" => true,
        _ => state == row.Status
    };
}
