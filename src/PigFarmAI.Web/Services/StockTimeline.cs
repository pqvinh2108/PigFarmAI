namespace PigFarmAI.Web.Services;

public readonly record struct StockMovement(DateTime At, int Delta);

public static class StockTimeline
{
    // Movements at the same instant form one effective balance.
    public static bool IsNonNegative(IEnumerable<StockMovement> movements)
    {
        long balance = 0;
        foreach (var instant in movements.GroupBy(m => m.At).OrderBy(g => g.Key))
        {
            balance += instant.Sum(m => (long)m.Delta);
            if (balance < 0) return false;
        }
        return true;
    }
}