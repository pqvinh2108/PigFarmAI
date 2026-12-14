using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;

namespace PigFarmAI.Web.Controllers;

public partial class PhieuNghiepVuController
{
    // GET: PhieuNghiepVu/QuickFeed
    public async Task<IActionResult> QuickFeed()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);
        if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid();

        var vm = await BuildQuickFeedViewModelAsync(isChuTrai, isQuanLy);
        return View(vm);
    }

    // POST: PhieuNghiepVu/QuickFeed
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickFeed(List<QuickFeedBatchRowViewModel>? items)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);
        if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid();

        var selected = (items ?? [])
            .Where(x => x.Chon && x.LoId > 0 && x.SoKgNhap > 0)
            .GroupBy(x => x.LoId)
            .Select(g => g.First())
            .ToList();

        if (selected.Count == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một lô ổn định và nhập số kg cám hợp lệ (> 0).";
            return RedirectToAction(nameof(QuickFeed));
        }

        // Tải lại trạng thái thực tế từ DB để xác thực điều kiện ổn định (không có biến động)
        var currentState = await BuildQuickFeedViewModelAsync(isChuTrai, isQuanLy);
        var stateByLo = currentState.Items.ToDictionary(x => x.LoId);

        int createdCount = 0;
        int skippedCount = 0;
        var now = DateTime.Now;
        int weekNum = Math.Clamp((now.Day - 1) / 7 + 1, 1, 4);

        foreach (var row in selected)
        {
            if (!stateByLo.TryGetValue(row.LoId, out var live) || !live.DuDieuKien)
            {
                skippedCount++;
                continue;
            }

            if (!await _authService.CanManageLoAsync(User, row.LoId))
            {
                skippedCount++;
                continue;
            }

            decimal maxKg = isChuTrai ? 1000000m : (isQuanLy ? 250000m : 10000m);
            decimal kg = Math.Round(row.SoKgNhap, 1);
            if (kg <= 0 || kg > maxKg)
            {
                skippedCount++;
                continue;
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", row.LoId);

                var maPhieu = $"CS-Q{row.LoId}-{now:yyyyMMddHHmmss}-{createdCount + 1}";
                var kgText = kg.ToString("0.#", CultureInfo.InvariantCulture);

                if (isChuTrai)
                {
                    var phieu = new PhieuNghiepVu
                    {
                        MaPhieu = maPhieu,
                        LoId = row.LoId,
                        NguoiLapId = user.Id,
                        LoaiPhieu = LoaiPhieuConstants.ChamSoc,
                        TaoLuc = now,
                        TrangThai = TrangThaiPhieuConstants.ChinhThuc,
                        NguoiXacNhanId = user.Id,
                        XacNhanLuc = now,
                        GhiChu = $"Phân cám nhanh · Hạn mức cám tháng {now:MM/yyyy}: {kgText} kg",
                        RequestKey = Guid.NewGuid()
                    };
                    _context.PhieuNghiepVus.Add(phieu);
                    await _context.SaveChangesAsync();

                    await _feedQuotaService.SetMonthlyQuotaAsync(
                        row.LoId, now.Year, now.Month, kg, user.Id, user.HoTen ?? user.UserName ?? "");

                    await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.PheDuyet,
                        $"Phân cám nhanh tháng {now:MM/yyyy} ({kgText} kg) và xác nhận chính thức phiếu {phieu.MaPhieu}.");
                    await _context.SaveChangesAsync();
                }
                else if (isQuanLy)
                {
                    var phieu = new PhieuNghiepVu
                    {
                        MaPhieu = maPhieu,
                        LoId = row.LoId,
                        NguoiLapId = user.Id,
                        LoaiPhieu = LoaiPhieuConstants.ChamSoc,
                        TaoLuc = now,
                        TrangThai = TrangThaiPhieuConstants.ChoXacNhan,
                        GhiChu = $"Phân cám nhanh · Cám theo tuần (Tuần {weekNum} - {now:MM/yyyy}): {kgText} kg",
                        RequestKey = Guid.NewGuid()
                    };
                    _context.PhieuNghiepVus.Add(phieu);
                    await _context.SaveChangesAsync();

                    await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.TaoMoi,
                        $"Cấp cám nhanh Tuần {weekNum}/{now:MM/yyyy} ({kgText} kg) qua phiếu {phieu.MaPhieu} và gửi Chủ trại phê duyệt.");
                    await _context.SaveChangesAsync();
                }
                else
                {
                    var phieu = new PhieuNghiepVu
                    {
                        MaPhieu = maPhieu,
                        LoId = row.LoId,
                        NguoiLapId = user.Id,
                        LoaiPhieu = LoaiPhieuConstants.ChamSoc,
                        TaoLuc = now,
                        TrangThai = TrangThaiPhieuConstants.ChoXacNhan,
                        GhiChu = $"Cấp cám nhanh theo ngày: {kgText} kg",
                        RequestKey = Guid.NewGuid()
                    };
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        LoaiGhiNhan = LoaiGhiNhanConstants.Cam,
                        PhatSinhLuc = now,
                        SoKg = kg,
                        NoiDung = $"Cấp cám nhanh theo ngày ({kgText} kg)"
                    });
                    _context.PhieuNghiepVus.Add(phieu);
                    await _context.SaveChangesAsync();

                    await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.TaoMoi,
                        $"Cấp cám nhanh theo ngày ({kgText} kg) qua phiếu {phieu.MaPhieu} và gửi Quản lý phê duyệt.");
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                createdCount++;

                var qfActor = user.HoTen ?? user.UserName ?? "Nhân sự";
                if (isChuTrai)
                {
                    await NotifyBatchStakeholdersAsync(
                        row.LoId, user.Id, "QUOTA_UPDATED",
                        "Chủ trại đã phân cám tháng nhanh",
                        $"{qfActor} vừa xác nhận quỹ cám tháng ({kgText} kg) cho lô {live.MaLo}.",
                        Url.Action("Index", "KeHoachCam", new { loId = row.LoId }),
                        notifyAssignedManagers: true, notifyAssignedStaff: true);
                }
                else if (isQuanLy)
                {
                    await NotifyBatchStakeholdersAsync(
                        row.LoId, user.Id, "SUBMITTED",
                        "Phiếu cấp cám tuần chờ duyệt",
                        $"{qfActor} vừa gửi cấp cám Tuần {weekNum} ({kgText} kg) cho lô {live.MaLo}.",
                        Url.Action(nameof(PendingApproval)),
                        notifyOwners: true);
                }
                else
                {
                    await NotifyBatchStakeholdersAsync(
                        row.LoId, user.Id, "SUBMITTED",
                        "Phiếu cấp cám ngày chờ duyệt",
                        $"{qfActor} vừa gửi phiếu cấp cám hôm nay ({kgText} kg) cho lô {live.MaLo}.",
                        Url.Action(nameof(PendingApproval)),
                        notifyOwners: false, notifyAssignedManagers: true);
                }
            }
            catch
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                skippedCount++;
            }
        }

        if (createdCount > 0)
        {
            var actionLabel = isChuTrai
                ? $"Đã phân cám tháng nhanh và xác nhận chính thức cho {createdCount} lô."
                : isQuanLy
                    ? $"Đã tạo {createdCount} phiếu cấp cám tuần nhanh và gửi Chủ trại phê duyệt."
                    : $"Đã tạo {createdCount} phiếu cấp cám ngày nhanh và gửi Quản lý phê duyệt.";
            TempData["SuccessMessage"] = actionLabel + (skippedCount > 0 ? $" (Bỏ qua {skippedCount} lô có biến động hoặc không đủ điều kiện)." : "");
        }
        else
        {
            TempData["ErrorMessage"] = $"Không có lô nào được xử lý (đã bỏ qua {skippedCount} lô có biến động hoặc chưa đủ điều kiện).";
        }

        return RedirectToAction(nameof(QuickFeed));
    }

    private async Task<QuickFeedViewModel> BuildQuickFeedViewModelAsync(bool isChuTrai, bool isQuanLy)
    {
        var today = DateTime.Today;
        var todayStart = today;
        var tomorrowStart = todayStart.AddDays(1);
        var cutoff48h = DateTime.Now.AddHours(-48);
        int currentWeekNum = Math.Clamp((today.Day - 1) / 7 + 1, 1, 4);

        IQueryable<LoNuoi> loQuery = _context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => l.DangHoatDong);

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetActiveManagedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var batches = await loQuery.OrderBy(l => l.MaLo).ToListAsync();
        var batchIds = batches.Select(b => b.LoId).ToList();

        var stocks = await _soPhatSinhService.GetCurrentStocksAsync(batchIds);
        var monthQuotas = await _feedQuotaService.GetAllQuotasForMonthAsync(today.Year, today.Month);

        var openingDates = batchIds.Count == 0
            ? new Dictionary<long, DateTime>()
            : await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(d => d.PhieuNghiepVu != null && batchIds.Contains(d.PhieuNghiepVu.LoId)
                    && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                    && d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
                .GroupBy(d => d.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, At = g.Min(d => d.PhatSinhLuc) })
                .ToDictionaryAsync(x => x.LoId, x => x.At);

        var approvedDeadByLo = batchIds.Count == 0
            ? new Dictionary<long, int>()
            : await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(d => d.PhieuNghiepVu != null && batchIds.Contains(d.PhieuNghiepVu.LoId)
                    && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                    && d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && (d.SoCon ?? 0) > 0)
                .GroupBy(d => d.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, Dead = g.Sum(x => x.SoCon ?? 0) })
                .ToDictionaryAsync(x => x.LoId, x => x.Dead);

        var pendingDeadByLo = batchIds.Count == 0
            ? new Dictionary<long, int>()
            : await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(d => d.PhieuNghiepVu != null && batchIds.Contains(d.PhieuNghiepVu.LoId)
                    && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChoXacNhan
                    && d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && (d.SoCon ?? 0) > 0)
                .GroupBy(d => d.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, Dead = g.Sum(x => x.SoCon ?? 0) })
                .ToDictionaryAsync(x => x.LoId, x => x.Dead);

        var recentObsByLo = batchIds.Count == 0
            ? new Dictionary<long, List<string>>()
            : (await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat
                    && c.PhieuNghiepVu != null && batchIds.Contains(c.PhieuNghiepVu.LoId)
                    && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                    && c.PhatSinhLuc >= cutoff48h)
                .Select(c => new { LoId = c.PhieuNghiepVu!.LoId, NoiDung = c.NoiDung ?? "" })
                .ToListAsync())
                .GroupBy(x => x.LoId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.NoiDung).ToList());

        var fedTodayByLo = batchIds.Count == 0
            ? new Dictionary<long, decimal>()
            : await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                    && c.PhieuNghiepVu != null && batchIds.Contains(c.PhieuNghiepVu.LoId)
                    && (c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc || c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
                    && c.PhatSinhLuc >= todayStart && c.PhatSinhLuc < tomorrowStart)
                .GroupBy(c => c.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, TotalKg = g.Sum(x => x.SoKg ?? 0m) })
                .ToDictionaryAsync(x => x.LoId, x => x.TotalKg);

        var vm = new QuickFeedViewModel
        {
            RoleMode = isChuTrai ? "CHUTRAI" : (isQuanLy ? "QUANLY" : "NHANVIEN"),
            TuanHienTai = currentWeekNum,
            ThangHienTai = today.ToString("MM/yyyy")
        };

        foreach (var batch in batches)
        {
            int stock = stocks.TryGetValue(batch.LoId, out var st) ? st : 0;
            int ageDays = openingDates.TryGetValue(batch.LoId, out var openedAt)
                ? _metricService.CalculateAgeInDays(openedAt, today)
                : 0;
            decimal curveDailyKg = _metricService.CalculateSuggestedDailyFeedKg(stock, ageDays);
            monthQuotas.TryGetValue(batch.LoId, out var mq);
            var (dailyCmdKg, _, weekNum, _) = _feedQuotaService.ComputeDailyCommand(mq, today, stock, curveDailyKg);

            decimal? currentWeekKg = weekNum switch
            {
                1 => mq?.Week1Kg,
                2 => mq?.Week2Kg,
                3 => mq?.Week3Kg,
                _ => mq?.Week4Kg
            };

            int approvedDead = approvedDeadByLo.TryGetValue(batch.LoId, out var ad) ? ad : 0;
            int pendingDead = pendingDeadByLo.TryGetValue(batch.LoId, out var pd) ? pd : 0;
            bool hasSickObs = recentObsByLo.TryGetValue(batch.LoId, out var obs)
                && obs.Any(o => o.Contains("bỏ ăn", StringComparison.OrdinalIgnoreCase)
                             || o.Contains("sốt", StringComparison.OrdinalIgnoreCase)
                             || o.Contains("tiêu chảy", StringComparison.OrdinalIgnoreCase));

            var variationReasons = new List<string>();
            if (approvedDead > 0) variationReasons.Add($"Đã duyệt {approvedDead} con chết");
            if (pendingDead > 0) variationReasons.Add($"Có {pendingDead} con chết chờ duyệt");
            if (hasSickObs) variationReasons.Add("Có dấu hiệu bệnh (48h)");
            bool coBienDong = variationReasons.Count > 0;

            decimal fedToday = fedTodayByLo.TryGetValue(batch.LoId, out var ft) ? ft : 0m;
            decimal suggestedKg = isChuTrai
                ? Math.Min(1000000m, Math.Round(curveDailyKg * DateTime.DaysInMonth(today.Year, today.Month), 1))
                : isQuanLy
                    ? Math.Min(250000m, Math.Round(curveDailyKg * 7m, 1))
                    : Math.Max(0m, Math.Round(dailyCmdKg - fedToday, 1));

            bool duDieuKien = true;
            string? blockReason = null;
            bool defaultChecked = false;

            if (stock <= 0)
            {
                duDieuKien = false;
                blockReason = "Chưa mở đàn / tồn đàn = 0";
            }
            else if (coBienDong)
            {
                duDieuKien = false;
                blockReason = "Có biến động — vui lòng lập Phiếu chăm sóc riêng";
            }
            else if (isChuTrai)
            {
                defaultChecked = !(mq?.QuotaKg > 0);
            }
            else if (isQuanLy)
            {
                if (!(mq?.QuotaKg > 0))
                {
                    duDieuKien = false;
                    blockReason = "Chờ Chủ trại duyệt quỹ cám tháng";
                }
                else
                {
                    defaultChecked = !(currentWeekKg > 0);
                }
            }
            else
            {
                if (fedToday > 0)
                {
                    duDieuKien = false;
                    blockReason = $"Đã cấp {fedToday:N1} kg hôm nay";
                }
                else if (suggestedKg <= 0)
                {
                    duDieuKien = false;
                    blockReason = "Chưa có định mức đề xuất";
                }
                else
                {
                    defaultChecked = true;
                }
            }

            vm.Items.Add(new QuickFeedBatchRowViewModel
            {
                LoId = batch.LoId,
                MaLo = batch.MaLo,
                TenChuong = batch.TenCacChuong,
                SoConHienTai = stock,
                SoNgayNuoi = ageDays,
                CoBienDong = coBienDong,
                LyDoBienDong = coBienDong ? string.Join(" · ", variationReasons) : null,
                HanMucCamThangKg = mq?.QuotaKg > 0 ? mq.QuotaKg : null,
                TuanHienTai = weekNum,
                QuyCamTuanHienTaiKg = currentWeekKg > 0 ? currentWeekKg : null,
                DaCapHomNayKg = fedToday,
                DeXuatKg = suggestedKg,
                DuDieuKien = duDieuKien,
                LyDoKhongDuDieuKien = blockReason,
                Chon = duDieuKien && defaultChecked,
                SoKgNhap = suggestedKg
            });
        }

        return vm;
    }
}
