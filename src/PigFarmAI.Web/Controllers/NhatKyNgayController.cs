using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public partial class NhatKyNgayController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ISoPhatSinhService _soPhatSinhService;
    private readonly ILivestockMetricService _metricService;
    private readonly IFeedQuotaService _feedQuotaService;
    private readonly IRealtimeNotificationService? _realtimeNotifications;

    public NhatKyNgayController(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager,
        ILivestockAuthorizationService authService,
        ISoPhatSinhService soPhatSinhService,
        ILivestockMetricService metricService,
        IFeedQuotaService feedQuotaService,
        IRealtimeNotificationService? realtimeNotifications = null)
    {
        _context = context;
        _userManager = userManager;
        _authService = authService;
        _soPhatSinhService = soPhatSinhService;
        _metricService = metricService;
        _feedQuotaService = feedQuotaService;
        _realtimeNotifications = realtimeNotifications;
    }

    private async Task NotifyDailyJournalAsync(long loId, string actorUserId, string kind, string title, string message)
    {
        if (_realtimeNotifications == null) return;

        var now = DateTime.Now;
        var assignedUsers = await _context.PhanCongs.AsNoTracking()
            .Where(p => p.LoId == loId && p.TuLuc <= now && (p.DenLuc == null || p.DenLuc >= now))
            .Select(p => p.NguoiDungId)
            .Distinct()
            .ToListAsync();

        _realtimeNotifications.Publish(new RealtimeNotificationEvent(
            Guid.NewGuid().ToString("N"),
            kind,
            title,
            message,
            Url.Action(nameof(Index), new { loId }),
            loId,
            actorUserId,
            DateTime.UtcNow,
            assignedUsers.Count > 0 ? assignedUsers : null,
            [AppRoles.ChuTrai]));
    }

    // GET: NhatKyNgay?loId=5&tab=history
    public async Task<IActionResult> Index(long? loId, string? tab = null, [FromQuery] LichSuPhieuFilter? approval = null)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        var isApprovalsTab = string.Equals(tab, "approvals", StringComparison.OrdinalIgnoreCase);
        if (isApprovalsTab)
        {
            if (!isChuTrai) return Forbid();
            ViewBag.ApprovalHistory = await LoadApprovalHistoryAsync(loId, approval ?? new());
        }

        // Kiểm tra quyền truy cập lô trực tiếp bằng URL
        if (loId.HasValue)
        {
            var canAccess = await _authService.CanAccessLoAsync(User, loId.Value);
            if (!canAccess) return Forbid();
        }

        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuongs).Where(l => l.DangHoatDong);
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetActiveManagedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.OrderByDescending(l => l.NgayTao).ToListAsync();
        ViewBag.LoList = loList;

        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsNhanVien = isNhanVien;

        bool explicitLoId = loId.HasValue;

        if (!loId.HasValue && loList.Any())
        {
            loId = loList.First().LoId;
        }

        if (!loId.HasValue)
        {
            ViewBag.TongLoTheoDoi = 0;
            ViewBag.SoLoHoanThanhChecklist = 0;
            ViewBag.SoPhieuChoDuyet = 0;
            ViewBag.UnclosedYesterdayNhatKys = new List<NhatKyNgay>();
            ViewBag.ActiveTab = string.Equals(tab, "history", StringComparison.OrdinalIgnoreCase) ? "history" : "checklist";
            return View(new List<NhatKyNgayViewModel>());
        }

        var selectedLo = loList.FirstOrDefault(l => l.LoId == loId.Value);
        ViewBag.SelectedLo = selectedLo;

        // Tự động đảm bảo ngày hôm nay có một dòng theo dõi NhatKyNgay cho tất cả các lô hoạt động
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        if (!isApprovalsTab)
        {
            var existingTodayLoIds = await _context.NhatKyNgays
                .Where(n => n.Ngay == today)
                .Select(n => n.LoId)
                .ToListAsync();

            bool addedNew = false;
            foreach (var l in loList)
            {
                if (!existingTodayLoIds.Contains(l.LoId))
                {
                    _context.NhatKyNgays.Add(new NhatKyNgay
                    {
                        LoId = l.LoId,
                        Ngay = today,
                        DaKiemTraCam = false,
                        DaKiemTraChet = false,
                        DaKiemTraQuanSat = false
                    });
                    addedNew = true;
                }
            }
            if (addedNew)
            {
                await _context.SaveChangesAsync();
            }
        }

        // Bổ sung: Bảng Checklist & Giám sát tiến độ công việc hàng ngày hôm nay (Mục 14)
        var todayNhatKys = await _context.NhatKyNgays
            .Include(n => n.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Include(n => n.NguoiChot)
            .Where(n => n.Ngay == today)
            .ToListAsync();

        var todayTickets = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.TrangThai != TrangThaiPhieuConstants.Huy &&
                        ((p.TaoLuc >= today && p.TaoLuc < tomorrow) ||
                         p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= today && c.PhatSinhLuc < tomorrow)))
            .ToListAsync();

        var loIdsList = loList.Select(l => l.LoId).ToList();
        var now = DateTime.Now;
        var activeAssignments = isApprovalsTab || loIdsList.Count == 0
            ? new List<PhanCong>()
            : await _context.PhanCongs.AsNoTracking()
                .Include(p => p.NguoiDung)
                .Where(p => loIdsList.Contains(p.LoId) && p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
                .ToListAsync();

        var quanLyIds = isApprovalsTab ? [] : (await _userManager.GetUsersInRoleAsync(AppRoles.QuanLy)).Select(u => u.Id).ToHashSet();
        var nhanVienIds = isApprovalsTab ? [] : (await _userManager.GetUsersInRoleAsync(AppRoles.NhanVien)).Select(u => u.Id).ToHashSet();
        var monthQuotas = isApprovalsTab ? null : await _feedQuotaService.GetAllQuotasForMonthAsync(today.Year, today.Month);

        var dailyChecklist = new List<CongViecHangNgayItemViewModel>();
        var completedBatchCount = 0;
        foreach (var l in loList)
        {
            var nk = todayNhatKys.FirstOrDefault(n => n.LoId == l.LoId);
            var batchTickets = todayTickets.Where(p => p.LoId == l.LoId).ToList();

            var approvedCamTickets = batchTickets
                .Where(p => (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam || c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet || c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat))) && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam && (c.SoKg ?? 0) > 0))
                .ToList();
            decimal totalCamHomNay = approvedCamTickets
                .SelectMany(p => p.ChiTietGhiNhans)
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam)
                .Sum(c => c.SoKg ?? 0m);
            var pendingCamPhieu = batchTickets
                .Where(p => (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam || c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet || c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat))) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
                .OrderByDescending(p => p.TaoLuc)
                .FirstOrDefault();
            var draftCamPhieu = batchTickets
                .Where(p => (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam || c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet || c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat))) && p.TrangThai == TrangThaiPhieuConstants.Nhap)
                .OrderByDescending(p => p.TaoLuc)
                .FirstOrDefault();

            var deadDetails = batchTickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .SelectMany(p => p.ChiTietGhiNhans)
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet && (c.SoCon ?? 0) > 0)
                .ToList();

            var quanSatDetails = batchTickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .SelectMany(p => p.ChiTietGhiNhans)
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat && !string.IsNullOrWhiteSpace(c.NoiDung))
                .ToList();

            var daCapCam = nk?.DaKiemTraCam == true || approvedCamTickets.Count > 0;
            var daKiemTraChet = nk?.DaKiemTraChet == true || deadDetails.Count > 0;
            var daQuanSat = nk?.DaKiemTraQuanSat == true || quanSatDetails.Count > 0;
            var daChotNgay = nk?.ChotLuc != null;

            if (daChotNgay || (daCapCam && daKiemTraChet && daQuanSat))
                completedBatchCount++;

            if (isApprovalsTab) continue;

            var canMauPhieu = batchTickets
                .Where(p => (p.LoaiPhieu == LoaiPhieuConstants.CanMau || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau))) && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .OrderByDescending(p => p.TaoLuc)
                .FirstOrDefault();
            var cmDetail = canMauPhieu?.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau);

            int currentStock = await _soPhatSinhService.GetCurrentStockAsync(l.LoId);
            var openingAt = await TicketSemantics.OpeningAtAsync(_context, l.LoId);
            int ageDays = openingAt.HasValue ? _metricService.CalculateAgeInDays(openingAt.Value, today) : 0;
            decimal fallbackDaily = _metricService.CalculateSuggestedDailyFeedKg(currentStock, ageDays);
            monthQuotas!.TryGetValue(l.LoId, out var mq);
            var (dinhMucNgay, _, _, _) = _feedQuotaService.ComputeDailyCommand(mq, today, currentStock, fallbackDaily);

            var batchAssigns = activeAssignments.Where(a => a.LoId == l.LoId).OrderByDescending(a => a.TuLuc).ToList();
            var qlAssign = batchAssigns.FirstOrDefault(a => quanLyIds.Contains(a.NguoiDungId));
            var nvAssigns = batchAssigns.Where(a => nhanVienIds.Contains(a.NguoiDungId)).ToList();
            string qlName = qlAssign?.NguoiDung != null ? (!string.IsNullOrEmpty(qlAssign.NguoiDung.HoTen) ? qlAssign.NguoiDung.HoTen : qlAssign.NguoiDung.UserName ?? "—") : "Chưa gán";
            string nvNames = nvAssigns.Any()
                ? string.Join(", ", nvAssigns.Select(a => !string.IsNullOrEmpty(a.NguoiDung?.HoTen) ? a.NguoiDung.HoTen : a.NguoiDung?.UserName))
                : "Chưa gán";

            var item = new CongViecHangNgayItemViewModel
            {
                LoId = l.LoId,
                MaLo = l.MaLo,
                TenChuong = l.TenCacChuong,
                SoDanHienTai = currentStock,
                DaMoDan = openingAt.HasValue,
                QuanLyPhuTrach = qlName,
                NhanVienPhuTrach = nvNames,
                DinhMucCamNgayKg = dinhMucNgay,
                NhatKyId = nk?.NhatKyId ?? 0,
                Ngay = today,
                DaCapCam = daCapCam,
                SoKgCamDaCap = approvedCamTickets.Any() ? totalCamHomNay : null,
                TrangThaiCam = approvedCamTickets.Any() ? "DA_CAP" : (pendingCamPhieu != null ? "CHO_DUYET" : (draftCamPhieu != null ? "NHAP" : "CHUA_GHI")),
                PhieuCamChoDuyetId = pendingCamPhieu?.PhieuId,
                PhieuCamNhapId = draftCamPhieu?.PhieuId,
                SoKgCamTamTinh = (pendingCamPhieu ?? draftCamPhieu)?.ChiTietGhiNhans.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg),
                DaKiemTraChet = daKiemTraChet,
                SoConChetTrongNgay = deadDetails.Sum(c => c.SoCon ?? 0),
                TrangThaiChet = deadDetails.Any() ? "CO_CHET" : (nk?.DaKiemTraChet == true ? "DA_KIEM_TRA" : "CHUA_KIEM_TRA"),
                DaQuanSat = daQuanSat,
                BieuHienQuanSat = quanSatDetails.FirstOrDefault()?.NoiDung,
                TrangThaiQuanSat = quanSatDetails.Any() ? "CO_GHI_NHAN" : (nk?.DaKiemTraQuanSat == true ? "BINH_THUONG" : "CHUA_GHI"),
                DaCanMauHomNay = canMauPhieu != null,
                TrongLuongMauHomNay = (cmDetail?.SoCon > 0 && cmDetail.SoKg.HasValue) ? Math.Round(cmDetail.SoKg.Value / cmDetail.SoCon.Value, 2) : null,
                DaChotNgay = daChotNgay,
                NguoiChot = nk?.NguoiChot != null ? (!string.IsNullOrEmpty(nk.NguoiChot.HoTen) ? nk.NguoiChot.HoTen : nk.NguoiChot.UserName) : null,
                ChotLuc = nk?.ChotLuc
            };

            dailyChecklist.Add(item);
        }
        ViewBag.DailyChecklist = dailyChecklist;

        var activeLoIds = loList.Select(l => l.LoId).ToList();
        ViewBag.TongLoTheoDoi = loList.Count;
        ViewBag.SoLoHoanThanhChecklist = completedBatchCount;
        ViewBag.SoPhieuChoDuyet = await _context.PhieuNghiepVus
            .CountAsync(p => activeLoIds.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

        var yesterday = today.AddDays(-1);
        var periods = await LoadPeriodsAsync(loList, today);
        var closedDates = (await _context.NhatKyNgays.AsNoTracking()
            .Where(n => activeLoIds.Contains(n.LoId) && n.Ngay < today && n.ChotLuc != null)
            .Select(n => new { n.LoId, n.Ngay }).ToListAsync()).ToLookup(n => n.LoId, n => n.Ngay);
        ViewBag.OverdueCount = periods.Sum(p =>
            ((p.End < today ? p.End : yesterday) - p.Start).Days + 1 -
            closedDates[p.Batch.LoId].Count(d => d >= p.Start && d <= p.End));
        var unclosedYesterdayNhatKys = await _context.NhatKyNgays
            .Include(n => n.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Where(n => activeLoIds.Contains(n.LoId) && n.Ngay == yesterday && n.ChotLuc == null)
            .ToListAsync();
        ViewBag.UnclosedYesterdayNhatKys = unclosedYesterdayNhatKys;

        bool autoOpenHistory = string.Equals(tab, "history", StringComparison.OrdinalIgnoreCase)
            || (explicitLoId && unclosedYesterdayNhatKys.Any(n => n.LoId == loId.Value));
        ViewBag.ActiveTab = autoOpenHistory ? "history" : "checklist";

        if (isApprovalsTab) return View(Array.Empty<NhatKyNgayViewModel>());

        // Tải lịch sử nhật ký của lô được chọn
        var rawNhatKys = await _context.NhatKyNgays
            .Include(n => n.NguoiChot)
            .Include(n => n.LoNuoi)
                .ThenInclude(l => l!.Chuongs)
            .Where(n => n.LoId == loId.Value)
            .OrderByDescending(n => n.Ngay)
            .Take(30)
            .ToListAsync();

        var nhatKyDates = rawNhatKys.Select(n => n.Ngay).ToList();
        var ticketsInSelectedLo = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == loId.Value && (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam || c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet || c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat))) && p.TrangThai != TrangThaiPhieuConstants.Huy)
            .ToListAsync();

        var nhatKys = rawNhatKys.Select(n =>
        {
            var nextD = n.Ngay.AddDays(1);
            var dayCamTickets = ticketsInSelectedLo
                .Where(p => p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam && (c.SoKg ?? 0) > 0 && c.PhatSinhLuc >= n.Ngay && c.PhatSinhLuc < nextD))
                .ToList();
            var dayDraftTicket = ticketsInSelectedLo
                .Where(p => p.TrangThai == TrangThaiPhieuConstants.Nhap &&
                            ((p.ChiTietGhiNhans.Any() && p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= n.Ngay && c.PhatSinhLuc < nextD)) ||
                             (!p.ChiTietGhiNhans.Any() && p.TaoLuc >= n.Ngay && p.TaoLuc < nextD)))
                .OrderByDescending(p => p.TaoLuc)
                .FirstOrDefault();
            var pendingCamTicket = dayCamTickets
                .Where(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
                .OrderByDescending(p => p.TaoLuc)
                .FirstOrDefault();

            return new NhatKyNgayViewModel
            {
                NhatKyId = n.NhatKyId,
                LoId = n.LoId,
                MaLo = n.LoNuoi != null ? n.LoNuoi.MaLo : "",
                TenChuong = n.LoNuoi?.TenCacChuong ?? "",
                Ngay = n.Ngay,
                DaKiemTraCam = n.DaKiemTraCam,
                DaKiemTraChet = n.DaKiemTraChet,
                DaKiemTraQuanSat = n.DaKiemTraQuanSat,
                NguoiChot = n.NguoiChot != null ? (!string.IsNullOrEmpty(n.NguoiChot.HoTen) ? n.NguoiChot.HoTen : n.NguoiChot.UserName) : "",
                ChotLuc = n.ChotLuc,
                GhiChu = n.GhiChu,
                CoPhieuCamChoDuyet = pendingCamTicket != null,
                PhieuCamChoDuyetId = pendingCamTicket?.PhieuId,
                CoPhieuCamChinhThuc = dayCamTickets.Any(p => p.TrangThai == TrangThaiPhieuConstants.ChinhThuc),
                CoPhieuCamNhap = dayDraftTicket != null,
                PhieuCamNhapId = dayDraftTicket?.PhieuId
            };
        }).ToList();

        return View(nhatKys);
    }

    private async Task<LichSuPhieuViewModel> LoadApprovalHistoryAsync(long? loId, LichSuPhieuFilter filter)
    {
        var batches = await _context.LoNuois.AsNoTracking().OrderBy(l => l.MaLo)
            .Select(l => new PeriodLockBatch(l.LoId, l.MaLo)).ToListAsync();

        var logged = _context.LichSuXuLys.AsNoTracking()
            .Where(l => l.HanhDong == LichSuHanhDongConstants.PheDuyet && l.Phieu != null)
            .Select(l => new
            {
                EventId = l.LichSuId,
                PhieuId = l.PhieuId!.Value,
                l.Phieu!.MaPhieu,
                l.Phieu.LoId,
                l.Phieu.LoNuoi!.MaLo,
                l.Phieu.LoaiPhieu,
                l.Phieu.TrangThai,
                ApproverName = l.NguoiDung!.HoTen,
                ApproverUserName = l.NguoiDung.UserName,
                ApprovedAt = l.ThoiDiem
            });

        // Some direct confirmations saved the approver on the ticket without a separate approval log.
        var direct = _context.PhieuNghiepVus.AsNoTracking()
            .Where(p => p.XacNhanLuc.HasValue && p.NguoiXacNhanId != null &&
                !p.LichSuXuLys.Any(l => l.HanhDong == LichSuHanhDongConstants.PheDuyet))
            .Select(p => new
            {
                EventId = -p.PhieuId,
                p.PhieuId,
                p.MaPhieu,
                p.LoId,
                p.LoNuoi!.MaLo,
                p.LoaiPhieu,
                p.TrangThai,
                ApproverName = p.NguoiXacNhan!.HoTen,
                ApproverUserName = p.NguoiXacNhan.UserName,
                ApprovedAt = p.XacNhanLuc!.Value
            });

        var query = logged.Concat(direct);
        if (loId.HasValue) query = query.Where(l => l.LoId == loId.Value);
        if (!string.IsNullOrWhiteSpace(filter.TicketType))
            query = query.Where(l => l.LoaiPhieu == filter.TicketType);
        if (filter.FromDate is { } fromDate)
        {
            var start = fromDate.ToDateTime(TimeOnly.MinValue);
            query = query.Where(l => l.ApprovedAt >= start);
        }
        if (filter.ToDate is { } toDate && toDate < DateOnly.MaxValue)
        {
            var end = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(l => l.ApprovedAt < end);
        }

        const int pageSize = 25;
        var total = await query.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var page = Math.Clamp(filter.PageNumber, 1, pageCount);
        var items = await query.OrderByDescending(l => l.ApprovedAt).ThenByDescending(l => l.EventId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(l => new LichSuPhieuItem(l.PhieuId, l.MaPhieu, l.MaLo, l.LoaiPhieu,
                l.ApproverName != "" ? l.ApproverName : l.ApproverUserName ?? "", l.ApprovedAt, l.TrangThai))
            .ToListAsync();

        return new LichSuPhieuViewModel(items, batches, loId, filter, page, pageCount, total);
    }

    // POST: NhatKyNgay/XacNhanKiemTra
    // Phân biệt rõ: "Chưa ghi" với "Đã kiểm tra không có phát sinh" (không tự biến dữ liệu thiếu thành 0)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> XacNhanKiemTra(long nhatKyId, string loaiKiemTra)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var nhatKy = await _context.NhatKyNgays.FindAsync(nhatKyId);
        if (nhatKy == null) return NotFound();

        var canManage = await _authService.CanManageLoAsync(User, nhatKy.LoId);
        if (!canManage) return Forbid();

        if (nhatKy.ChotLuc.HasValue)
        {
            TempData["ErrorMessage"] = "Ngày này đã được chốt, không thể thay đổi cờ kiểm tra.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }

        string tenNguoi = !string.IsNullOrEmpty(user.HoTen) ? user.HoTen : (user.UserName ?? "Người dùng");
        var now = DateTime.Now;

        switch (loaiKiemTra.ToUpper())
        {
            case "CHET":
                nhatKy.DaKiemTraChet = true;
                nhatKy.GhiChu = string.IsNullOrEmpty(nhatKy.GhiChu)
                    ? $"[Đã kiểm tra ô chuồng lúc {now:HH:mm dd/MM}: Không phát sinh heo chết - {tenNguoi}]"
                    : $"{nhatKy.GhiChu} | [Đã kiểm tra: Không phát sinh chết - {tenNguoi}]";
                break;
            case "CAM":
                var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
                var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
                var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

                // Nghiệp vụ Mục 9: Chặn NHANVIEN tích khống kiểm tra cám khi chưa có phiếu CHAM_SOC được duyệt chính thức
                if (isNhanVien && !isQuanLy && !isChuTrai)
                {
                    var nextDay = nhatKy.Ngay.Date.AddDays(1);
                    bool hasApprovedCam = await _context.PhieuNghiepVus
                        .AnyAsync(p => p.LoId == nhatKy.LoId &&
                                       (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam || c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet || c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat))) &&
                                       p.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                                       p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                                                                  (c.SoKg ?? 0) > 0 &&
                                                                  c.PhatSinhLuc >= nhatKy.Ngay.Date &&
                                                                  c.PhatSinhLuc < nextDay));
                    if (!hasApprovedCam)
                    {
                        TempData["ErrorMessage"] = "Không thể xác nhận kiểm tra cám: Nhân viên chỉ được xác nhận khi đã có phiếu Chăm sóc (ghi nhận cấp cám) được phê duyệt chính thức trong ngày. Vui lòng lập phiếu chăm sóc để quản lý duyệt trước.";
                        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
                    }
                }

                nhatKy.DaKiemTraCam = true;
                nhatKy.GhiChu = string.IsNullOrEmpty(nhatKy.GhiChu)
                    ? $"[Đã kiểm tra cấp cám lúc {now:HH:mm dd/MM} - {tenNguoi}]"
                    : $"{nhatKy.GhiChu} | [Đã kiểm tra cám - {tenNguoi}]";
                break;
            case "QUANSAT":
                nhatKy.DaKiemTraQuanSat = true;
                nhatKy.GhiChu = string.IsNullOrEmpty(nhatKy.GhiChu)
                    ? $"[Đã quan sát lâm sàng lúc {now:HH:mm dd/MM}: Đàn heo sinh hoạt bình thường - {tenNguoi}]"
                    : $"{nhatKy.GhiChu} | [Quan sát: Bình thường - {tenNguoi}]";
                break;
        }

        if (nhatKy.GhiChu?.Length > 1000) nhatKy.GhiChu = nhatKy.GhiChu[..1000];

        var checkLabel = loaiKiemTra.ToUpperInvariant() switch
        {
            "CHET" => "kiểm tra heo chết (0 chết)",
            "CAM" => "kiểm tra cấp cám",
            "QUANSAT" => "quan sát sức khỏe (bình thường)",
            _ => $"kiểm tra {loaiKiemTra}"
        };

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.CapNhat,
            $"Xác nhận {checkLabel} ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}.");

        try
        {
            await _context.SaveChangesAsync();
            await NotifyDailyJournalAsync(nhatKy.LoId, user.Id, "APPROVED",
                "Cập nhật kiểm tra ca trực",
                $"{tenNguoi} vừa xác nhận {checkLabel} ngày {nhatKy.Ngay:dd/MM/yyyy}.");
            TempData["SuccessMessage"] = $"Đã cập nhật trạng thái kiểm tra {loaiKiemTra} thành công cho ngày {nhatKy.Ngay:dd/MM/yyyy}.";
        }
        catch (PeriodLockedException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
    }

    // POST: NhatKyNgay/ChotNgay/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChotNgay(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid(); // Chỉ Quản lý hoặc Chủ trại mới có quyền chốt ngày

        var nhatKy = await _context.NhatKyNgays.FindAsync(id);
        if (nhatKy == null) return NotFound();

        var canManage = await _authService.CanManageLoAsync(User, nhatKy.LoId);
        if (!canManage) return Forbid();

        using var dayTransaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlRawAsync("SELECT LoId FROM LoNuoi WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", nhatKy.LoId);
        await _context.Entry(nhatKy).ReloadAsync();
        if (nhatKy.ChotLuc.HasValue) return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        var nextDay = nhatKy.Ngay.AddDays(1);
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == nhatKy.LoId &&
            (p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai) &&
            p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= nhatKy.Ngay && c.PhatSinhLuc < nextDay)))
        {
            TempData["ErrorMessage"] = "Còn phiếu chờ xác nhận hoặc bị trả lại trong ngày. Vui lòng xử lý trước khi chốt.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }

        var prevDay = nhatKy.Ngay.Date.AddDays(-1);
        bool prevDayUnclosed = await _context.NhatKyNgays.AnyAsync(n => n.LoId == nhatKy.LoId && n.Ngay == prevDay && n.ChotLuc == null);
        if (prevDayUnclosed)
        {
            TempData["ErrorMessage"] = $"Không thể chốt ngày {nhatKy.Ngay:dd/MM/yyyy} vì nhật ký ngày trước ({prevDay:dd/MM/yyyy}) chưa được chốt.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }

        // Kiểm tra điều kiện chốt: Cả 3 cờ kiểm tra phải hoàn tất
        if (!nhatKy.DaKiemTraCam || !nhatKy.DaKiemTraChet || !nhatKy.DaKiemTraQuanSat)
        {
            TempData["ErrorMessage"] = "Không thể chốt ngày vì chưa kiểm tra đầy đủ cả 3 nội dung: Cám cấp, Heo chết và Quan sát sức khỏe.";
            return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
        }

        nhatKy.NguoiChotId = user.Id;
        nhatKy.ChotLuc = DateTime.Now;

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.ChotNgay,
            $"Chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}.");

        await _context.SaveChangesAsync();
        await dayTransaction.CommitAsync();

        var closerName = !string.IsNullOrEmpty(user.HoTen) ? user.HoTen : (user.UserName ?? "Quản lý");
        await NotifyDailyJournalAsync(nhatKy.LoId, user.Id, "APPROVED",
            "Đã chốt ca trực ngày",
            $"{closerName} vừa chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy}.");

        TempData["SuccessMessage"] = $"Đã chốt hoàn tất nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy}.";
        return RedirectToAction(nameof(Index), new { loId = nhatKy.LoId, tab = nhatKy.Ngay.Date < DateTime.Today ? "history" : null });
    }

    // POST: NhatKyNgay/ChotNhanhTatCa (Chốt nhanh tất cả lô đủ điều kiện hôm nay)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChotNhanhTatCa()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
        var now = DateTime.Now;
        var eligibleBatches = _context.LoNuois.Where(l => l.DangHoatDong && permittedLoIds.Contains(l.LoId));
        if (!isChuTrai)
        {
            eligibleBatches = eligibleBatches.Where(l => _context.PhanCongs.Any(p =>
                p.LoId == l.LoId && p.NguoiDungId == user.Id && p.TuLuc <= now &&
                (p.DenLuc == null || p.DenLuc > now)));
        }

        var activeBatches = await eligibleBatches
            .Select(l => new { l.LoId, l.MaLo })
            .ToListAsync();

        var today = now.Date;
        var tomorrow = today.AddDays(1);
        var batchIds = activeBatches.Select(b => b.LoId).ToList();
        var journals = await _context.NhatKyNgays
            .Where(n => batchIds.Contains(n.LoId) && n.Ngay == today)
            .ToDictionaryAsync(n => n.LoId);
        var pendingBatchIds = await _context.PhieuNghiepVus
            .Where(p => batchIds.Contains(p.LoId) &&
                p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan &&
                p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= today && c.PhatSinhLuc < tomorrow))
            .Select(p => p.LoId).Distinct().ToListAsync();
        var pendingBatches = pendingBatchIds.ToHashSet();
        int closedCount = 0;
        var skippedReasons = new List<string>();

        foreach (var batch in activeBatches)
        {
            if (!journals.TryGetValue(batch.LoId, out var nhatKy))
            {
                skippedReasons.Add($"{batch.MaLo}: chưa có ghi nhận hôm nay");
                continue;
            }
            if (nhatKy.ChotLuc.HasValue) continue;

            if (pendingBatches.Contains(batch.LoId))
            {
                skippedReasons.Add($"{batch.MaLo}: còn phiếu chờ duyệt");
                continue;
            }

            if (!nhatKy.DaKiemTraCam || !nhatKy.DaKiemTraChet || !nhatKy.DaKiemTraQuanSat)
            {
                var missing = new List<string>();
                if (!nhatKy.DaKiemTraCam) missing.Add("Cám");
                if (!nhatKy.DaKiemTraChet) missing.Add("Chết");
                if (!nhatKy.DaKiemTraQuanSat) missing.Add("Quan sát");
                skippedReasons.Add($"{batch.MaLo}: thiếu {string.Join(", ", missing)}");
                continue;
            }

            nhatKy.NguoiChotId = user.Id;
            nhatKy.ChotLuc = DateTime.Now;
            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.ChotNgay,
                $"Chốt nhanh hàng loạt nhật ký ngày {today:dd/MM/yyyy} cho lô {batch.MaLo}.");
            closedCount++;
        }

        if (closedCount > 0)
        {
            await _context.SaveChangesAsync();
            var closerName = !string.IsNullOrEmpty(user.HoTen) ? user.HoTen : (user.UserName ?? "Quản lý");
            foreach (var closedBatch in activeBatches.Where(b => journals.TryGetValue(b.LoId, out var j) && j.ChotLuc.HasValue))
            {
                await NotifyDailyJournalAsync(closedBatch.LoId, user.Id, "APPROVED",
                    "Đã chốt nhanh ca trực",
                    $"{closerName} vừa chốt nhật ký ngày {today:dd/MM/yyyy} cho lô {closedBatch.MaLo}.");
            }
            TempData["SuccessMessage"] = $"Đã chốt nhanh thành công {closedCount} lô đủ điều kiện hôm nay ({today:dd/MM/yyyy}).";
        }
        else
        {
            TempData["ErrorMessage"] = "Chưa có lô nào đủ điều kiện chốt nhanh hôm nay.";
        }

        if (skippedReasons.Count > 0)
        {
            TempData["WarningMessage"] = "Các lô chưa chốt được (do thiếu dữ liệu hoặc còn phiếu chờ duyệt): " + string.Join("; ", skippedReasons.Take(6)) + (skippedReasons.Count > 6 ? "..." : "");
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: NhatKyNgay/ChotBuThuCong/5 (Chốt bù thủ công cho ngày quá khứ bị quên chốt)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChotBuThuCong(long id, string? lyDo, long? loId = null,
        DateTime? ngay = null, string? returnUrl = null, bool confirmed = false)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        if (id > 0)
            loId = await _context.NhatKyNgays.Where(n => n.NhatKyId == id).Select(n => (long?)n.LoId).SingleOrDefaultAsync();
        if (!loId.HasValue) return NotFound();
        if (!await _authService.CanManageLoAsync(User, loId.Value)) return Forbid();
        IActionResult Back() => Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) :
            RedirectToAction(nameof(Index), new { loId, tab = "history" });

        await using var tx = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId.Value}");
        var batch = await _context.LoNuois.AsNoTracking().SingleOrDefaultAsync(b => b.LoId == loId.Value);
        if (batch == null) return NotFound();
        var nhatKy = id > 0 ? await _context.NhatKyNgays.FindAsync(id) : null;
        if (id > 0 && (nhatKy == null || nhatKy.LoId != batch.LoId)) return NotFound();
        var day = nhatKy?.Ngay.Date ?? ngay?.Date;
        if (!day.HasValue || day >= DateTime.Today)
        {
            TempData["ErrorMessage"] = "Chốt bù thủ công chỉ áp dụng cho các ngày quá khứ trước hôm nay.";
            return Back();
        }
        if (!batch.DangHoatDong || !(await LoadPeriodsAsync([batch], DateTime.Today))
            .Any(p => day >= p.Start && day <= p.End))
        {
            TempData["ErrorMessage"] = "Lô đã kết thúc hoặc ngày đã chọn nằm ngoài thời gian nuôi.";
            return Back();
        }
        if (nhatKy == null)
        {
            if (!confirmed || id != 0) return BadRequest();
            if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == batch.LoId && n.Ngay == day))
            {
                TempData["WarningMessage"] = "Ngày này đã có nhật ký. Hãy kiểm tra lại trước khi chốt.";
                return Back();
            }
            nhatKy = new NhatKyNgay { LoId = batch.LoId, Ngay = day.Value };
            _context.NhatKyNgays.Add(nhatKy);
        }

        if (nhatKy.ChotLuc.HasValue)
        {
            return Back();
        }

        var nextDay = nhatKy.Ngay.Date.AddDays(1);
        if (await _context.PhieuNghiepVus.AnyAsync(p =>
            p.LoId == nhatKy.LoId &&
            p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan &&
            (p.ChiTietGhiNhans.Any(c => c.PhatSinhLuc >= nhatKy.Ngay.Date && c.PhatSinhLuc < nextDay) ||
             (!p.ChiTietGhiNhans.Any() && p.TaoLuc >= nhatKy.Ngay && p.TaoLuc < nextDay))))
        {
            TempData["ErrorMessage"] = "Ngày này vẫn còn phiếu đang chờ duyệt. Vui lòng duyệt hoặc trả lại phiếu trước khi chốt bù.";
            return Back();
        }

        string tenNguoi = !string.IsNullOrEmpty(user.HoTen) ? user.HoTen : (user.UserName ?? "Quản lý");
        if (string.IsNullOrWhiteSpace(lyDo) || lyDo.Trim().Length > 500)
        {
            TempData["ErrorMessage"] = "Vui lòng nhập lý do chốt bù, tối đa 500 ký tự.";
            return Back();
        }

        string reasonClean = lyDo.Trim();
        var now = DateTime.Now;

        nhatKy.DaKiemTraCam = true;
        nhatKy.DaKiemTraChet = true;
        nhatKy.DaKiemTraQuanSat = true;
        nhatKy.NguoiChotId = user.Id;
        nhatKy.ChotLuc = now;
        nhatKy.GhiChu = string.IsNullOrWhiteSpace(nhatKy.GhiChu)
            ? $"[Chốt bù thủ công lúc {now:HH:mm dd/MM} bởi {tenNguoi}: {reasonClean}]"
            : $"{nhatKy.GhiChu} | [Chốt bù thủ công lúc {now:HH:mm dd/MM}: {reasonClean}]";
        if (nhatKy.GhiChu.Length > 1000) nhatKy.GhiChu = nhatKy.GhiChu[^1000..];

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.ChotNgay,
            $"Chốt bù thủ công nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}. Lý do: {reasonClean}");

        try
        {
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            await NotifyDailyJournalAsync(nhatKy.LoId, user.Id, "APPROVED",
                "Đã chốt bù nhật ký ngày",
                $"{tenNguoi} vừa chốt bù thủ công ngày {nhatKy.Ngay:dd/MM/yyyy}.");
            TempData["SuccessMessage"] = $"Đã chốt bù thủ công hoàn tất cho ngày {nhatKy.Ngay:dd/MM/yyyy}.";
        }
        catch (PeriodLockedException ex) { TempData["ErrorMessage"] = ex.Message; }

        return Back();
    }

    // POST: NhatKyNgay/BoChotNgay/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BoChotNgay(long id, string? lyDo, string? returnUrl = null)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid();

        var nhatKy = await _context.NhatKyNgays.FindAsync(id);
        if (nhatKy == null) return NotFound();

        var canManage = await _authService.CanManageLoAsync(User, nhatKy.LoId);
        if (!canManage) return Forbid();

        IActionResult RedirectBack(long loId, DateTime ngay) =>
            !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction(nameof(Index), new { loId, tab = ngay.Date < DateTime.Today ? "history" : null });

        if (nhatKy.ChotLuc.HasValue && (DateTime.Now - nhatKy.ChotLuc.Value).TotalHours > 48 && !isChuTrai)
        {
            TempData["ErrorMessage"] = $"Nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} đã chốt quá 48 giờ. Chỉ Chủ trang trại mới có quyền mở khóa lại.";
            return RedirectBack(nhatKy.LoId, nhatKy.Ngay);
        }

        if (!nhatKy.ChotLuc.HasValue || string.IsNullOrWhiteSpace(lyDo) || lyDo.Trim().Length > 500)
        {
            TempData["ErrorMessage"] = !nhatKy.ChotLuc.HasValue
                ? "Nhật ký này chưa chốt."
                : "Vui lòng nhập lý do bỏ chốt, tối đa 500 ký tự.";
            return RedirectBack(nhatKy.LoId, nhatKy.Ngay);
        }

        string reasonClean = lyDo.Trim();
        string reopenerName = !string.IsNullOrEmpty(user.HoTen) ? user.HoTen : (user.UserName ?? "Quản lý");
        var reopenAt = DateTime.Now;
        nhatKy.NguoiChotId = null;
        nhatKy.ChotLuc = null;
        nhatKy.GhiChu = string.IsNullOrWhiteSpace(nhatKy.GhiChu)
            ? $"[Mở lại ngày lúc {reopenAt:HH:mm dd/MM} bởi {reopenerName}: {reasonClean}]"
            : $"{nhatKy.GhiChu} | [Mở lại ngày lúc {reopenAt:HH:mm dd/MM} bởi {reopenerName}: {reasonClean}]";
        if (nhatKy.GhiChu.Length > 1000) nhatKy.GhiChu = nhatKy.GhiChu[..1000];

        await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.BoChotNgay,
            $"Mở lại trạng thái chưa chốt nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy} cho lô ID #{nhatKy.LoId}. Lý do: {reasonClean}");

        try
        {
            await _context.SaveChangesAsync();
            await NotifyDailyJournalAsync(nhatKy.LoId, user.Id, "RETURNED",
                "Đã mở lại nhật ký ngày",
                $"{reopenerName} vừa mở lại nhật ký ngày {nhatKy.Ngay:dd/MM/yyyy}. Lý do: {reasonClean}");
            TempData["SuccessMessage"] = $"Đã mở lại trạng thái chưa chốt cho ngày {nhatKy.Ngay:dd/MM/yyyy}.";
        }
        catch (PeriodLockedException ex) { TempData["ErrorMessage"] = ex.Message; }

        return RedirectBack(nhatKy.LoId, nhatKy.Ngay);
    }
}
