using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

internal static class FarmCapacity
{
    public static Task LockAsync(ApplicationDbContext db, CancellationToken ct = default) =>
        db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = N'PigFarmAI.FarmCapacity',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50001, N'Không thể khóa sức chứa toàn trại. Vui lòng thử lại.', 1;
            """, ct);

    public static async Task<int> GetLimitAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        var limit = await db.CauHinhHeThongs.AsNoTracking()
            .Where(config => config.Id == CauHinhHeThong.SingletonId)
            .Select(config => (int?)config.SucChuaTongTrai)
            .SingleOrDefaultAsync(ct);
        return limit is > 0 ? limit.Value : FarmCapacityConstants.DefaultTotalFarmCapacity;
    }
}
