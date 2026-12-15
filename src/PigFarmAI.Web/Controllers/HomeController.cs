using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class HomeController(ApplicationDbContext context, ILivestockAuthorizationService authorization,
    ILivestockMetricService metricService,
    IFeedQuotaService feedQuotaService,
    UserManager<ApplicationUser> userManager,
    ILogger<HomeController> logger) : Controller
{
    public async Task<IActionResult> Index([FromServices] ISoPhatSinhService ledger)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return RedirectToAction("Users", "Admin");

        var isChuTrai = User.IsInRole(AppRoles.ChuTrai);
        var isQuanLy = User.IsInRole(AppRoles.QuanLy);
        var isNhanVien = User.IsInRole(AppRoles.NhanVien);

        if (!isChuTrai && !isQuanLy && !isNhanVien)
        {
            return View("PendingRole");
        }

        var model = new DashboardViewModel
        {
            TyLeSongTrungBinh = 0,
            IsChuTrai = isChuTrai,
            IsQuanLy = isQuanLy,
            IsNhanVien = isNhanVien
        };

        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var permitted = await authorization.GetPermittedLoIdsAsync(User);
            if (isQuanLy && !isChuTrai)
            {
                var shiftTime = DateTime.Now;
                permitted = await context.PhanCongs.AsNoTracking()
                    .Where(p => permitted.Contains(p.LoId) && p.NguoiDungId == userId &&
                        p.TuLuc <= shiftTime && (p.DenLuc == null || p.DenLuc > shiftTime))
                    .Select(p => p.LoId).Distinct().ToListAsync();
            }
            var barns = context.Chuongs.AsQueryable();
            if (!isChuTrai)
                barns = barns.Where(c => c.LoNuois.Any(l => permitted.Contains(l.LoId)));

            model.TongSoChuong = await barns.CountAsync();
            model.TongSucChua = await barns.Where(c => c.DangHoatDong).SumAsync(c => (int?)c.SucChua) ?? 0;
            var savedFarmCap = await context.CauHinhHeThongs.AsNoTracking()
                .Where(s => s.Id == CauHinhHeThong.SingletonId)
                .Select(s => (int?)s.SucChuaTongTrai)
                .SingleOrDefaultAsync();
            model.SucChuaTongTraiMacDinh = savedFarmCap is > 0 ? savedFarmCap.Value : FarmCapacityConstants.DefaultTotalFarmCapacity;

            var batches = await context.LoNuois.AsNoTracking()
                .Include(l => l.Chuongs)
                .Include(l => l.PhanCongs).ThenInclude(p => p.NguoiDung)
                .Where(l => l.DangHoatDong && permitted.Contains(l.LoId))
                .ToListAsync();

            model.SoLoDangNuoi = batches.Count;
            model.ChuongDangDung = batches.SelectMany(l => l.Chuongs.Select(c => c.ChuongId)).Distinct().Count();

            // Phiếu chờ duyệt & phiếu trả lại (phân tách đúng thẩm quyền Chủ trại vs Quản lý)
            var pendingTicketsQuery = context.PhieuNghiepVus.AsNoTracking()
                .Where(p => permitted.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

            string? latestPendingMaPhieu = null;
            string? latestPendingMaLo = null;
            string? latestPendingNguoiLap = null;

            if (isChuTrai)
            {
                var staffFeedApprovalIds = TicketSemantics.StaffFeedApprovalIds(context);
                var pendingTickets = await pendingTicketsQuery
                    .Where(p => !staffFeedApprovalIds.Contains(p.PhieuId))
                    .OrderByDescending(p => p.TaoLuc)
                    .ThenByDescending(p => p.PhieuId)
                    .Select(p => new PendingShiftTicketViewModel
                    {
                        PhieuId = p.PhieuId,
                        MaPhieu = p.MaPhieu,
                        LoaiPhieu = p.LoaiPhieu,
                        CoHaoHutChamSoc = p.LoaiPhieu == LoaiPhieuConstants.ChamSoc &&
                            p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && d.SoCon > 0),
                        MaLo = p.LoNuoi != null ? p.LoNuoi.MaLo : string.Empty,
                        NguoiLap = p.NguoiLap != null ? (!string.IsNullOrEmpty(p.NguoiLap.HoTen) ? p.NguoiLap.HoTen : (p.NguoiLap.UserName ?? "Nhân viên")) : "Nhân viên",
                        NgayNghiepVu = p.TaoLuc,
                        GhiChu = p.GhiChu,
                        TrangThai = p.TrangThai
                    })
                    .ToListAsync();
                model.PhieuChoDuyet = pendingTickets.Count;
                model.DonXuatBanChoDuyet = pendingTickets.Count(p => p.LoaiPhieu == LoaiPhieuConstants.XuatBan);
                model.PendingShiftTickets = pendingTickets.Take(8).ToList();
                var latest = pendingTickets.FirstOrDefault();
                latestPendingMaPhieu = latest?.MaPhieu;
                latestPendingMaLo = latest?.MaLo;
                latestPendingNguoiLap = latest?.NguoiLap;
            }
            else if (isQuanLy)
            {
                var activeManagedLoIds = await authorization.GetActiveManagedLoIdsAsync(User);
                var managerPending = await pendingTicketsQuery
                    .Where(p => activeManagedLoIds.Contains(p.LoId)
                        && (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || p.LoaiPhieu == LoaiPhieuConstants.CanMau || p.LoaiPhieu == LoaiPhieuConstants.KiemDem)
                        && p.NguoiLapId != userId
                        && !(p.LoaiPhieu == LoaiPhieuConstants.ChamSoc
                             && p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && d.SoCon > 0))
                        && !(p.LoaiPhieu == LoaiPhieuConstants.ChamSoc
                             && p.GhiChu != null && p.GhiChu.Contains("Cám theo tuần")))
                    .OrderByDescending(p => p.TaoLuc)
                    .ThenByDescending(p => p.PhieuId)
                    .Select(p => new PendingShiftTicketViewModel
                    {
                        PhieuId = p.PhieuId,
                        MaPhieu = p.MaPhieu,
                        LoaiPhieu = p.LoaiPhieu,
                        CoHaoHutChamSoc = p.LoaiPhieu == LoaiPhieuConstants.ChamSoc &&
                            p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && d.SoCon > 0),
                        MaLo = p.LoNuoi != null ? p.LoNuoi.MaLo : string.Empty,
                        NguoiLap = p.NguoiLap != null ? (!string.IsNullOrEmpty(p.NguoiLap.HoTen) ? p.NguoiLap.HoTen : (p.NguoiLap.UserName ?? "Nhân viên")) : "Nhân viên",
                        NgayNghiepVu = p.TaoLuc,
                        GhiChu = p.GhiChu,
                        TrangThai = p.TrangThai
                    })
                    .ToListAsync();
                model.PhieuChoDuyet = managerPending.Count;
                model.PendingShiftTickets = managerPending.Take(8).ToList();
                var latest = managerPending.FirstOrDefault();
                latestPendingMaPhieu = latest?.MaPhieu;
                latestPendingMaLo = latest?.MaLo;
                latestPendingNguoiLap = latest?.NguoiLap;
            }
            else if (isNhanVien)
            {
                model.PhieuChoDuyet = await pendingTicketsQuery.CountAsync(p => p.NguoiLapId == userId);
                model.PendingShiftTickets = await context.PhieuNghiepVus.AsNoTracking()
                    .Where(p => permitted.Contains(p.LoId) && p.NguoiLapId == userId)
                    .OrderByDescending(p => p.TaoLuc)
                    .ThenByDescending(p => p.PhieuId)
                    .Take(8)
                    .Select(p => new PendingShiftTicketViewModel
                    {
                        PhieuId = p.PhieuId,
                        MaPhieu = p.MaPhieu,
                        LoaiPhieu = p.LoaiPhieu,
                        MaLo = p.LoNuoi != null ? p.LoNuoi.MaLo : string.Empty,
                        NguoiLap = p.NguoiLap != null ? (p.NguoiLap.HoTen ?? p.NguoiLap.UserName ?? "Nhân viên") : "Nhân viên",
                        NgayNghiepVu = p.TaoLuc,
                        GhiChu = p.GhiChu,
                        TrangThai = p.TrangThai
                    })
                    .ToListAsync();
            }

            model.PhieuTraLaiCanSua = await context.PhieuNghiepVus.CountAsync(p =>
                permitted.Contains(p.LoId) &&
                p.TrangThai == TrangThaiPhieuConstants.TraLai &&
                (isChuTrai || p.NguoiLapId == userId));

            var loIds = batches.Select(b => b.LoId).ToList();
            var (batchStocks, barnCounts) = await BarnStock.LoadAsync(context, ledger, loIds);
            var ledgerEntries = loIds.Count == 0 ? [] : await DashboardLedger()
                .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
                .ToListAsync();

            var entriesByLo = ledgerEntries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

            model.TongCamTieuThuKg = loIds.Count == 0
                ? 0m
                : await context.ChiTietGhiNhans.AsNoTracking()
                    .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                             && c.PhieuNghiepVu != null
                             && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                             && loIds.Contains(c.PhieuNghiepVu.LoId))
                    .SumAsync(c => (decimal?)c.SoKg) ?? 0m;

            var today = DateTime.Today;
            var yesterday = today.AddDays(-1);

            // Kiểm tra trạng thái chốt nhật ký hôm nay & hôm qua
            var nhatKyRecords = loIds.Count == 0
                ? []
                : await context.NhatKyNgays.AsNoTracking()
                    .Where(n => loIds.Contains(n.LoId) && (n.Ngay == today || n.Ngay == yesterday))
                    .ToListAsync();

            var closedTodayLoIds = nhatKyRecords.Where(n => n.Ngay == today && n.ChotLuc != null).Select(n => n.LoId).ToHashSet();
            var unclosedYesterdayLoIds = nhatKyRecords.Where(n => n.Ngay == yesterday && n.ChotLuc == null).Select(n => n.LoId).ToHashSet();

            // Kiểm tra phiếu cấp cám hôm nay
            var todayFeedLoIds = loIds.Count == 0
                ? new HashSet<long>()
                : (await context.ChiTietGhiNhans.AsNoTracking()
                    .Include(c => c.PhieuNghiepVu)
                    .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                             && c.PhatSinhLuc.Date == today
                             && c.PhieuNghiepVu != null
                             && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                             && loIds.Contains(c.PhieuNghiepVu.LoId))
                    .Select(c => c.PhieuNghiepVu!.LoId)
                    .ToListAsync()).ToHashSet();

            // Lấy thông tin Mở lô (ngày dự kiến xuất & kg giống)
            var moLoTickets = loIds.Count == 0 ? [] : await context.PhieuNghiepVus.AsNoTracking()
                .Include(p => p.ChiTietGhiNhans)
                .Where(p => loIds.Contains(p.LoId)
                         && (p.LoaiPhieu == LoaiPhieuConstants.MoLo || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)))
                         && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .ToListAsync();
            var moLoByLo = moLoTickets.GroupBy(p => p.LoId).ToDictionary(g => g.Key, g => g.OrderBy(p => p.TaoLuc).First());

            // Lấy thông tin Cân mẫu gần nhất
            var canMauRecords = loIds.Count == 0 ? [] : await context.ChiTietGhiNhans.AsNoTracking()
                .Include(c => c.PhieuNghiepVu)
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau
                         && c.PhieuNghiepVu != null
                         && loIds.Contains(c.PhieuNghiepVu.LoId)
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .OrderBy(c => c.PhatSinhLuc)
                .ToListAsync();
            var canMauByLo = canMauRecords.GroupBy(c => c.PhieuNghiepVu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

            // Danh sách user phân quyền
            var quanLyUsers = await userManager.GetUsersInRoleAsync(AppRoles.QuanLy);
            var quanLyIds = quanLyUsers.Select(u => u.Id).ToHashSet();
            var nhanVienUsers = await userManager.GetUsersInRoleAsync(AppRoles.NhanVien);
            var nhanVienIds = nhanVienUsers.Select(u => u.Id).ToHashSet();

            var now = DateTime.Now;
            var cutoff24hGlobal = now.AddHours(-24);
            int totalDeadCount = 0;
            var monthQuotas = await feedQuotaService.GetAllQuotasForMonthAsync(today.Year, today.Month);

            // Cảnh báo 24h hết hiệu lực theo thời gian. Hao hụt lũy kế theo phiên bản sổ.
            var recentVetAcks = await context.LichSuXuLys.AsNoTracking()
                .Where(l => (l.HanhDong == LichSuHanhDongConstants.XuLyCanhBaoThuY && l.ThoiDiem >= cutoff24hGlobal)
                    || l.HanhDong == LichSuHanhDongConstants.XuLyCanhBaoHaoHut)
                .OrderByDescending(l => l.LichSuId)
                .Select(l => new { l.HanhDong, l.ThoiDiem, l.NoiDung, l.SauJson })
                .ToListAsync();
            var latestVetAckByLo = new Dictionary<long, DateTime>();
            var acknowledgedMortality = new Dictionary<long, long>();
            foreach (var ack in recentVetAcks)
            {
                if (string.IsNullOrEmpty(ack.NoiDung) || !ack.NoiDung.StartsWith("[LO:", StringComparison.Ordinal)) continue;
                var endBracket = ack.NoiDung.IndexOf(']');
                if (endBracket > 4 && long.TryParse(ack.NoiDung.AsSpan(4, endBracket - 4), out var ackLoId))
                {
                    if (ack.HanhDong == LichSuHanhDongConstants.XuLyCanhBaoThuY)
                        latestVetAckByLo.TryAdd(ackLoId, ack.ThoiDiem);
                    else if (long.TryParse(ack.SauJson, out var revision))
                        acknowledgedMortality.TryAdd(ackLoId, revision);
                }
            }

            foreach (var batch in batches)
            {
                entriesByLo.TryGetValue(batch.LoId, out var entries);
                entries ??= [];

                int initial = 0;
                int stock = 0;
                int chet = 0;
                int xuatDan = 0;

                foreach (var s in entries)
                {
                    if (s.ChiTietNguon != null)
                    {
                        int count = s.ChiTietNguon.SoCon ?? 0;
                        switch (s.ChiTietNguon.LoaiGhiNhan)
                        {
                            case LoaiGhiNhanConstants.MoDan:
                                initial += count;
                                stock += count;
                                break;
                            case LoaiGhiNhanConstants.Chet:
                                chet += count;
                                stock -= count;
                                break;
                            case LoaiGhiNhanConstants.XuatDan:
                                xuatDan += count;
                                stock -= count;
                                break;
                        }
                    }
                    else if (s.DaoButToan?.ChiTietNguon != null)
                    {
                        int count = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                        switch (s.DaoButToan.ChiTietNguon.LoaiGhiNhan)
                        {
                            case LoaiGhiNhanConstants.MoDan:
                                initial -= count;
                                stock -= count;
                                break;
                            case LoaiGhiNhanConstants.Chet:
                                chet -= count;
                                stock += count;
                                break;
                            case LoaiGhiNhanConstants.XuatDan:
                                xuatDan -= count;
                                stock += count;
                                break;
                        }
                    }
                }

                // Sửa lỗi hiển thị tên Quản lý & Nhân viên phụ trách (Mục 19)
                var activeAssignments = batch.PhanCongs
                    .Where(p => p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                    .OrderByDescending(p => p.TuLuc)
                    .ToList();

                var managerAssign = activeAssignments.FirstOrDefault(p => quanLyIds.Contains(p.NguoiDungId));
                var staffAssigns = activeAssignments.Where(p => nhanVienIds.Contains(p.NguoiDungId)).ToList();

                string managerName = managerAssign?.NguoiDung?.HoTen ?? managerAssign?.NguoiDung?.UserName ?? "";
                if (string.IsNullOrWhiteSpace(managerName))
                {
                    // Nếu chưa phân công Quản lý riêng, kiểm tra xem có ai phụ trách
                    managerName = activeAssignments.FirstOrDefault()?.NguoiDung?.HoTen 
                               ?? activeAssignments.FirstOrDefault()?.NguoiDung?.UserName 
                               ?? "Chưa phân công";
                }

                string staffNames = staffAssigns.Any()
                    ? string.Join(", ", staffAssigns.Select(s => !string.IsNullOrEmpty(s.NguoiDung?.HoTen) ? s.NguoiDung.HoTen : s.NguoiDung?.UserName))
                    : "Chưa phân công";

                bool closedToday = closedTodayLoIds.Contains(batch.LoId);
                bool fedToday = todayFeedLoIds.Contains(batch.LoId);
                if (initial > 0 && !closedToday) model.LoChuaChotHomNay++;

                // Lấy thông tin ngày dự kiến xuất & cân mẫu
                moLoByLo.TryGetValue(batch.LoId, out var phieuMoLo);
                DateTime? duKienXuat = phieuMoLo?.DuKienLuc;
                decimal? tongKgGiong = phieuMoLo?.ChiTietGhiNhans
                    .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
                    .Sum(c => c.SoKg);
                decimal? trongLuongGiongBinhQuan = (tongKgGiong.HasValue && initial > 0)
                    ? Math.Round(tongKgGiong.Value / initial, 1)
                    : null;

                canMauByLo.TryGetValue(batch.LoId, out var canMauList);
                canMauList ??= [];
                var canMauGanNhat = canMauList.OrderByDescending(c => c.PhatSinhLuc).FirstOrDefault();
                decimal? kgCanMauGanNhat = (canMauGanNhat != null && canMauGanNhat.SoKg.HasValue && canMauGanNhat.SoCon > 0)
                    ? Math.Round(canMauGanNhat.SoKg.Value / canMauGanNhat.SoCon.Value, 1)
                    : null;

                var openingAt = phieuMoLo?.ChiTietGhiNhans.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Select(d => (DateTime?)d.PhatSinhLuc).Min();
                int soNgayNuoi = openingAt.HasValue ? metricService.CalculateAgeInDays(openingAt.Value, today) : 0;
                decimal? trongLuongHienTai = metricService.EstimateCurrentWeightKg(kgCanMauGanNhat, trongLuongGiongBinhQuan, soNgayNuoi, initial);

                // Tính lệnh cám hôm nay (chia từ Quỹ Tuần theo số heo chốt hôm qua / tồn hiện tại)
                monthQuotas.TryGetValue(batch.LoId, out var mq);
                decimal fallbackDailyKg = metricService.CalculateSuggestedDailyFeedKg(stock, soNgayNuoi);
                var (lenhCamHomNayKg, isFromWeeklyPlan, currentWeekNum, currentWeekBudgetKg) = feedQuotaService.ComputeDailyCommand(mq, today, stock, fallbackDailyKg);

                var batchItem = new ActiveBatchItemViewModel
                {
                    LoId = batch.LoId,
                    MaLo = batch.MaLo,
                    TenChuong = batch.TenCacChuong,
                    MaChuong = batch.MaCacChuong,
                    NgayBatDau = openingAt ?? today,
                    SoConBanDau = initial,
                    SoConHienTai = stock,
                    BarnStocks = batchStocks[batch.LoId].Count == stock
                        ? BarnStock.Describe(batch, barnCounts)
                        : BarnStock.Describe(batch, []),
                    DaChotHomNay = closedToday,
                    DaCapCamHomNay = fedToday,
                    QuanLyPhuTrach = managerName,
                    NhanVienPhuTrach = staffNames,
                    TrangThai = initial > 0 ? "Đang nuôi" : "Chờ mở đàn",
                    SucChuaChuong = batch.TongSucChua,
                    TrongLuongBinhQuanKg = trongLuongHienTai,
                    DuKienXuatBan = duKienXuat,
                    LenhCamHomNayKg = lenhCamHomNayKg,
                    LenhCamTuKeHoachTuan = isFromWeeklyPlan,
                    HanMucCamThangKg = mq?.QuotaKg > 0 ? mq.QuotaKg : null,
                    TuanCamHienTai = currentWeekNum,
                    QuyCamTuanHienTaiKg = isFromWeeklyPlan ? currentWeekBudgetKg : null
                };
                model.ActiveBatches.Add(batchItem);
                model.TongSoHeoHienTai += stock;
                totalDeadCount += Math.Max(0, chet);

                // CẢNH BÁO MỤC 17:
                // 0. Cảnh báo đột biến tử vong trong 24 giờ qua (>= 1.5% tổng đàn mở)
                if (initial > 0)
                {
                    var cutoff24h = now.AddHours(-24);
                    int chet24h = entries
                        .Where(s => s.ChiTietNguon != null && s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && s.ChiTietNguon.PhatSinhLuc >= cutoff24h)
                        .Sum(s => s.ChiTietNguon!.SoCon ?? 0)
                        - entries
                        .Where(s => s.DaoButToan?.ChiTietNguon != null && s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && s.DaoButToan.ChiTietNguon.PhatSinhLuc >= cutoff24h)
                        .Sum(s => s.DaoButToan!.ChiTietNguon!.SoCon ?? 0);

                    if (chet24h > 0)
                    {
                        var latestDeathAt = entries
                            .Where(s => s.ChiTietNguon != null && s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && s.ChiTietNguon.PhatSinhLuc >= cutoff24h)
                            .Select(s => s.ChiTietNguon!.PhatSinhLuc)
                            .DefaultIfEmpty(DateTime.MinValue)
                            .Max();
                        bool alreadyHandled = latestVetAckByLo.TryGetValue(batch.LoId, out var handledAt) && handledAt >= latestDeathAt;

                        decimal tyLeChet24h = Math.Round((decimal)chet24h / initial * 100m, 2);
                        if (tyLeChet24h >= 1.5m && !alreadyHandled)
                        {
                            model.Alerts.Add(new DashboardAlertViewModel
                            {
                                Level = "danger",
                                Title = $"Cảnh báo dịch tễ khẩn cấp (Đột biến 24h): Lô {batch.MaLo} chết {chet24h} con ({tyLeChet24h}%)",
                                Description = "Tỷ lệ chết trong 24 giờ vượt ngưỡng 1.5%. Cần rà soát triệu chứng lâm sàng, cách ly ô nghi bệnh và báo thú y ngay.",
                                Controller = "LoNuoi",
                                Action = "Details",
                                LoId = batch.LoId,
                                BatchCode = batch.MaLo,
                                Badge = $"Spike {tyLeChet24h}%/24h",
                                ActionText = "Kiểm tra ngay",
                                CanAcknowledgeVet = isChuTrai || isQuanLy
                            });
                        }
                    }
                }

                // 1. Cảnh báo tỷ lệ chết lũy kế > 3%
                if (initial > 0)
                {
                    decimal tyLeHaoHut = Math.Round((decimal)chet / initial * 100m, 1);
                    var mortalityRevision = MortalityRevision(entries);
                    if (tyLeHaoHut > 3.0m && acknowledgedMortality.GetValueOrDefault(batch.LoId) != mortalityRevision)
                    {
                        model.SoLoCanhBaoChetCao++;
                        model.Alerts.Add(new DashboardAlertViewModel
                        {
                            Level = "danger",
                            Title = $"Cảnh báo hao hụt cao: Lô {batch.MaLo} có tỷ lệ chết {tyLeHaoHut}% (>3%)",
                            Description = $"Đã chết {chet}/{initial} con. Cần rà soát triệu chứng lâm sàng và quy trình an toàn sinh học.",
                            Controller = "LoNuoi",
                            Action = "Details",
                            LoId = batch.LoId,
                            BatchCode = batch.MaLo,
                            Badge = $"{tyLeHaoHut}% chết",
                            ActionText = "Xem hồ sơ lô",
                            CanAcknowledgeVet = isChuTrai || isQuanLy,
                            MortalityRevision = mortalityRevision
                        });
                    }
                }

                // 2. Cảnh báo lô chưa cấp cám hôm nay (phân tách hành động theo phân quyền)
                if (initial > 0 && !fedToday)
                {
                    model.Alerts.Add(new DashboardAlertViewModel
                    {
                        Level = "warning",
                        Title = $"Lô {batch.MaLo} ({batch.MaCacChuong}) chưa ghi nhận cấp cám hôm nay",
                        Description = isNhanVien
                            ? "Vui lòng thực hiện cho ăn theo lệnh và lập phiếu chăm sóc."
                            : (isQuanLy ? "Nhắc nhân viên chăm sóc lập phiếu cấp cám và duyệt ca trực." : "Quản lý và nhân viên chưa hoàn tất ghi nhận cấp cám hôm nay."),
                        Controller = isNhanVien ? "PhieuNghiepVu" : "NhatKyNgay",
                        Action = isNhanVien ? "CreateChamSoc" : "Index",
                        LoId = batch.LoId,
                        BatchCode = batch.MaLo,
                        ActionText = isNhanVien ? "+ Lập phiếu cám" : (isQuanLy ? "Kiểm tra ca trực" : "Theo dõi nhật ký")
                    });
                }

                // 3. Cảnh báo sắp đến ngày xuất bán hoặc quá hạn
                if (duKienXuat.HasValue && stock > 0)
                {
                    int daysRemaining = (int)(duKienXuat.Value.Date - today).TotalDays;
                    if (daysRemaining <= 7 && daysRemaining >= 0)
                    {
                        model.SoLoSapXuatBan++;
                        if (isChuTrai)
                        {
                            model.Alerts.Add(new DashboardAlertViewModel
                            {
                                Level = "warning",
                                Title = $"Lô {batch.MaLo} sắp đến hạn xuất chuồng (còn {daysRemaining} ngày - {duKienXuat.Value:dd/MM})",
                                Description = $"Lô hiện còn {stock} con. Chuồng nuôi {batch.MaCacChuong}. Chuẩn bị liên hệ thương lái và lập đơn xuất.",
                                Controller = "PhieuNghiepVu",
                                Action = "CreateXuatBan",
                                LoId = batch.LoId,
                                BatchCode = batch.MaLo,
                                ActionText = "Lập xuất bán"
                            });
                        }
                    }
                    else if (daysRemaining < 0 && isChuTrai)
                    {
                        model.Alerts.Add(new DashboardAlertViewModel
                        {
                            Level = "danger",
                            Title = $"Lô {batch.MaLo} đã quá hạn dự kiến xuất chuồng {Math.Abs(daysRemaining)} ngày",
                            Description = $"Ngày dự kiến ban đầu là {duKienXuat.Value:dd/MM/yyyy}. Tồn chuồng còn {stock} con, cần khẩn trương xuất bán.",
                            Controller = "PhieuNghiepVu",
                            Action = "CreateXuatBan",
                            LoId = batch.LoId,
                            BatchCode = batch.MaLo,
                            ActionText = "Xuất bán ngay"
                        });
                    }
                }
            }

            // Cảnh báo chưa chốt nhật ký ngày hôm qua
            if (unclosedYesterdayLoIds.Count > 0 && (isChuTrai || isQuanLy))
            {
                var unclosedBatches = batches.Where(b => unclosedYesterdayLoIds.Contains(b.LoId)).ToList();
                var firstUnclosedBatch = unclosedBatches.FirstOrDefault();
                var maLoText = unclosedBatches.Any() ? $": {string.Join(", ", unclosedBatches.Select(b => b.MaLo))}" : "";
                model.Alerts.Add(new DashboardAlertViewModel
                {
                    Level = "warning",
                    Title = $"Có {unclosedYesterdayLoIds.Count} lô chưa chốt nhật ký ca ngày hôm qua ({yesterday:dd/MM}){maLoText}",
                    Description = "Kiểm tra đủ 3 cờ (Cám, Heo chết, Quan sát) và hoàn tất chốt sổ ca trực để tránh dồn ứ số liệu nhật ký.",
                    Controller = "NhatKyNgay",
                    Action = "Index",
                    LoId = firstUnclosedBatch?.LoId,
                    BatchCode = firstUnclosedBatch?.MaLo,
                    ActionText = "Chốt sổ ca trực"
                });
            }

            model.TongLoChecklistHomNay = model.ActiveBatches.Count(b => b.SoConBanDau > 0);
            model.SoLoHoanThanhChecklistHomNay = model.ActiveBatches.Count(b => b.SoConBanDau > 0 && b.DaChotHomNay);

            var initialTotal = model.ActiveBatches.Sum(b => b.SoConBanDau);
            if (initialTotal > 0) model.TyLeSongTrungBinh = metricService.CalculateSurvivalRatePercent(initialTotal, totalDeadCount);

            // Cảnh báo phiếu bị trả lại
            if (model.PhieuTraLaiCanSua > 0)
            {
                model.Alerts.Add(new DashboardAlertViewModel
                {
                    Level = "warning",
                    Title = $"{model.PhieuTraLaiCanSua} phiếu bị trả lại cần chỉnh sửa",
                    Description = "Kiểm tra lý do trả lại từ người phê duyệt, sửa số liệu và gửi duyệt lại.",
                    Controller = "PhieuNghiepVu",
                    Action = "Index",
                    ActionText = "Mở danh sách phiếu"
                });
            }

            // Cảnh báo phiếu chờ duyệt cho Chủ trại & Quản lý (đưa lên đầu danh sách cảnh báo)
            if (model.PhieuChoDuyet > 0 && (isChuTrai || isQuanLy))
            {
                var latestNote = !string.IsNullOrEmpty(latestPendingMaPhieu)
                    ? $"Phiếu mới nhất: {latestPendingMaPhieu} (Lô {latestPendingMaLo}) do {latestPendingNguoiLap} gửi. "
                    : string.Empty;
                model.Alerts.Insert(0, new DashboardAlertViewModel
                {
                    Level = "warning",
                    Title = $"Có {model.PhieuChoDuyet} phiếu nghiệp vụ đang chờ bạn phê duyệt",
                    Description = model.DonXuatBanChoDuyet > 0
                        ? $"{latestNote}Trong đó có {model.DonXuatBanChoDuyet} đơn xuất bán cần Chủ trại phê duyệt chính thức."
                        : $"{latestNote}Vui lòng kiểm tra và bấm phê duyệt để cập nhật vào Sổ phát sinh.",
                    Controller = "PhieuNghiepVu",
                    Action = "PendingApproval",
                    Badge = $"{model.PhieuChoDuyet} chờ duyệt",
                    ActionText = "Phê duyệt ngay"
                });
            }

            // Tổng quan tài chính toàn trại (chỉ nạp cho Chủ trại để bảo mật dữ liệu doanh thu/lợi nhuận)
            if (isChuTrai)
            {
                var allBatchIds = await context.LoNuois.AsNoTracking()
                    .Select(l => l.LoId)
                    .ToListAsync();

                var allHoSo = await context.HoSoTaiChinhLos.AsNoTracking()
                    .Select(h => new { h.LoId, h.TienBanHeo, h.TienGiong })
                    .ToListAsync();

                var allExpensesByBatch = await context.KhoanChiPhiLos.AsNoTracking()
                    .GroupBy(k => new { k.LoId, k.LoaiChiPhi })
                    .Select(g => new { g.Key.LoId, g.Key.LoaiChiPhi, Tong = g.Sum(x => x.ThanhTien) })
                    .ToListAsync();

                var hoSoMap = allHoSo.ToDictionary(x => x.LoId);
                var expenseByBatchMap = allExpensesByBatch
                    .GroupBy(x => x.LoId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Tong));

                int soLoCoDuLieu = 0, soLoLoi = 0, soLoLo = 0;
                foreach (var bid in allBatchIds)
                {
                    hoSoMap.TryGetValue(bid, out var hs);
                    expenseByBatchMap.TryGetValue(bid, out var expSum);
                    var rev = hs?.TienBanHeo ?? 0m;
                    var cost = (hs?.TienGiong ?? 0m) + expSum;
                    if (rev > 0 || cost > 0)
                    {
                        soLoCoDuLieu++;
                        if (rev - cost >= 0) soLoLoi++;
                        else soLoLo++;
                    }
                }

                model.FinanceSummary = new DashboardFinanceSummaryViewModel
                {
                    TongSoLo = allBatchIds.Count,
                    SoLoCoDuLieu = soLoCoDuLieu,
                    SoLoDangLoi = soLoLoi,
                    SoLoDangLo = soLoLo,
                    TongDoanhThu = allHoSo.Sum(x => x.TienBanHeo),
                    TongTienGiong = allHoSo.Sum(x => x.TienGiong),
                    TongTienCam = allExpensesByBatch.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Cam).Sum(x => x.Tong),
                    TongTienChuaBenh = allExpensesByBatch.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.ChuaBenh).Sum(x => x.Tong),
                    TongTienNhanCong = allExpensesByBatch.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.NhanCong).Sum(x => x.Tong),
                    TongChiPhiKhac = allExpensesByBatch.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Khac).Sum(x => x.Tong)
                };
            }

            // Hoạt động gần đây
            var logs = await context.LichSuXuLys.AsNoTracking()
                .Include(l => l.NguoiDung)
                .Where(l => (l.Phieu != null && permitted.Contains(l.Phieu.LoId)) || (isChuTrai && l.PhieuId == null))
                .OrderByDescending(l => l.ThoiDiem)
                .Take(6)
                .ToListAsync();

            foreach (var log in logs)
            {
                var (icon, badgeColor) = MapActivityStyle(log.HanhDong);
                model.RecentActivities.Add(new RecentActivityViewModel
                {
                    ThoiGian = log.ThoiDiem,
                    TieuDe = log.HanhDong,
                    MoTa = log.NoiDung ?? "",
                    NguoiThucHien = log.NguoiDung?.HoTen ?? log.NguoiDung?.UserName ?? "Hệ thống",
                    Icon = icon,
                    BadgeColor = badgeColor,
                    LoaiHanhDong = log.HanhDong
                });
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể tải tổng quan trang trại");
            model = new DashboardViewModel { HasRealData = false, IsChuTrai = isChuTrai, IsQuanLy = isQuanLy, IsNhanVien = isNhanVien };
        }
        return View(model);
    }

    private static (string Icon, string BadgeColor) MapActivityStyle(string hanhDong) => hanhDong switch
    {
        LichSuHanhDongConstants.PheDuyet or LichSuHanhDongConstants.GhiSo => ("bi-check2-circle", "success"),
        LichSuHanhDongConstants.TraLai => ("bi-arrow-return-left", "warning"),
        LichSuHanhDongConstants.Huy => ("bi-x-circle", "danger"),
        LichSuHanhDongConstants.ChotNgay => ("bi-calendar2-check", "info"),
        LichSuHanhDongConstants.BoChotNgay => ("bi-calendar2-minus", "warning"),
        LichSuHanhDongConstants.CapNhat => ("bi-pencil-square", "info"),
        LichSuHanhDongConstants.XuLyCanhBaoThuY => ("bi-shield-check", "success"),
        LichSuHanhDongConstants.XuLyCanhBaoHaoHut => ("bi-shield-check", "success"),
        _ => ("bi-journal-text", "success")
    };

    private IQueryable<SoPhatSinh> DashboardLedger() => context.SoPhatSinhs.AsNoTracking()
        .Include(s => s.PhieuCanCu)
        .Include(s => (s as ButToanGoc)!.ChiTiet)
        .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet);

    private static long MortalityRevision(IEnumerable<SoPhatSinh> entries) => entries
        .Where(s =>
        {
            var detail = s.ChiTietNguon ?? s.DaoButToan?.ChiTietNguon;
            return detail is { SoCon: > 0, LoaiGhiNhan: LoaiGhiNhanConstants.Chet or LoaiGhiNhanConstants.MoDan };
        })
        .Select(s => s.ButToanId)
        .DefaultIfEmpty()
        .Max();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcknowledgeMortalityAlert(
        long loId,
        string? ghiChu,
        long? mortalityRevision,
        [FromServices] ISoPhatSinhService soPhatSinhService,
        [FromServices] IRealtimeNotificationService realtimeNotifications)
    {
        if (await authorization.IsAdminRestrictedAsync(User)) return Forbid();
        var user = await userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        if (!await authorization.CanManageLoAsync(User, loId)) return Forbid();

        var batch = await context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == loId);
        if (batch == null) return NotFound();

        if (string.IsNullOrWhiteSpace(ghiChu))
        {
            TempData["ErrorMessage"] = "Vui lòng ghi biện pháp đã thực hiện trước khi xác nhận.";
            return RedirectToAction(nameof(Index));
        }
        var note = ghiChu.Trim();
        if (note.Length > 500) note = note[..500];

        await using var transaction = await context.Database.BeginTransactionAsync();
        var batchTag = $"[LO:{loId}]";
        var revisionJson = mortalityRevision?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (mortalityRevision.HasValue)
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId}");
            var entries = await DashboardLedger().Where(s => s.PhieuCanCu!.LoId == loId).ToListAsync();
            if (mortalityRevision.Value <= 0 || MortalityRevision(entries) != mortalityRevision.Value)
            {
                TempData["ErrorMessage"] = "Số liệu hao hụt đã thay đổi. Vui lòng xem cảnh báo mới trước khi xác nhận.";
                return RedirectToAction(nameof(Index));
            }
            if (await context.LichSuXuLys.AnyAsync(l => l.HanhDong == LichSuHanhDongConstants.XuLyCanhBaoHaoHut &&
                l.NoiDung != null && l.NoiDung.StartsWith(batchTag) && l.SauJson == revisionJson))
                return RedirectToAction(nameof(Index));
        }
        var alertName = mortalityRevision.HasValue ? "hao hụt lũy kế" : "dịch tễ 24h";
        var actorName = !string.IsNullOrWhiteSpace(user.HoTen) ? user.HoTen : (user.UserName ?? "Quản lý");
        await soPhatSinhService.AddAuditLogAsync(
            user.Id,
            null,
            mortalityRevision.HasValue ? LichSuHanhDongConstants.XuLyCanhBaoHaoHut : LichSuHanhDongConstants.XuLyCanhBaoThuY,
            $"{batchTag} Đã xử lý cảnh báo {alertName} (Lô {batch.MaLo}): {note}",
            sauJson: revisionJson);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        var targetUserIds = await context.PhanCongs.AsNoTracking()
            .Where(p => p.LoId == loId && p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now))
            .Select(p => p.NguoiDungId)
            .Distinct()
            .ToListAsync();

        realtimeNotifications.Publish(new RealtimeNotificationEvent(
            EventId: Guid.NewGuid().ToString("N"),
            Kind: "APPROVED",
            Title: $"Đã ghi nhận xử lý thú y · Lô {batch.MaLo}",
            Message: $"{actorName}: {note}",
            Url: Url.Action("Details", "LoNuoi", new { id = loId }) ?? "/Home/Index",
            LoId: loId,
            ActorUserId: user.Id,
            CreatedAtUtc: DateTime.UtcNow,
            TargetUserIds: targetUserIds,
            TargetRoles: [AppRoles.ChuTrai, AppRoles.QuanLy]));

        TempData["SuccessMessage"] = $"Đã lưu xử lý cảnh báo {alertName} cho lô {batch.MaLo}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/Avatar/{userId}")]
    public async Task<IActionResult> Avatar(string userId, [FromServices] AccountAvatarStore avatars, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId)) return NotFound();

        var image = await avatars.ReadAsync(userId, cancellationToken);
        if (image == null) return NotFound();

        Response.Headers.CacheControl = "private, max-age=300";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(image.Value.Bytes, image.Value.ContentType);
    }

    [AllowAnonymous]
    public IActionResult Privacy() => View();

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
