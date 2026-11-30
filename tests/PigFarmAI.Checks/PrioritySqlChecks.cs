using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;

static class PrioritySqlChecks
{
    public static async Task RunAsync(IServiceProvider provider, ClaimsPrincipal owner, ClaimsPrincipal manager, ClaimsPrincipal staff, long metricLoId)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var auth = sp.GetRequiredService<ILivestockAuthorizationService>();
        var ledger = sp.GetRequiredService<ISoPhatSinhService>();
        var periods = new PeriodLockService(db, auth, ledger);
        var month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
        var lo = new LoNuoi { MaLo = "PERIOD-CHECK", Chuongs = [new() { MaChuong = "PERIOD-BARN", TenChuong = "Period test", SucChua = 200 }] };
        db.LoNuois.Add(lo);
        await db.SaveChangesAsync();
        PhieuNghiepVu Ticket(string code, string kind, string state, params ChiTietGhiNhan[] rows) => new()
        { LoId = lo.LoId, MaPhieu = code, LoaiPhieu = kind, TrangThai = state, NguoiLapId = "owner", ChiTietGhiNhans = rows };
        var opening = Ticket("PERIOD-OPEN", "MO_LO", "CHINH_THUC", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "MO_DAN", SoCon = 100, SoKg = 2000, PhatSinhLuc = month.AddDays(1) });
        var care = Ticket("PERIOD-CARE", "CHAM_SOC", "CHINH_THUC",
            new() { STT = 1, LoaiGhiNhan = "CHET", SoCon = 10, PhatSinhLuc = month.AddDays(2) },
            new() { STT = 2, LoaiGhiNhan = "CAM", SoKg = 1000, PhatSinhLuc = month.AddDays(2) });
        var sale = Ticket("PERIOD-SALE", "XUAT_BAN", "CHINH_THUC", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "XUAT_DAN", SoCon = 80, SoKg = 8000, PhatSinhLuc = month.AddDays(3) });
        db.PhieuNghiepVus.AddRange(opening, care, sale);
        await db.SaveChangesAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            foreach (var p in new[] { opening, care, sale }) Check((await ledger.PostApprovedPhieuAsync(p.PhieuId, "owner")).Success, "seed historical ledger");
            await tx.CommitAsync();
        }
        var initialEntries = await db.SoPhatSinhs.CountAsync(s => s.PhieuCanCu!.LoId == lo.LoId);
        // A reduction in opening that makes a later sale impossible must roll back the whole request.
        await using (var candidate = provider.CreateAsyncScope())
        {
            var child = candidate.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await using var tx = await child.Database.BeginTransactionAsync();
            var invalid = Ticket("PERIOD-NEGATIVE", "DIEU_CHINH", "CHINH_THUC", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "MO_DAN", SoCon = 50, SoKg = 1000, PhatSinhLuc = month.AddDays(1) });
            invalid.PhieuGocId = opening.PhieuId;
            child.PhieuNghiepVus.Add(invalid);
            await child.SaveChangesAsync();
            var result = await candidate.ServiceProvider.GetRequiredService<ISoPhatSinhService>().PostDieuChinhPhieuAsync(invalid.PhieuId, "owner");
            Check(!result.Success, "negative historical stock rejected");
            await tx.RollbackAsync();
        }
        Check(!await db.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == "PERIOD-NEGATIVE"), "failed adjustment header rolled back");
        Check(await db.SoPhatSinhs.CountAsync(s => s.PhieuCanCu!.LoId == lo.LoId) == initialEntries, "failed adjustment ledger rolled back");
        Check(await ledger.GetCurrentStockAsync(lo.LoId) == 10, "failed adjustment leaves stock unchanged");

        var journal = new NhatKyNgay { LoId = lo.LoId, Ngay = month.AddDays(2), ChotLuc = DateTime.Now, NguoiChotId = "owner", DaKiemTraCam = true };
        db.NhatKyNgays.Add(journal);
        await db.SaveChangesAsync();
        var correction = Ticket("PERIOD-FIX", "DIEU_CHINH", "CHINH_THUC",
            new() { STT = 1, LoaiGhiNhan = "CHET", SoCon = 2, PhatSinhLuc = month.AddDays(2) },
            new() { STT = 2, LoaiGhiNhan = "CAM", SoKg = 100, PhatSinhLuc = month.AddDays(2) });
        correction.PhieuGocId = care.PhieuId;
        db.PhieuNghiepVus.Add(correction);
        await db.SaveChangesAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Check(!(await ledger.PostDieuChinhPhieuAsync(correction.PhieuId, "owner")).Success, "closed day rejects correction");
            await tx.RollbackAsync();
        }
        journal.ChotLuc = null; journal.NguoiChotId = null;
        await db.SaveChangesAsync();
        var beforeRecording = DateTime.Now.AddSeconds(-1);
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Check((await ledger.PostDieuChinhPhieuAsync(correction.PhieuId, "owner")).Success, "opened day permits correction");
            await tx.CommitAsync();
        }
        var reversal = await db.SoPhatSinhs.OfType<ButToanDao>().SingleAsync(s => s.PhieuCanCuId == correction.PhieuId);
        Check(reversal.GhiSoLuc >= beforeRecording && reversal.PhatSinhLuc == month.AddDays(2), "recorded time differs from historical effective time");
        Check(TicketSemantics.EffectiveKind(correction) == "CHAM_SOC", "replacement retains original business meaning");
        var chained = Ticket("PERIOD-FIX-AGAIN", "DIEU_CHINH", "CHINH_THUC",
            new() { STT = 1, LoaiGhiNhan = "CHET", SoCon = 1, PhatSinhLuc = month.AddDays(2) },
            new() { STT = 2, LoaiGhiNhan = "CAM", SoKg = 0, PhatSinhLuc = month.AddDays(2) });
        chained.PhieuGocId = correction.PhieuId;
        db.PhieuNghiepVus.Add(chained);
        await db.SaveChangesAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Check((await ledger.PostDieuChinhPhieuAsync(chained.PhieuId, "owner")).Success, "chained correction posts");
            await tx.CommitAsync();
        }
        Check(await ledger.GetCurrentStockAsync(lo.LoId) == 19, "chained correction stock is correct");
        var normalizedLink = await db.PhieuNghiepVus.AsNoTracking().SingleAsync(p => p.PhieuId == chained.PhieuId);
        Check(normalizedLink.LoGocId is null && normalizedLink.LoId == lo.LoId &&
            normalizedLink.PhieuGocId == correction.PhieuId, "chained correction derives its lot from the root ticket");
        Check(!journal.DaKiemTraCam, "zero feed correction revokes old completed-feed evidence");
        journal.ChotLuc = DateTime.Now; journal.NguoiChotId = "owner";
        await db.SaveChangesAsync();
        try { await periods.SetLockedAsync(manager, lo.LoId, month, true, "Not allowed", default); throw new Exception("FAIL: manager locked month"); }
        catch (UnauthorizedAccessException) { }
        var pending = Ticket("PERIOD-PENDING", "CHAM_SOC", "CHO_XAC_NHAN", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAM", SoKg = 1, PhatSinhLuc = month.AddDays(4) });
        db.PhieuNghiepVus.Add(pending); await db.SaveChangesAsync();
        await RejectAsync(() => periods.SetLockedAsync(owner, lo.LoId, month, true, "Pending test", default), "pending ticket prevents month close");
        pending.TrangThai = "HUY"; await db.SaveChangesAsync();
        journal.ChotLuc = null; await db.SaveChangesAsync();
        await RejectAsync(() => periods.SetLockedAsync(owner, lo.LoId, month, true, "Journal test", default), "open journal prevents month close");
        journal.ChotLuc = DateTime.Now; await db.SaveChangesAsync();
        await periods.SetLockedAsync(owner, lo.LoId, month, true, "Reconciled", default);
        await periods.SetLockedAsync(owner, lo.LoId, month, true, "Idempotent", default);
        Check(await db.KyKhoas.CountAsync(k => k.LoId == lo.LoId && k.Thang == month) == 1, "month lock is idempotent");

        async Task Blocked(Func<ApplicationDbContext, Task> mutate, string message)
        {
            await using var attempt = provider.CreateAsyncScope();
            var child = attempt.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await RejectAsync(async () => { await mutate(child); await child.SaveChangesAsync(); }, message);
        }
        await Blocked(child => { child.PhieuNghiepVus.Add(Ticket("PERIOD-LOCKED-CAM", "CHAM_SOC", "CHINH_THUC", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAM", SoKg = 1, PhatSinhLuc = month.AddDays(5) })); return Task.CompletedTask; }, "locked month blocks feed-only ticket");
        await Blocked(child => { child.KeHoachCams.Add(new KeHoachCam { LoId = lo.LoId, Thang = month, QuotaKg = 5000, TenKhiCapNhat = "owner" }); return Task.CompletedTask; }, "locked month blocks feed quota entry");
        await Blocked(async child => { var p = await child.PhieuNghiepVus.FindAsync(opening.PhieuId); p!.GhiChu = "Edit"; }, "locked month blocks header edit");
        await Blocked(async child => { var d = await child.ChiTietGhiNhans.SingleAsync(d => d.PhieuId == opening.PhieuId); d.PhatSinhLuc = DateTime.Now; }, "moving a row out of locked month is blocked");
        await Blocked(async child => { var d = await child.ChiTietGhiNhans.SingleAsync(d => d.PhieuId == opening.PhieuId); child.Remove(d); }, "locked month blocks detail deletion");
        await Blocked(async child => { var n = await child.NhatKyNgays.FindAsync(journal.NhatKyId); n!.ChotLuc = null; }, "locked month blocks reopening day");
        await periods.SetLockedAsync(owner, lo.LoId, month, false, "Correcting approved source", default);
        await using (var unlocked = provider.CreateAsyncScope())
        {
            var child = unlocked.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            child.PhieuNghiepVus.Add(Ticket("PERIOD-UNLOCKED-CAM", "CHAM_SOC", "CHINH_THUC", new ChiTietGhiNhan { STT = 1, LoaiGhiNhan = "CAM", SoKg = 1, PhatSinhLuc = month.AddDays(5) }));
            await child.SaveChangesAsync();
        }
        Check(await db.LichSuXuLys.CountAsync(a => a.HanhDong == "KHOA_KY" || a.HanhDong == "MO_KY") == 2, "lock and unlock both audited");

        // FeedQuotaService in SQL: Persistence, validation, and optimistic concurrency
        await using (var feedScope = provider.CreateAsyncScope())
        {
            var fDb = feedScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var quotaSvc = new FeedQuotaService(fDb);
            var targetYear = month.Year;
            var targetMonthNum = month.Month;
            await quotaSvc.SetMonthlyQuotaAsync(lo.LoId, targetYear, targetMonthNum, 5000m, "owner", "Owner at update");
            var savedQuota = await quotaSvc.GetMonthlyQuotaAsync(lo.LoId, targetYear, targetMonthNum);
            Check(savedQuota != null && savedQuota.QuotaKg == 5000m, "Feed quota persisted in SQL");

            var exceedResult = await quotaSvc.SetWeeklyAllocationsAsync(lo.LoId, targetYear, targetMonthNum,
                1500m, 1500m, 1500m, 1500m, 100, "manager", "Manager at allocation");
            Check(!exceedResult.Success && exceedResult.ErrorMessage!.Contains("vượt quá Quỹ tháng"), "Exceeding monthly quota rejected");

            var validResult = await quotaSvc.SetWeeklyAllocationsAsync(lo.LoId, targetYear, targetMonthNum,
                1200m, 1200m, 1200m, 1400m, 100, "manager", "Manager at allocation");
            Check(validResult.Success, "Valid weekly allocation accepted");
            var allocatedQuota = await quotaSvc.GetMonthlyQuotaAsync(lo.LoId, targetYear, targetMonthNum);
            Check(allocatedQuota!.TotalWeeklyAllocated == 5000m, "Total weekly allocated matches 5000m");
            bool reductionBlocked = false;
            try
            {
                await quotaSvc.SetMonthlyQuotaAsync(lo.LoId, targetYear, targetMonthNum, 4999m, "owner", "Owner at update");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Đã phân bổ"))
            {
                reductionBlocked = true;
            }
            Check(reductionBlocked, "Monthly quota cannot be reduced below weekly allocations");

            await using (var concurrentScope = provider.CreateAsyncScope())
            {
                var cDb = concurrentScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var cSvc = new FeedQuotaService(cDb);
                var userBResult = await cSvc.SetWeeklyAllocationsAsync(lo.LoId, targetYear, targetMonthNum,
                    1000m, 1000m, 1000m, 2000m, 100, "manager", "Manager after rename");
                Check(userBResult.Success, "User B update succeeds");

                var stale = await quotaSvc.SetWeeklyAllocationsAsync(lo.LoId, targetYear, targetMonthNum,
                    800m, 1200m, 1200m, 1400m, 100, "manager", "Stale manager");
                Check(!stale.Success, "Optimistic concurrency blocks stale overwrite via RowVersion");
                var current = await cSvc.GetMonthlyQuotaAsync(lo.LoId, targetYear, targetMonthNum);
                Check(current?.Week1Kg == 1000m && current.Week4Kg == 2000m &&
                    current.UpdatedBy == "Owner at update" && current.DividedBy == "Manager after rename",
                    "Weekly allocations and names at the time of the action persist");
            }
        }

        await CountAndMetricSqlChecks.RunAsync(provider, owner, manager, staff, lo.LoId, month.AddDays(4), metricLoId);
        Console.WriteLine("PASS: SQL correction rollback/chaining/closed day/effective time and monthly locks across headers, rows, feed and journals");
    }
    private static void Check(bool ok, string message) { if (!ok) throw new Exception("FAIL priority SQL: " + message); }
    private static async Task RejectAsync(Func<Task> action, string message)
    {
        try { await action(); } catch (InvalidOperationException) { return; }
        throw new Exception("FAIL expected rejection: " + message);
    }
}
