using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public partial class PhieuNghiepVuController : Controller
{
    private static readonly string[] StaffRestrictedTicketTypes =
        [LoaiPhieuConstants.MoLo, LoaiPhieuConstants.XuatBan, LoaiPhieuConstants.DieuChinh,
         LoaiPhieuConstants.KetThucLo, LoaiPhieuConstants.MoLaiLo];

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISoPhatSinhService _soPhatSinhService;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ILivestockMetricService _metricService;
    private readonly IFeedQuotaService _feedQuotaService;

    public PhieuNghiepVuController(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager,
        ISoPhatSinhService soPhatSinhService,
        ILivestockAuthorizationService authService,
        ILivestockMetricService metricService,
        IFeedQuotaService feedQuotaService)
    {
        _context = context;
        _userManager = userManager;
        _soPhatSinhService = soPhatSinhService;
        _authService = authService;
        _metricService = metricService;
        _feedQuotaService = feedQuotaService;
    }

    // GET: PhieuNghiepVu
    public async Task<IActionResult> Index(long? loId, string? loaiPhieu, string? trangThai)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Kiểm tra URL trực tiếp nếu có loId
        if (loId.HasValue)
        {
            var canAccess = await _authService.CanAccessLoAsync(User, loId.Value);
            if (!canAccess) return Forbid();
        }

        IQueryable<PhieuNghiepVu> query = _context.PhieuNghiepVus
            .Include(p => p.LoNuoi)
                .ThenInclude(l => l!.Chuongs)
            .Include(p => p.NguoiLap)
            .Include(p => p.NguoiXacNhan)
            .Include(p => p.ChiTietGhiNhans);

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(p => permittedLoIds.Contains(p.LoId) || p.NguoiLapId == user.Id);
        }

        if (isNhanVien && !isQuanLy && !isChuTrai)
            query = query.Where(p => !StaffRestrictedTicketTypes.Contains(p.LoaiPhieu));

        if (loId.HasValue)
        {
            query = query.Where(p => p.LoId == loId.Value);
        }
        if (!string.IsNullOrEmpty(loaiPhieu))
        {
            query = query.Where(p => p.LoaiPhieu == loaiPhieu);
        }
        if (!string.IsNullOrEmpty(trangThai))
        {
            query = query.Where(p => p.TrangThai == trangThai);
        }

        var phieus = await query
            .OrderByDescending(p => p.TaoLuc)
            .Select(p => new PhieuNghiepVuListViewModel
            {
                PhieuId = p.PhieuId,
                MaPhieu = p.MaPhieu,
                LoId = p.LoId,
                MaLo = p.LoNuoi != null ? p.LoNuoi.MaLo : "",
                TenChuong = p.LoNuoi == null ? "" : string.Join(", ", p.LoNuoi.Chuongs.OrderBy(c => c.MaChuong).Select(c => c.TenChuong).ToList()),
                LoaiPhieu = p.LoaiPhieu,
                TrangThai = p.TrangThai,
                TaoLuc = p.TaoLuc,
                NguoiLapId = p.NguoiLapId,
                NguoiLap = p.NguoiLap != null ? (!string.IsNullOrEmpty(p.NguoiLap.HoTen) ? p.NguoiLap.HoTen : p.NguoiLap.UserName ?? "") : "",
                NguoiXacNhan = p.NguoiXacNhan != null ? (!string.IsNullOrEmpty(p.NguoiXacNhan.HoTen) ? p.NguoiXacNhan.HoTen : p.NguoiXacNhan.UserName ?? "") : "",
                XacNhanLuc = p.XacNhanLuc,
                GhiChu = p.GhiChu,
                BenNhan = p.BenNhan,
                SoChungTu = p.SoChungTu,
                DuKienLuc = p.DuKienLuc,
                SoLuongChiTiet = p.ChiTietGhiNhans.Count
            })
            .ToListAsync();

        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsNhanVien = isNhanVien && !isQuanLy && !isChuTrai;
        ViewBag.CurrentUserId = user.Id;
        ViewBag.LoId = loId;
        ViewBag.LoaiPhieu = loaiPhieu;
        ViewBag.TrangThai = trangThai;

        return View("Index", phieus);
    }

    // GET: PhieuNghiepVu/PendingApproval (Danh sách chờ xác nhận)
    public async Task<IActionResult> PendingApproval(long? loId, string? loaiPhieu = null)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid(); // Nhân viên không có quyền duyệt phiếu

        return await Index(loId, loaiPhieu, TrangThaiPhieuConstants.ChoXacNhan);
    }

    // GET: PhieuNghiepVu/Details/5
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi)
                .ThenInclude(l => l!.Chuongs)
            .Include(p => p.NguoiLap)
            .Include(p => p.NguoiXacNhan)
            .Include(p => p.ChiTietGhiNhans)
            .Include(p => p.LichSuXuLys)
                .ThenInclude(ls => ls.NguoiDung)
            .FirstOrDefaultAsync(p => p.PhieuId == id);

        if (phieu == null) return NotFound();

        // Kiểm tra quyền xem lô
        var canAccess = await _authService.CanAccessLoAsync(User, phieu.LoId);
        var user = await _userManager.GetUserAsync(User);
        if (!canAccess && phieu.NguoiLapId != user?.Id)
        {
            return Forbid();
        }

        var isChuTrai = user != null && await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = user != null && await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = user != null && await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Nhân viên không được phép xem các phiếu tài chính/điều chỉnh nhạy cảm (Mở lô, Xuất bán, Điều chỉnh)
        if (isNhanVien && !isQuanLy && !isChuTrai && StaffRestrictedTicketTypes.Contains(phieu.LoaiPhieu))
        {
            return Forbid();
        }
        if (LoaiPhieuConstants.IsLifecycle(phieu.LoaiPhieu))
        {
            if ((!isChuTrai && !isQuanLy) || !canAccess) return Forbid();
            return RedirectToAction("Details", "LoNuoi", new { id = phieu.LoId }, "lifecycle");
        }

        // Tìm lý do từ chối nếu có
        string? lyDoTuChoi = null;
        if (phieu.TrangThai == TrangThaiPhieuConstants.TraLai)
        {
            var rejectLog = phieu.LichSuXuLys
                .OrderByDescending(l => l.ThoiDiem)
                .FirstOrDefault(l => l.HanhDong == LichSuHanhDongConstants.TraLai);
            if (rejectLog != null && !string.IsNullOrWhiteSpace(rejectLog.NoiDung))
            {
                var prefix = "Lý do: ";
                var idx = rejectLog.NoiDung.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
                lyDoTuChoi = idx >= 0 ? rejectLog.NoiDung.Substring(idx + prefix.Length).Trim() : rejectLog.NoiDung;
            }
            if (string.IsNullOrWhiteSpace(lyDoTuChoi) && !string.IsNullOrWhiteSpace(phieu.GhiChu) && phieu.GhiChu.Contains("[Trả lại:"))
            {
                var start = phieu.GhiChu.IndexOf("[Trả lại:");
                var end = phieu.GhiChu.IndexOf("]", start);
                if (end > start)
                {
                    lyDoTuChoi = phieu.GhiChu.Substring(start + 9, end - (start + 9)).Trim();
                }
            }
        }

        // Tính trọng lượng bình quân (cho phiếu Cân mẫu, Mở đàn, hoặc Xuất bán)
        decimal? trongLuongBinhQuan = null;
        var firstDetail = phieu.ChiTietGhiNhans.FirstOrDefault();
        if (firstDetail != null && firstDetail.SoCon.HasValue && firstDetail.SoCon.Value > 0 && firstDetail.SoKg.HasValue && firstDetail.SoKg.Value > 0)
        {
            trongLuongBinhQuan = Math.Round(firstDetail.SoKg.Value / firstDetail.SoCon.Value, 2);
        }

        var viewModel = new PhieuNghiepVuDetailViewModel
        {
            PhieuId = phieu.PhieuId,
            MaPhieu = phieu.MaPhieu,
            LoId = phieu.LoId,
            MaLo = phieu.LoNuoi?.MaLo ?? "",
            TenChuong = phieu.LoNuoi?.TenCacChuong ?? "",
            LoaiPhieu = phieu.LoaiPhieu,
            TrangThai = phieu.TrangThai,
            TaoLuc = phieu.TaoLuc,
            NguoiLapId = phieu.NguoiLapId,
            NguoiLap = phieu.NguoiLap != null ? (!string.IsNullOrEmpty(phieu.NguoiLap.HoTen) ? phieu.NguoiLap.HoTen : phieu.NguoiLap.UserName ?? "") : "",
            NguoiXacNhan = phieu.NguoiXacNhan != null ? (!string.IsNullOrEmpty(phieu.NguoiXacNhan.HoTen) ? phieu.NguoiXacNhan.HoTen : phieu.NguoiXacNhan.UserName ?? "") : "",
            XacNhanLuc = phieu.XacNhanLuc,
            GhiChu = phieu.GhiChu,
            BenNhan = phieu.BenNhan,
            SoChungTu = phieu.SoChungTu,
            DuKienLuc = phieu.DuKienLuc,
            PhuongPhap = phieu.PhuongPhap,
            LyDoTuChoi = lyDoTuChoi,
            TrongLuongBinhQuan = trongLuongBinhQuan,
            SucChuaTaiMo = phieu.SucChuaTaiMo,
            RowVersionBase64 = phieu.RowVersion != null ? Convert.ToBase64String(phieu.RowVersion) : null,
            RequestKey = phieu.RequestKey,
            ChiTiets = phieu.ChiTietGhiNhans.OrderBy(c => c.STT).Select(c => new ChiTietGhiNhanItemViewModel
            {
                ChiTietId = c.ChiTietId,
                STT = c.STT,
                LoaiGhiNhan = c.LoaiGhiNhan,
                PhatSinhLuc = c.PhatSinhLuc,
                SoCon = c.SoCon,
                SoKg = c.SoKg,
                NoiDung = c.NoiDung
            }).ToList(),
            LichSus = phieu.LichSuXuLys.OrderByDescending(l => l.ThoiDiem).Select(l => new LichSuXuLyItemViewModel
            {
                LichSuId = l.LichSuId,
                TenNguoiDung = l.NguoiDung != null ? (!string.IsNullOrEmpty(l.NguoiDung.HoTen) ? l.NguoiDung.HoTen : l.NguoiDung.UserName ?? "") : "Hệ thống",
                ThoiDiem = l.ThoiDiem,
                HanhDong = l.HanhDong,
                NoiDung = l.NoiDung
            }).ToList()
        };

        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsNhanVien = isNhanVien;
        ViewBag.CurrentUserId = user?.Id;
        await LoadAttachmentsAsync(phieu, canAccess, isChuTrai || isQuanLy, isNhanVien, user?.Id);

        if (isChuTrai || isQuanLy)
        {
            int currentStock = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);
            var openedAt = await TicketSemantics.OpeningAtAsync(_context, phieu.LoId);
            int ageDays = _metricService.CalculateAgeInDays(openedAt ?? phieu.LoNuoi?.NgayTao ?? DateTime.Today, DateTime.Today);
            decimal suggestedFeedKg = _metricService.CalculateSuggestedDailyFeedKg(currentStock, ageDays);

            ViewBag.CurrentStock = currentStock;
            ViewBag.BatchAgeDays = ageDays;
            ViewBag.SuggestedDailyFeedKg = suggestedFeedKg;
            ViewBag.CreatorIsManager = phieu.NguoiLap != null && await _userManager.IsInRoleAsync(phieu.NguoiLap, AppRoles.QuanLy);

            if (TicketSemantics.EffectiveKind(phieu) == LoaiPhieuConstants.CanMau && firstDetail?.SoCon > 0 && currentStock > 0)
            {
                ViewBag.SampleRatioPercent = Math.Round((decimal)firstDetail.SoCon.Value / currentStock * 100m, 1);
            }

            if (isChuTrai)
            {
                var mq = await _feedQuotaService.GetMonthlyQuotaAsync(phieu.LoId, DateTime.Today.Year, DateTime.Today.Month);
                decimal monthlyQuotaKg = mq != null ? mq.QuotaKg : _metricService.CalculateDefaultMonthlyQuotaKg(currentStock, ageDays);
                var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                decimal monthlyUsedKg = await _context.ChiTietGhiNhans.AsNoTracking()
                    .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                             && c.PhieuNghiepVu != null
                             && c.PhieuNghiepVu.LoId == phieu.LoId
                             && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                             && c.PhatSinhLuc >= monthStart)
                    .SumAsync(c => c.SoKg ?? 0m);

                ViewBag.MonthlyQuotaKg = monthlyQuotaKg;
                ViewBag.MonthlyFeedUsedKg = monthlyUsedKg;
            }
        }

        return View(viewModel);
    }

    // GET: PhieuNghiepVu/CreateMoLo
    public async Task<IActionResult> CreateMoLo(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (loId.HasValue && !await _authService.CanManageLoAsync(User, loId.Value)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid();

        ViewBag.LoList = await GetOpeningBatchOptionsAsync(isChuTrai);
        ViewBag.IsChuTrai = isChuTrai;
        var now = DateTime.Now;

        var model = new MoLoCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"ML-{now:yyyyMMddHHmmss}",
            PhatSinhLuc = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, now.Kind),
            RequestKey = Guid.NewGuid()
        };

        return View(model);
    }

    private async Task<List<MoLoBatchOption>> GetOpeningBatchOptionsAsync(bool isChuTrai)
    {
        var batches = _context.LoNuois.AsNoTracking()
            .Where(l => l.DangHoatDong && l.Chuongs.Any() && l.Chuongs.All(c => c.DangHoatDong))
            .Where(l => !l.PhieuNghiepVus.Any(p => p.TrangThai != TrangThaiPhieuConstants.Huy &&
                (p.LoaiPhieu == LoaiPhieuConstants.MoLo ||
                 (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh &&
                  p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)))));

        if (!isChuTrai)
        {
            var permitted = await _authService.GetPermittedLoIdsAsync(User);
            batches = batches.Where(l => permitted.Contains(l.LoId));
        }

        var orderedBatches = await batches.Include(l => l.Chuongs).OrderBy(l => l.MaLo).ToListAsync();
        return orderedBatches.Select(l => new MoLoBatchOption(l.LoId, l.MaLo, l.TenCacChuong, l.TongSucChua)).ToList();
    }

    // POST: PhieuNghiepVu/CreateMoLo
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMoLo(MoLoCreateViewModel model, string submitAction = "send")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid();

        // Chống gửi lặp bằng RequestKey
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.RequestKey == model.RequestKey))
        {
            TempData["ErrorMessage"] = "Yêu cầu này đã được gửi trước đó (trùng RequestKey).";
            return RedirectToAction(nameof(Index), new { loId = model.LoId });
        }

        var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            // Kiểm quyền trên lô
            if (!isChuTrai)
            {
                var canManage = await _authService.CanManageLoAsync(User, lo.LoId);
                if (!canManage) return Forbid();
            }

            if (!lo.DangHoatDong || (lo.Chuongs.Count == 0 || lo.Chuongs.Any(c => !c.DangHoatDong)))
                ModelState.AddModelError("LoId", "Hãy chọn lô và chuồng đang hoạt động.");

            // Quy tắc: Một lô chỉ mở đàn một lần
            var hasMoLo = await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == model.LoId && (p.LoaiPhieu == LoaiPhieuConstants.MoLo || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan))) && p.TrangThai != TrangThaiPhieuConstants.Huy);
            if (hasMoLo)
            {
                ModelState.AddModelError("LoId", "Lô nuôi này đã có phiếu mở đàn trong hệ thống.");
            }

            // Quy tắc: Số con dương, không vượt sức chứa chuồng
            if (model.SoLuongHeo <= 0)
            {
                ModelState.AddModelError("SoLuongHeo", "Số lượng heo mở đàn phải lớn hơn 0.");
            }
            else if (model.SoLuongHeo > lo.TongSucChua)
            {
                ModelState.AddModelError("SoLuongHeo", $"Số lượng nhập đàn ({model.SoLuongHeo} con) vượt quá tổng sức chứa của lô ({lo.TongSucChua} con).");
            }
        }

        if (await _context.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == model.MaPhieu.Trim()))
        {
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");
        }

        if (ModelState.IsValid && lo != null)
        {
            bool isDraft = submitAction == "draft";
            // Chỉ Chủ trại mới được phép chọn xác nhận chính thức ngay
            bool directConfirm = isChuTrai && !isDraft && (submitAction == "confirm" || model.XacNhanNgay);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Khóa hàng Lô nuôi ở mức SQL Server
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", lo.LoId);

                var capacity = await _context.LoNuois
                    .Where(l => l.LoId == lo.LoId && l.DangHoatDong && l.Chuongs.Any() && l.Chuongs.All(c => c.DangHoatDong))
                    .Select(l => (long?)l.Chuongs.Sum(c => (long)c.SucChua))
                    .SingleOrDefaultAsync();
                if (!capacity.HasValue || model.PhatSinhLuc > DateTime.Now)
                    throw new InvalidOperationException("Lô phải đang hoạt động và thời điểm mở đàn không được ở tương lai.");
                if (model.SoLuongHeo > capacity.Value)
                    throw new InvalidOperationException($"Sức chứa hiện tại của chuồng là {capacity.Value} con.");
                if (await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == lo.LoId && (p.LoaiPhieu == LoaiPhieuConstants.MoLo || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan))) && p.TrangThai != TrangThaiPhieuConstants.Huy))
                    throw new InvalidOperationException("Lô đã có phiếu mở đàn. Vui lòng tải lại danh sách.");
                var phieu = new PhieuNghiepVu
                {
                    MaPhieu = model.MaPhieu.Trim().ToUpper(),
                    LoId = model.LoId,
                    NguoiLapId = user.Id,
                    LoaiPhieu = LoaiPhieuConstants.MoLo,
                    TaoLuc = DateTime.Now,
                    TrangThai = isDraft ? TrangThaiPhieuConstants.Nhap : (directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan),
                    BenNhan = model.NguonGiong?.Trim(),
                    GhiChu = model.GhiChu?.Trim(),
                    SucChuaTaiMo = (int)Math.Min(capacity.Value, int.MaxValue),
                    RequestKey = model.RequestKey
                };

                if (directConfirm)
                {
                    phieu.NguoiXacNhanId = user.Id;
                    phieu.XacNhanLuc = DateTime.Now;
                }

                var chiTiet = new ChiTietGhiNhan
                {
                    STT = 1,
                    LoaiGhiNhan = LoaiGhiNhanConstants.MoDan,
                    PhatSinhLuc = model.PhatSinhLuc,
                    SoCon = model.SoLuongHeo,
                    SoKg = model.TongKhoiLuongKg,
                    NoiDung = $"Mở đàn ban đầu {model.SoLuongHeo} con{(model.TongKhoiLuongKg.HasValue ? $", tổng {model.TongKhoiLuongKg.Value:N1} kg (Bình quân {model.TrongLuongBinhQuan:N2} kg/con)" : "")}. {(string.IsNullOrWhiteSpace(model.NguonGiong) ? "" : $"Nguồn giống: {model.NguonGiong.Trim()}. ")}{model.GhiChu}".Trim()
                };
                phieu.ChiTietGhiNhans.Add(chiTiet);

                _context.PhieuNghiepVus.Add(phieu);
                await _context.SaveChangesAsync();

                // Ghi audit log
                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, 
                    directConfirm ? LichSuHanhDongConstants.PheDuyet : LichSuHanhDongConstants.TaoMoi,
                    directConfirm 
                        ? $"Chủ trại lập và xác nhận chính thức phiếu mở đàn {phieu.MaPhieu} ({model.SoLuongHeo} con)."
                        : $"Tạo phiếu mở đàn {phieu.MaPhieu} ({model.SoLuongHeo} con), chờ Chủ trại xác nhận.");

                // Nếu được duyệt chính thức -> ghi sổ phát sinh ngay trong cùng transaction
                if (directConfirm)
                {
                    var (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
                    if (!postOk)
                    {
                        throw new Exception(postErr ?? "Lỗi khi ghi Sổ phát sinh số đàn.");
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = isDraft 
                    ? $"Đã lưu nháp phiếu mở đàn {phieu.MaPhieu}."
                    : (directConfirm 
                        ? $"Đã lập và xác nhận chính thức phiếu mở đàn {phieu.MaPhieu}. Số đàn theo sổ tăng: +{model.SoLuongHeo} con."
                        : $"Đã gửi phiếu mở đàn {phieu.MaPhieu} ({model.SoLuongHeo} con) thành công. Phiếu đang ở trạng thái 'Chờ xác nhận' từ Quản lý / Chủ trang trại.");

                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi trong quá trình tạo phiếu mở đàn: " + ex.Message);
            }
        }

        ViewBag.LoList = await GetOpeningBatchOptionsAsync(isChuTrai);
        ViewBag.IsChuTrai = isChuTrai;
        return View(model);
    }

    // GET: PhieuNghiepVu/CreateChamSoc
    public async Task<IActionResult> CreateChamSoc(long? loId, DateTime? ngay = null)
    {
        if (loId.HasValue && !await _authService.CanManageLoAsync(User, loId.Value)) return Forbid();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Nạp tất cả các lô đang hoạt động trong phạm vi phân công
        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuongs).Where(l => l.DangHoatDong);

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.Select(l => new
        {
            l.LoId,
            l.NgayTao,
            TenHienThi = $"{l.MaLo} - Chuồng {l.TenCacChuong}"
        }).ToListAsync();

        if (!loId.HasValue && loList.Any())
        {
            loId = loList.First().LoId;
        }

        var batchIds = loList.Select(x => x.LoId).ToList();
        var batchStocks = await _soPhatSinhService.GetCurrentStocksAsync(batchIds);
        var monthQuotas = await _feedQuotaService.GetAllQuotasForMonthAsync(DateTime.Today.Year, DateTime.Today.Month);

        var todayStart = DateTime.Today;
        var tomorrowStart = todayStart.AddDays(1);
        var cutoff48h = DateTime.Now.AddHours(-48);

        var fedTodayByLo = batchIds.Count == 0
            ? new Dictionary<long, decimal>()
            : await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                         && c.PhieuNghiepVu != null
                         && batchIds.Contains(c.PhieuNghiepVu.LoId)
                         && (c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc || c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
                         && c.PhatSinhLuc >= todayStart && c.PhatSinhLuc < tomorrowStart)
                .GroupBy(c => c.PhieuNghiepVu!.LoId)
                .Select(g => new { LoId = g.Key, TotalKg = g.Sum(x => x.SoKg ?? 0m) })
                .ToDictionaryAsync(x => x.LoId, x => x.TotalKg);

        var recentObsByLo = batchIds.Count == 0
            ? new Dictionary<long, List<string>>()
            : (await _context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat
                         && c.PhieuNghiepVu != null
                         && batchIds.Contains(c.PhieuNghiepVu.LoId)
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                         && c.PhatSinhLuc >= cutoff48h)
                .Select(c => new { LoId = c.PhieuNghiepVu!.LoId, NoiDung = c.NoiDung ?? "" })
                .ToListAsync())
                .GroupBy(x => x.LoId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.NoiDung).ToList());

        var openingDatesForFeed = await _context.ChiTietGhiNhans.AsNoTracking()
            .Where(d => d.PhieuNghiepVu != null && batchIds.Contains(d.PhieuNghiepVu.LoId)
                && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc && d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
            .GroupBy(d => d.PhieuNghiepVu!.LoId).Select(g => new { LoId = g.Key, At = g.Min(d => d.PhatSinhLuc) })
            .ToDictionaryAsync(x => x.LoId, x => x.At);
        var feedSuggestions = loList.ToDictionary(
            x => x.LoId,
            x =>
            {
                int stock = batchStocks.TryGetValue(x.LoId, out var st) ? st : 0;
                int ageDays = openingDatesForFeed.TryGetValue(x.LoId, out var openedAt) ? _metricService.CalculateAgeInDays(openedAt, DateTime.Today) : 0;
                decimal ratePerPig = _metricService.GetDailyFeedRatePerPigKg(ageDays);
                decimal curveDailyKg = _metricService.CalculateSuggestedDailyFeedKg(stock, ageDays);

                monthQuotas.TryGetValue(x.LoId, out var mq);
                var (dailyCmdKg, isFromWeeklyPlan, weekNum, weekBudgetKg) = _feedQuotaService.ComputeDailyCommand(mq, DateTime.Today, stock, curveDailyKg);

                bool hasHealthReduction = recentObsByLo.TryGetValue(x.LoId, out var obsList) &&
                    obsList.Any(o => o.Contains("bỏ ăn", StringComparison.OrdinalIgnoreCase) ||
                                     o.Contains("sốt", StringComparison.OrdinalIgnoreCase) ||
                                     o.Contains("tiêu chảy", StringComparison.OrdinalIgnoreCase));
                decimal healthFactor = hasHealthReduction ? 0.75m : 1.0m;

                decimal alreadyFedTodayKg = fedTodayByLo.TryGetValue(x.LoId, out var fed) ? fed : 0m;
                decimal remainingTodayKg = Math.Max(0m, Math.Round((dailyCmdKg * healthFactor) - alreadyFedTodayKg, 1));
                decimal bags25Kg = Math.Round(remainingTodayKg / 25m, 1);
                decimal monthlyQuotaKg = mq != null ? mq.QuotaKg : _metricService.CalculateDefaultMonthlyQuotaKg(stock, ageDays);

                return new
                {
                    stock,
                    ageDays,
                    ratePerPig,
                    suggestedKg = remainingTodayKg,
                    dailyCmdKg,
                    alreadyFedTodayKg,
                    hasHealthReduction,
                    isFromWeeklyPlan,
                    weekNum,
                    weekBudgetKg,
                    bags25Kg,
                    monthlyQuotaKg
                };
            });

        ViewBag.BatchFeedSuggestionsJson = System.Text.Json.JsonSerializer.Serialize(feedSuggestions);
        ViewBag.LoList = new SelectList(loList, "LoId", "TenHienThi", loId);
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsNhanVien = isNhanVien;

        DateTime defaultTime = DateTime.Now;
        if (ngay.HasValue && ngay.Value.Date < DateTime.Today)
        {
            defaultTime = ngay.Value.Date.AddHours(DateTime.Now.Hour).AddMinutes(DateTime.Now.Minute);
        }
        defaultTime = new DateTime(defaultTime.Year, defaultTime.Month, defaultTime.Day, defaultTime.Hour, defaultTime.Minute, 0);

        var model = new ChamSocCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"CS-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = defaultTime,
            XacNhanNgay = isChuTrai,
            RequestKey = Guid.NewGuid()
        };

        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.TenCacChuong;
                model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(lo.LoId);
            }
        }

        return View(model);
    }

    // POST: PhieuNghiepVu/CreateChamSoc
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateChamSoc(ChamSocCreateViewModel model, string submitAction = "send")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Chống gửi lặp bằng RequestKey
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.RequestKey == model.RequestKey))
        {
            TempData["ErrorMessage"] = "Yêu cầu này đã được gửi trước đó (trùng RequestKey).";
            return RedirectToAction(nameof(Index), new { loId = model.LoId });
        }

        bool isDraft = submitAction == "draft" || model.LuuNhap;

        var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            var canManage = await _authService.CanManageLoAsync(User, lo.LoId);
            if (!canManage) return Forbid();

            if (!lo.DangHoatDong)
                ModelState.AddModelError("LoId", "Chỉ được ghi chăm sóc cho lô đang hoạt động.");
            if (model.PhatSinhLuc > DateTime.Now.AddMinutes(5))
                ModelState.AddModelError("PhatSinhLuc", "Không được ghi nhận nghiệp vụ trong tương lai.");
            // Kiểm tra số dư đàn hiện tại nếu có khai báo chết
            int currentStock = await _soPhatSinhService.GetCurrentStockAsync(model.LoId);
            model.SoDanHienTai = currentStock;

            if (model.SoConChet.HasValue && model.SoConChet.Value > 0)
            {
                if (model.SoConChet.Value > currentStock)
                {
                    ModelState.AddModelError("SoConChet", $"Số heo chết ({model.SoConChet.Value} con) không được vượt quá số đàn hiện có ({currentStock} con).");
                }
                else
                {
                    model.PhatSinhLuc = await NormalizeChamSocTimeAfterMoDanAsync(lo.LoId, model.PhatSinhLuc);
                    var (validTimeline, timelineErr) = await _soPhatSinhService.ValidateStockTimelineAsync(lo.LoId, model.PhatSinhLuc, -model.SoConChet.Value);
                    if (!validTimeline)
                        ModelState.AddModelError("SoConChet", timelineErr ?? $"Số heo chết ({model.SoConChet.Value} con) vượt quá tồn đàn tại thời điểm ghi nhận.");
                }
                if (string.IsNullOrWhiteSpace(model.NguyenNhanChet))
                {
                    ModelState.AddModelError("NguyenNhanChet", "Vui lòng nhập nguyên nhân hoặc biểu hiện khi có heo chết.");
                }
            }

            // Phải có ít nhất 1 nội dung ghi nhận thực tế hoặc xác nhận kiểm tra (chỉ bắt buộc khi gửi duyệt/xác nhận, cho phép lưu nháp khi đang nhập dở)
            bool hasValidInput = (model.SoKgCam.HasValue && model.SoKgCam.Value > 0) ||
                                 (model.SoConChet.HasValue && model.SoConChet.Value > 0) ||
                                 !string.IsNullOrWhiteSpace(model.BieuHienQuanSat) ||
                                 model.DaKiemTraKhongChet ||
                                 model.DaKiemTraKhongQuanSat;

            if (!isDraft && !hasValidInput)
            {
                ModelState.AddModelError("", "Phiếu chăm sóc phải ghi nhận ít nhất một nội dung (Cám cấp, Heo chết, Quan sát lâm sàng hoặc đánh dấu Đã kiểm tra không có phát sinh).");
            }
        }

        if (await _context.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == model.MaPhieu.Trim()))
        {
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");
        }

        if (ModelState.IsValid && lo != null)
        {
            // Nhân viên và Quản lý KHÔNG được tự xác nhận ngay (nguyên tắc kiểm soát chéo 4 mắt); chỉ Chủ trại được tự xác nhận
            bool directConfirm = !isDraft && isChuTrai && (submitAction == "confirm" || model.XacNhanNgay);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Khóa hàng Lô nuôi ở mức SQL Server
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", lo.LoId);

                string summaryNote = BuildChamSocSummaryNote(model, isDraft);
                if (!isDraft && model.SoKgCam.HasValue && model.SoKgCam.Value > 0)
                {
                    var openingAt = await TicketSemantics.OpeningAtAsync(_context, lo.LoId);
                    int ageDays = openingAt.HasValue ? _metricService.CalculateAgeInDays(openingAt.Value, model.PhatSinhLuc) : 0;
                    decimal suggestedFeed = _metricService.CalculateSuggestedDailyFeedKg(model.SoDanHienTai, ageDays, model.SoConChet ?? 0);
                    if (suggestedFeed > 0 && model.SoKgCam.Value > suggestedFeed * 1.10m)
                    {
                        decimal overPct = Math.Round((model.SoKgCam.Value - suggestedFeed) / suggestedFeed * 100m, 1);
                        summaryNote = $"[Cảnh báo vượt định mức cám +{overPct}% (Đề xuất: {suggestedFeed:N1} kg)] {summaryNote}";
                        if (summaryNote.Length > 1000) summaryNote = summaryNote.Substring(0, 1000);
                    }
                }

                var phieu = new PhieuNghiepVu
                {
                    MaPhieu = model.MaPhieu.Trim().ToUpper(),
                    LoId = model.LoId,
                    NguoiLapId = user.Id,
                    LoaiPhieu = LoaiPhieuConstants.ChamSoc,
                    TaoLuc = DateTime.Now,
                    TrangThai = isDraft ? TrangThaiPhieuConstants.Nhap : (directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan),
                    GhiChu = summaryNote,
                    RequestKey = model.RequestKey
                };

                if (directConfirm)
                {
                    phieu.NguoiXacNhanId = user.Id;
                    phieu.XacNhanLuc = DateTime.Now;
                }

                int stt = 1;

                // 1. Cám đã cấp
                if (model.SoKgCam.HasValue && model.SoKgCam.Value > 0)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++,
                        LoaiGhiNhan = LoaiGhiNhanConstants.Cam,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoKg = model.SoKgCam.Value,
                        NoiDung = $"Cấp {model.SoKgCam.Value} kg cám."
                    });
                }

                // 2. Heo chết
                if (model.SoConChet.HasValue && model.SoConChet.Value > 0)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++,
                        LoaiGhiNhan = LoaiGhiNhanConstants.Chet,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoCon = model.SoConChet.Value,
                        NoiDung = $"Ghi nhận chết {model.SoConChet.Value} con. Lý do: {model.NguyenNhanChet?.Trim()}"
                    });
                }

                // 3. Quan sát sức khỏe lâm sàng
                if (!string.IsNullOrWhiteSpace(model.BieuHienQuanSat))
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++,
                        LoaiGhiNhan = LoaiGhiNhanConstants.QuanSat,
                        PhatSinhLuc = model.PhatSinhLuc,
                        NoiDung = model.BieuHienQuanSat.Trim()
                    });
                }

                if (model.DaKiemTraKhongChet && !(model.SoConChet > 0))
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan { STT = stt++, LoaiGhiNhan = LoaiGhiNhanConstants.Chet, PhatSinhLuc = model.PhatSinhLuc, SoCon = 0, NoiDung = "Đã kiểm tra: không phát sinh heo chết." });
                if (model.DaKiemTraKhongQuanSat && string.IsNullOrWhiteSpace(model.BieuHienQuanSat))
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan { STT = stt++, LoaiGhiNhan = LoaiGhiNhanConstants.QuanSat, PhatSinhLuc = model.PhatSinhLuc, NoiDung = "Đã quan sát: không có biểu hiện bất thường." });
                _context.PhieuNghiepVus.Add(phieu);
                await _context.SaveChangesAsync();

                // Ghi nhật ký kiểm toán
                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    directConfirm ? LichSuHanhDongConstants.PheDuyet : LichSuHanhDongConstants.TaoMoi,
                    isDraft
                        ? $"Lưu nháp nhật ký chăm sóc {phieu.MaPhieu}."
                        : (directConfirm
                            ? $"Ghi nhận và xác nhận chính thức nhật ký chăm sóc {phieu.MaPhieu}."
                            : $"Tạo phiếu chăm sóc {phieu.MaPhieu}, gửi chờ Quản lý xác nhận."));

                // Nếu xác nhận chính thức ngay -> cập nhật sổ phát sinh và cờ nhật ký ngày
                if (directConfirm)
                {
                    var (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
                    if (!postOk)
                    {
                        throw new Exception(postErr ?? "Lỗi khi ghi Sổ phát sinh số đàn.");
                    }

                    await UpdateDailyCheckFlagsAsync(model.LoId, model.PhatSinhLuc.Date,
                        model.SoKgCam.HasValue && model.SoKgCam > 0,
                        (model.SoConChet.HasValue && model.SoConChet > 0) || model.DaKiemTraKhongChet,
                        !string.IsNullOrWhiteSpace(model.BieuHienQuanSat) || model.DaKiemTraKhongQuanSat);
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = isDraft
                    ? $"Đã lưu nháp phiếu chăm sóc {phieu.MaPhieu}. Bạn có thể chỉnh sửa và gửi duyệt bất kỳ lúc nào."
                    : (directConfirm
                        ? $"Đã ghi nhận và xác nhận chính thức nhật ký chăm sóc {phieu.MaPhieu}."
                        : $"Đã gửi phiếu chăm sóc {phieu.MaPhieu} thành công. Phiếu đang ở trạng thái 'Chờ xác nhận'.");

                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi trong quá trình tạo phiếu chăm sóc: " + ex.Message);
            }
        }

        // Reload dropdown
        IQueryable<LoNuoi> loQueryReload = _context.LoNuois.Include(l => l.Chuongs).Where(l => l.DangHoatDong);
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQueryReload = loQueryReload.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loListReload = await loQueryReload.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.TenCacChuong}"
        }).ToListAsync();

        ViewBag.LoList = new SelectList(loListReload, "LoId", "TenHienThi", model.LoId);
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsNhanVien = isNhanVien;
        return View(model);
    }

    // GET: PhieuNghiepVu/CreateCanMau
    public async Task<IActionResult> CreateCanMau(long? loId)
    {
        if (loId.HasValue && !await _authService.CanManageLoAsync(User, loId.Value)) return Forbid();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        var loSelectList = await BuildOpenedBatchSelectListAsync(isChuTrai, loId);
        if (!loId.HasValue)
        {
            var firstItem = loSelectList.FirstOrDefault();
            if (firstItem != null && long.TryParse(firstItem.Value, out var firstLoId))
            {
                loId = firstLoId;
                loSelectList = await BuildOpenedBatchSelectListAsync(isChuTrai, loId);
            }
        }
        ViewBag.LoList = loSelectList;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsNhanVien = isNhanVien;

        var nowMinute = new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, DateTime.Now.Hour, DateTime.Now.Minute, 0);
        var model = new CanMauCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"CM-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = nowMinute,
            SoConCanMau = 10,
            PhuongPhap = "Cân ngẫu nhiên ô đại diện",
            XacNhanNgay = isChuTrai,
            RequestKey = Guid.NewGuid()
        };

        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.TenCacChuong;
                model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(lo.LoId);
            }
        }

        return View(model);
    }

    // POST: PhieuNghiepVu/CreateCanMau
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCanMau(CanMauCreateViewModel model, string submitAction = "send")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        if (await _context.PhieuNghiepVus.AnyAsync(p => p.RequestKey == model.RequestKey))
        {
            TempData["ErrorMessage"] = "Yêu cầu này đã được gửi trước đó (trùng RequestKey).";
            return RedirectToAction(nameof(Index), new { loId = model.LoId });
        }

        bool isDraft = submitAction == "draft" || model.LuuNhap;
        if (isDraft)
        {
            if (model.SoConCanMau <= 0) ModelState.Remove(nameof(model.SoConCanMau));
            if (model.TongKhoiLuongMauKg <= 0) ModelState.Remove(nameof(model.TongKhoiLuongMauKg));
        }

        var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            var canManage = await _authService.CanManageLoAsync(User, lo.LoId);
            if (!canManage) return Forbid();

            if (!lo.DangHoatDong)
                ModelState.AddModelError("LoId", "Chỉ được cân mẫu cho lô đang hoạt động.");

            if (model.PhatSinhLuc > DateTime.Now.AddMinutes(5))
                ModelState.AddModelError("PhatSinhLuc", "Thời điểm cân mẫu không được ở tương lai.");

            model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(lo.LoId);
            if (!isDraft)
            {
                if (model.SoConCanMau <= 0)
                {
                    ModelState.AddModelError("SoConCanMau", "Số con heo cân mẫu phải lớn hơn 0.");
                }
                else if (model.SoConCanMau > model.SoDanHienTai)
                {
                    ModelState.AddModelError("SoConCanMau", $"Số con cân mẫu ({model.SoConCanMau} con) không được vượt quá tổng đàn hiện có ({model.SoDanHienTai} con).");
                }

                if (model.TongKhoiLuongMauKg <= 0)
                {
                    ModelState.AddModelError("TongKhoiLuongMauKg", "Tổng khối lượng mẫu cân phải lớn hơn 0 kg.");
                }
            }
            else if (model.SoConCanMau > model.SoDanHienTai)
            {
                ModelState.AddModelError("SoConCanMau", $"Số con cân mẫu ({model.SoConCanMau} con) không được vượt quá tổng đàn hiện có ({model.SoDanHienTai} con).");
            }
        }

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid && lo != null)
        {
            // Chỉ Chủ trại mới được tự xác nhận ngay; Quản lý và Nhân viên phải gửi chờ duyệt
            bool directConfirm = !isDraft && isChuTrai && (submitAction == "confirm" || model.XacNhanNgay);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", lo.LoId);

                decimal sampleRatio = (!isDraft && model.SoDanHienTai > 0)
                    ? Math.Round((decimal)model.SoConCanMau / model.SoDanHienTai * 100m, 1)
                    : 100m;
                string? sampleWarning = (!isDraft && model.SoDanHienTai > 0 && sampleRatio < 10m)
                    ? $"[Cảnh báo mẫu nhỏ: chỉ cân {model.SoConCanMau}/{model.SoDanHienTai} con ({sampleRatio}% < 10% tổng đàn)]"
                    : null;

                var phieu = new PhieuNghiepVu
                {
                    MaPhieu = maPhieuNormalized,
                    LoId = lo.LoId,
                    NguoiLapId = user.Id,
                    LoaiPhieu = LoaiPhieuConstants.CanMau,
                    TaoLuc = DateTime.Now,
                    TrangThai = isDraft ? TrangThaiPhieuConstants.Nhap : (directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan),
                    PhuongPhap = model.PhuongPhap?.Trim(),
                    GhiChu = string.IsNullOrWhiteSpace(sampleWarning)
                        ? model.GhiChu?.Trim()
                        : (string.IsNullOrWhiteSpace(model.GhiChu) ? sampleWarning : $"{sampleWarning} {model.GhiChu.Trim()}"),
                    RequestKey = model.RequestKey
                };

                if (directConfirm)
                {
                    phieu.NguoiXacNhanId = user.Id;
                    phieu.XacNhanLuc = DateTime.Now;
                }

                decimal avgWeight = model.TrongLuongBinhQuan;
                if (model.SoConCanMau > 0 && model.TongKhoiLuongMauKg > 0)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = 1,
                        LoaiGhiNhan = LoaiGhiNhanConstants.CanMau,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoCon = model.SoConCanMau,
                        SoKg = model.TongKhoiLuongMauKg,
                        NoiDung = $"Cân mẫu {model.SoConCanMau} con, tổng {model.TongKhoiLuongMauKg:N1} kg (Bình quân {avgWeight:N2} kg/con). Phương pháp: {model.PhuongPhap}. {model.GhiChu}".Trim()
                    });
                }

                _context.PhieuNghiepVus.Add(phieu);
                await _context.SaveChangesAsync();

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    directConfirm ? LichSuHanhDongConstants.PheDuyet : LichSuHanhDongConstants.TaoMoi,
                    isDraft
                        ? $"Lưu nháp phiếu cân mẫu {phieu.MaPhieu} ({model.SoConCanMau} con, TB {avgWeight:N2} kg/con)."
                        : (directConfirm
                            ? $"Ghi nhận và xác nhận chính thức kết quả cân mẫu {phieu.MaPhieu} ({model.SoConCanMau} con, TB {avgWeight:N2} kg/con)."
                            : $"Tạo phiếu cân mẫu {phieu.MaPhieu} ({model.SoConCanMau} con, TB {avgWeight:N2} kg/con), chờ Quản lý/Chủ trại xác nhận."));

                if (directConfirm)
                {
                    var (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
                    if (!postOk) throw new Exception(postErr ?? "Lỗi xử lý kết quả cân mẫu.");
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = isDraft
                    ? $"Đã lưu nháp phiếu cân mẫu {phieu.MaPhieu}. Bạn có thể gửi duyệt bất kỳ lúc nào."
                    : (directConfirm
                        ? $"Đã xác nhận chính thức kết quả cân mẫu {phieu.MaPhieu} (Trọng lượng bình quân: {avgWeight:N2} kg/con)."
                        : $"Đã gửi phiếu cân mẫu {phieu.MaPhieu} thành công. Phiếu đang ở trạng thái 'Chờ xác nhận'.");

                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi tạo phiếu cân mẫu: " + ex.Message);
            }
        }

        ViewBag.LoList = await BuildOpenedBatchSelectListAsync(isChuTrai, model.LoId);
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsNhanVien = isNhanVien;
        return View(model);
    }

    // POST: PhieuNghiepVu/Approve/5 (Phê duyệt phiếu)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(long id, string? rowVersionBase64)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Nhân viên không được quyền duyệt phiếu
        if (isNhanVien && !isQuanLy && !isChuTrai)
        {
            return Forbid();
        }

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == id);

        if (phieu == null) return NotFound();
        if (LoaiPhieuConstants.IsLifecycle(phieu.LoaiPhieu)) return Forbid();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        // Idempotency: Nếu phiếu đã chính thức rồi thì trả về thành công không ghi trùng
        if (phieu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
        {
            TempData["SuccessMessage"] = $"Phiếu {phieu.MaPhieu} đã ở trạng thái Chính thức trước đó. Không ghi trùng sổ.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (phieu.TrangThai == TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Phiếu đang ở trạng thái Nháp (chưa gửi duyệt). Vui lòng bấm 'Gửi duyệt' trước khi phê duyệt chính thức.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (phieu.TrangThai != TrangThaiPhieuConstants.ChoXacNhan)
        {
            TempData["ErrorMessage"] = "Phiếu này không ở trạng thái Chờ xác nhận để phê duyệt.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Nguyên tắc kiểm soát chéo 4 mắt (Segregation of Duties): Quản lý không được tự duyệt phiếu của chính mình
        if (!isChuTrai && phieu.NguoiLapId == user.Id)
        {
            TempData["ErrorMessage"] = "Quản lý không được tự phê duyệt phiếu do chính mình lập nhằm đảm bảo nguyên tắc kiểm soát chéo (4 mắt). Phiếu này cần Chủ trang trại phê duyệt.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!phieu.ChiTietGhiNhans.Any())
        {
            TempData["ErrorMessage"] = "Phiếu chưa có nội dung ghi nhận chi tiết. Vui lòng cập nhật số liệu trước khi phê duyệt.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        // Kiểm tra thẩm quyền duyệt theo loại phiếu
        if (phieu.LoaiPhieu == LoaiPhieuConstants.MoLo)
        {
            if (!isChuTrai)
            {
                TempData["ErrorMessage"] = "Chỉ Chủ trang trại mới có thẩm quyền phê duyệt phiếu Mở đàn.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        else if (phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan)
        {
            if (!isChuTrai)
            {
                TempData["ErrorMessage"] = "Chỉ Chủ trang trại mới có thẩm quyền phê duyệt phiếu Xuất bán.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        else if (phieu.LoaiPhieu == LoaiPhieuConstants.DieuChinh)
        {
            if (!isChuTrai)
            {
                TempData["ErrorMessage"] = "Chỉ Chủ trang trại mới có thẩm quyền phê duyệt phiếu Điều chỉnh số liệu.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        else if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc || phieu.LoaiPhieu == LoaiPhieuConstants.CanMau || phieu.LoaiPhieu == LoaiPhieuConstants.KiemDem)
        {
            if (!isChuTrai && !isQuanLy)
            {
                TempData["ErrorMessage"] = "Chỉ Quản lý hoặc Chủ trang trại mới có thẩm quyền phê duyệt phiếu Chăm sóc / Cân mẫu.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        if (LoaiPhieuConstants.RequiresIndividualReview(phieu.LoaiPhieu) && string.IsNullOrWhiteSpace(rowVersionBase64))
        {
            TempData["ErrorMessage"] = "Vui lòng đối chiếu số liệu trong chi tiết phiếu trước khi phê duyệt.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Kiểm tra xung đột sửa đồng thời (RowVersion)
        if (!string.IsNullOrEmpty(rowVersionBase64) && phieu.RowVersion != null)
        {
            var currentVersion = Convert.ToBase64String(phieu.RowVersion);
            if (currentVersion != rowVersionBase64)
            {
                TempData["ErrorMessage"] = "Dữ liệu phiếu đã bị thay đổi bởi người khác trong quá trình thao tác. Vui lòng tải lại trang và kiểm tra trước khi duyệt.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // Bắt đầu Transaction nguyên tử với Row Lock trên SQL Server
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // Khóa hàng Lô nuôi ở mức SQL Server
            await _context.Database.ExecuteSqlRawAsync(
                "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

            phieu.TrangThai = TrangThaiPhieuConstants.ChinhThuc;
            phieu.NguoiXacNhanId = user.Id;
            phieu.XacNhanLuc = DateTime.Now;

            await _context.SaveChangesAsync();

            // Ghi sổ phát sinh số đàn (hoặc đảo bút toán nếu là Phiếu Điều Chỉnh)
            bool postOk;
            string? postErr;
            if (phieu.LoaiPhieu == LoaiPhieuConstants.DieuChinh
                && !string.IsNullOrWhiteSpace(phieu.MaNguonNgoai)
                && phieu.MaNguonNgoai.StartsWith("DIEUCHINH_PHIEU:", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(phieu.MaNguonNgoai.Substring("DIEUCHINH_PHIEU:".Length), out var phieuGocId))
            {
                (postOk, postErr) = await _soPhatSinhService.PostDieuChinhPhieuAsync(phieu.PhieuId, phieuGocId, user.Id);
            }
            else
            {
                (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
            }
            if (!postOk)
            {
                throw new Exception(postErr ?? "Lỗi khi ghi Sổ phát sinh số đàn.");
            }

            // Ghi nhật ký kiểm toán
            await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.PheDuyet,
                $"Phê duyệt chính thức phiếu {phieu.MaPhieu}.");

            // Cập nhật cờ NhatKyNgay nếu là phiếu chăm sóc
            if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc && phieu.ChiTietGhiNhans.Any())
            {
                var minDate = phieu.ChiTietGhiNhans.Min(c => c.PhatSinhLuc).Date;
                bool hasCam = phieu.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam);
                bool hasChet = phieu.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet);
                bool hasQuanSat = phieu.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat);

                await UpdateDailyCheckFlagsAsync(phieu.LoId, minDate, hasCam, hasChet, hasQuanSat);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã phê duyệt chính thức phiếu {phieu.MaPhieu}. Số liệu đã được cập nhật an toàn vào Sổ phát sinh.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi trong quá trình phê duyệt: " + ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: PhieuNghiepVu/BatchApprove (Duyệt nhanh hàng loạt cho Quản lý / Chủ trại)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BatchApprove(long[] selectedIds, bool pendingOnly = false, long? loId = null, string? loaiPhieu = null)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        if (selectedIds == null || selectedIds.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một phiếu để duyệt nhanh.";
            return RedirectToAction(pendingOnly ? nameof(PendingApproval) : nameof(Index),
                new { loId, loaiPhieu, trangThai = TrangThaiPhieuConstants.ChoXacNhan });
        }

        int approvedCount = 0;
        int skippedCount = 0;

        foreach (var id in selectedIds.Distinct())
        {
            var phieu = await _context.PhieuNghiepVus
                .Include(p => p.ChiTietGhiNhans)
                .FirstOrDefaultAsync(p => p.PhieuId == id);

            if (phieu == null || phieu.TrangThai != TrangThaiPhieuConstants.ChoXacNhan || !phieu.ChiTietGhiNhans.Any())
            {
                skippedCount++;
                continue;
            }

            if (!await _authService.CanManageLoAsync(User, phieu.LoId))
            {
                skippedCount++;
                continue;
            }

            if (!isChuTrai && phieu.NguoiLapId == user.Id)
            {
                skippedCount++;
                continue;
            }

            if (phieu.LoaiPhieu is not (LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau or LoaiPhieuConstants.KiemDem))
            {
                skippedCount++;
                continue;
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

                phieu.TrangThai = TrangThaiPhieuConstants.ChinhThuc;
                phieu.NguoiXacNhanId = user.Id;
                phieu.XacNhanLuc = DateTime.Now;
                await _context.SaveChangesAsync();

                var (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
                if (!postOk) throw new Exception(postErr ?? "Lỗi ghi sổ.");

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.PheDuyet,
                    $"Duyệt nhanh hàng loạt phiếu {phieu.MaPhieu}.");

                if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc && phieu.ChiTietGhiNhans.Any())
                {
                    var minDate = phieu.ChiTietGhiNhans.Min(c => c.PhatSinhLuc).Date;
                    bool hasCam = phieu.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam);
                    bool hasChet = phieu.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet);
                    bool hasQuanSat = phieu.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat);
                    await UpdateDailyCheckFlagsAsync(phieu.LoId, minDate, hasCam, hasChet, hasQuanSat);
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                approvedCount++;
            }
            catch
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                skippedCount++;
            }
        }

        if (approvedCount > 0)
            TempData["SuccessMessage"] = $"Đã duyệt nhanh thành công {approvedCount} phiếu nghiệp vụ." + (skippedCount > 0 ? $" (Bỏ qua {skippedCount} phiếu không đủ điều kiện)." : "");
        else
            TempData["ErrorMessage"] = $"Không có phiếu nào được duyệt (đã bỏ qua {skippedCount} phiếu không đủ thẩm quyền hoặc không hợp lệ).";

        return RedirectToAction(pendingOnly ? nameof(PendingApproval) : nameof(Index),
            new { loId, loaiPhieu, trangThai = TrangThaiPhieuConstants.ChoXacNhan });
    }

    // POST: PhieuNghiepVu/Reject/5 (Trả lại phiếu để sửa)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(long id, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Nhân viên không được quyền trả lại phiếu (chỉ Quản lý hoặc Chủ trại)
        if (!isChuTrai && !isQuanLy)
        {
            return Forbid();
        }

        var phieu = await _context.PhieuNghiepVus.FindAsync(id);
        if (phieu == null) return NotFound();
        if (LoaiPhieuConstants.IsLifecycle(phieu.LoaiPhieu)) return Forbid();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        // Kiểm tra thẩm quyền trả lại theo loại phiếu (đồng bộ với Approve)
        if (phieu.LoaiPhieu == LoaiPhieuConstants.MoLo || phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan || phieu.LoaiPhieu == LoaiPhieuConstants.DieuChinh)
        {
            if (!isChuTrai)
            {
                TempData["ErrorMessage"] = "Chỉ Chủ trang trại mới có quyền trả lại phiếu Mở đàn / Xuất bán / Điều chỉnh.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        else if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc || phieu.LoaiPhieu == LoaiPhieuConstants.CanMau || phieu.LoaiPhieu == LoaiPhieuConstants.KiemDem)
        {
            if (!isChuTrai && !isQuanLy)
            {
                TempData["ErrorMessage"] = "Chỉ Quản lý hoặc Chủ trang trại mới có quyền trả lại phiếu Chăm sóc / Cân mẫu.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        if (phieu.TrangThai != TrangThaiPhieuConstants.ChoXacNhan)
        {
            TempData["ErrorMessage"] = "Chỉ có thể trả lại phiếu đang ở trạng thái 'Chờ xác nhận'.";
            return RedirectToAction(nameof(Details), new { id });
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            phieu.TrangThai = TrangThaiPhieuConstants.TraLai;
            phieu.GhiChu = string.IsNullOrEmpty(lyDo) ? phieu.GhiChu : $"[Trả lại: {lyDo.Trim()}] {phieu.GhiChu}";

            await _context.SaveChangesAsync();

            await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.TraLai,
                $"Trả lại phiếu {phieu.MaPhieu} cho người lập. Lý do: {lyDo}");

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã trả lại phiếu {phieu.MaPhieu} cho người lập chỉnh sửa.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi khi trả lại phiếu: " + ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: PhieuNghiepVu/Cancel/5 (Hủy phiếu chưa chính thức)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(long id, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var phieu = await _context.PhieuNghiepVus.FindAsync(id);
        if (phieu == null) return NotFound();
        if (LoaiPhieuConstants.IsLifecycle(phieu.LoaiPhieu)) return Forbid();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        // Chỉ hủy phiếu chưa chính thức
        if (phieu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
        {
            TempData["ErrorMessage"] = "Phiếu đã Chính thức không được phép hủy trực tiếp. Phải lập yêu cầu Điều chỉnh số liệu.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (phieu.NguoiLapId != user.Id && !isChuTrai && !isQuanLy)
        {
            return Forbid();
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            phieu.TrangThai = TrangThaiPhieuConstants.Huy;
            phieu.GhiChu = string.IsNullOrEmpty(lyDo) ? phieu.GhiChu : $"[Hủy: {lyDo.Trim()}] {phieu.GhiChu}";

            await _context.SaveChangesAsync();

            await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.Huy,
                $"Hủy bỏ phiếu {phieu.MaPhieu}. Lý do: {lyDo}");

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã hủy bỏ phiếu {phieu.MaPhieu} thành công.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi khi hủy phiếu: " + ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: PhieuNghiepVu/SendForApproval/5 (Gửi duyệt lại từ Nháp hoặc Trả lại)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendForApproval(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == id);
        if (phieu == null) return NotFound();
        if (LoaiPhieuConstants.IsLifecycle(phieu.LoaiPhieu)) return Forbid();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        if (phieu.TrangThai != TrangThaiPhieuConstants.Nhap && phieu.TrangThai != TrangThaiPhieuConstants.TraLai)
        {
            TempData["ErrorMessage"] = "Phiếu không ở trạng thái cần gửi duyệt.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (phieu.NguoiLapId != user.Id) return Forbid();
        if (!phieu.ChiTietGhiNhans.Any())
        {
            TempData["ErrorMessage"] = "Bản nháp chưa có số liệu ghi nhận. Vui lòng nhập nội dung chi tiết trước khi gửi duyệt.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
        phieu.GhiChu = StripReturnPrefix(phieu.GhiChu);
        await _context.SaveChangesAsync();

        await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId, LichSuHanhDongConstants.GuiXacNhan,
            $"Gửi phiếu {phieu.MaPhieu} chờ xác nhận.");
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã gửi phiếu {phieu.MaPhieu} đến cấp quản lý chờ phê duyệt.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET: PhieuNghiepVu/CreateXuatBan
    public async Task<IActionResult> CreateXuatBan(long? loId)
    {
        if (loId.HasValue && !await _authService.CanManageLoAsync(User, loId.Value)) return Forbid();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        ViewBag.LoList = await BuildOpenedBatchSelectListAsync(isChuTrai, loId);
        ViewBag.IsChuTrai = isChuTrai;

        var model = new XuatBanCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"XB-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = DateTime.Now,
            RequestKey = Guid.NewGuid()
        };

        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.TenCacChuong;
                model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(lo.LoId);
            }
        }

        return View(model);
    }

    // POST: PhieuNghiepVu/CreateXuatBan
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateXuatBan(XuatBanCreateViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        if (await _context.PhieuNghiepVus.AnyAsync(p => p.RequestKey == model.RequestKey))
        {
            TempData["ErrorMessage"] = "Yêu cầu này đã được gửi trước đó (trùng RequestKey).";
            return RedirectToAction(nameof(Index), new { loId = model.LoId });
        }

        var lo = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            if (!await _authService.CanManageLoAsync(User, lo.LoId)) return Forbid();

            var isOpened = await _context.PhieuNghiepVus.AnyAsync(p =>
                p.LoId == lo.LoId && (p.LoaiPhieu == LoaiPhieuConstants.MoLo || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan))) && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);
            if (!lo.DangHoatDong || !isOpened)
                ModelState.AddModelError("LoId", "Chỉ được xuất bán cho lô đang hoạt động và đã mở đàn chính thức.");

            if (model.PhatSinhLuc > DateTime.Now)
                ModelState.AddModelError("PhatSinhLuc", "Thời điểm xuất bán không được ở tương lai.");

            model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(lo.LoId);
            if (model.SoLuongXuat <= 0)
            {
                ModelState.AddModelError("SoLuongXuat", "Số lượng heo xuất bán phải lớn hơn 0.");
            }
            else
            {
                var (validTimeline, timelineErr) = await _soPhatSinhService.ValidateStockTimelineAsync(lo.LoId, model.PhatSinhLuc, -model.SoLuongXuat);
                if (!validTimeline)
                    ModelState.AddModelError("SoLuongXuat", timelineErr ?? $"Số lượng xuất ({model.SoLuongXuat} con) vượt quá tồn đàn hợp lệ tại thời điểm xuất (hiện có {model.SoDanHienTai} con).");
            }
        }

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid && lo != null)
        {
            bool directConfirm = isChuTrai && model.XacNhanNgay;
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", lo.LoId);

                var phieu = new PhieuNghiepVu
                {
                    MaPhieu = maPhieuNormalized,
                    LoId = lo.LoId,
                    NguoiLapId = user.Id,
                    LoaiPhieu = LoaiPhieuConstants.XuatBan,
                    TaoLuc = DateTime.Now,
                    TrangThai = directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan,
                    BenNhan = model.ThuongLai?.Trim(),
                    SoChungTu = model.SoChungTu?.Trim(),
                    DuKienLuc = model.DuKienLuc,
                    GhiChu = model.GhiChu?.Trim(),
                    RequestKey = model.RequestKey
                };

                if (directConfirm)
                {
                    phieu.NguoiXacNhanId = user.Id;
                    phieu.XacNhanLuc = DateTime.Now;
                }

                phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                {
                    STT = 1,
                    LoaiGhiNhan = LoaiGhiNhanConstants.XuatDan,
                    PhatSinhLuc = model.PhatSinhLuc,
                    SoCon = model.SoLuongXuat,
                    SoKg = model.TongKhoiLuongKg,
                    NoiDung = $"Xuất bán {model.SoLuongXuat} con ({model.TongKhoiLuongKg:N1} kg, bình quân {model.TrongLuongBinhQuan:N2} kg/con). {(string.IsNullOrWhiteSpace(model.ThuongLai) ? "" : $"Thương lái: {model.ThuongLai.Trim()}. ")}{(string.IsNullOrWhiteSpace(model.SoChungTu) ? "" : $"Chứng từ: {model.SoChungTu.Trim()}. ")}{model.GhiChu}".Trim()
                });

                _context.PhieuNghiepVus.Add(phieu);
                await _context.SaveChangesAsync();

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    directConfirm ? LichSuHanhDongConstants.PheDuyet : LichSuHanhDongConstants.TaoMoi,
                    directConfirm
                        ? $"Chủ trại lập và xác nhận chính thức phiếu xuất bán {phieu.MaPhieu} ({model.SoLuongXuat} con, {model.TongKhoiLuongKg:N1} kg)."
                        : $"Tạo phiếu xuất bán {phieu.MaPhieu} ({model.SoLuongXuat} con, {model.TongKhoiLuongKg:N1} kg), chờ Chủ trại xác nhận.");

                if (directConfirm)
                {
                    var (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
                    if (!postOk) throw new Exception(postErr ?? "Lỗi khi ghi Sổ phát sinh số đàn.");
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = directConfirm
                    ? $"Đã xác nhận chính thức phiếu xuất bán {phieu.MaPhieu} (-{model.SoLuongXuat} con)."
                    : $"Đã gửi phiếu xuất bán {phieu.MaPhieu} chờ Chủ trang trại phê duyệt.";

                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi trong quá trình lập phiếu xuất bán: " + ex.Message);
            }
        }

        ViewBag.LoList = await BuildOpenedBatchSelectListAsync(isChuTrai, model.LoId);
        ViewBag.IsChuTrai = isChuTrai;
        return View(model);
    }

    // GET: PhieuNghiepVu/Edit/5 (Chỉnh sửa phiếu ở trạng thái Nháp hoặc Trả lại)
    public async Task<IActionResult> Edit(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == id);

        if (phieu == null) return NotFound();
        if (phieu.LoaiPhieu == LoaiPhieuConstants.KiemDem) return RedirectToAction("Edit", "KiemDem", new { id });
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();
        if (phieu.NguoiLapId != user.Id) return Forbid();

        if (phieu.TrangThai != TrangThaiPhieuConstants.TraLai && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Chỉ được chỉnh sửa phiếu ở trạng thái Nháp hoặc Trả lại.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (phieu.LoaiPhieu == LoaiPhieuConstants.MoLo)
        {
            var detail = phieu.ChiTietGhiNhans.FirstOrDefault();
            var model = new MoLoCreateViewModel
            {
                PhieuId = phieu.PhieuId,
                LoId = phieu.LoId,
                MaLo = phieu.LoNuoi?.MaLo,
                TenChuong = phieu.LoNuoi?.TenCacChuong,
                SucChuaChuong = phieu.LoNuoi?.TongSucChua ?? 0,
                MaPhieu = phieu.MaPhieu,
                SoLuongHeo = detail?.SoCon ?? 1,
                TongKhoiLuongKg = detail?.SoKg,
                NguonGiong = phieu.BenNhan,
                PhatSinhLuc = detail?.PhatSinhLuc ?? DateTime.Now,
                GhiChu = phieu.GhiChu,
                RequestKey = phieu.RequestKey
            };
            ViewBag.TrangThaiHienTai = phieu.TrangThai;
            ViewBag.IsChuTrai = isChuTrai;
            return View("EditMoLo", model);
        }

        if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc)
        {
            var cam = phieu.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam);
            var chet = phieu.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet);
            var quanSat = phieu.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat);
            var firstDetail = phieu.ChiTietGhiNhans.OrderBy(c => c.STT).FirstOrDefault();

            var model = new ChamSocCreateViewModel
            {
                PhieuId = phieu.PhieuId,
                LoId = phieu.LoId,
                MaLo = phieu.LoNuoi?.MaLo,
                TenChuong = phieu.LoNuoi?.TenCacChuong,
                SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId),
                MaPhieu = phieu.MaPhieu,
                PhatSinhLuc = firstDetail?.PhatSinhLuc ?? DateTime.Now,
                SoKgCam = cam?.SoKg,
                SoConChet = chet != null && chet.SoCon > 0 ? chet.SoCon : null,
                NguyenNhanChet = chet != null && chet.SoCon > 0 ? ExtractMortalityReason(chet.NoiDung) : null,
                DaKiemTraKhongChet = chet != null && (chet.SoCon ?? 0) == 0,
                DaKiemTraKhongQuanSat = quanSat != null && quanSat.NoiDung != null && quanSat.NoiDung.StartsWith("Đã quan sát: không có biểu hiện bất thường"),
                BieuHienQuanSat = quanSat != null && !(quanSat.NoiDung ?? "").StartsWith("Đã quan sát: không có biểu hiện bất thường") ? quanSat.NoiDung : null,
                RequestKey = phieu.RequestKey
            };
            ViewBag.TrangThaiHienTai = phieu.TrangThai;
            ViewBag.GhiChuPhieu = phieu.GhiChu;
            ViewBag.IsChuTrai = isChuTrai;
            ViewBag.IsQuanLy = isQuanLy;
            return View("EditChamSoc", model);
        }

        if (phieu.LoaiPhieu == LoaiPhieuConstants.CanMau)
        {
            var detail = phieu.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau);
            var model = new CanMauCreateViewModel
            {
                PhieuId = phieu.PhieuId,
                LoId = phieu.LoId,
                MaLo = phieu.LoNuoi?.MaLo,
                TenChuong = phieu.LoNuoi?.TenCacChuong,
                SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId),
                MaPhieu = phieu.MaPhieu,
                PhatSinhLuc = detail?.PhatSinhLuc ?? DateTime.Now,
                SoConCanMau = detail?.SoCon ?? 10,
                TongKhoiLuongMauKg = detail?.SoKg ?? 0m,
                PhuongPhap = phieu.PhuongPhap ?? "Cân ngẫu nhiên ô đại diện",
                GhiChu = phieu.GhiChu,
                RequestKey = phieu.RequestKey
            };
            ViewBag.TrangThaiHienTai = phieu.TrangThai;
            ViewBag.IsChuTrai = isChuTrai;
            ViewBag.IsQuanLy = isQuanLy;
            return View("EditCanMau", model);
        }

        if (phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan)
        {
            var detail = phieu.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan);
            var model = new XuatBanCreateViewModel
            {
                PhieuId = phieu.PhieuId,
                LoId = phieu.LoId,
                MaLo = phieu.LoNuoi?.MaLo,
                TenChuong = phieu.LoNuoi?.TenCacChuong,
                SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId),
                MaPhieu = phieu.MaPhieu,
                PhatSinhLuc = detail?.PhatSinhLuc ?? DateTime.Now,
                SoLuongXuat = detail?.SoCon ?? 1,
                TongKhoiLuongKg = detail?.SoKg ?? 1m,
                ThuongLai = phieu.BenNhan,
                SoChungTu = phieu.SoChungTu,
                DuKienLuc = phieu.DuKienLuc,
                GhiChu = phieu.GhiChu,
                RequestKey = phieu.RequestKey
            };
            ViewBag.TrangThaiHienTai = phieu.TrangThai;
            ViewBag.IsChuTrai = isChuTrai;
            return View("EditXuatBan", model);
        }

        if (phieu.LoaiPhieu == LoaiPhieuConstants.DieuChinh)
        {
            if (!isChuTrai && !isQuanLy) return Forbid();
            if (!TryGetCorrectionSourceId(phieu, out var sourceId)) return NotFound();
            var source = await _context.PhieuNghiepVus.Include(p => p.LoNuoi).Include(p => p.ChiTietGhiNhans)
                .SingleOrDefaultAsync(p => p.PhieuId == sourceId && p.LoId == phieu.LoId);
            if (source == null) return NotFound();
            if (source.TrangThai != TrangThaiPhieuConstants.ChinhThuc)
            {
                TempData["ErrorMessage"] = "Phiếu gốc không còn đủ điều kiện điều chỉnh.";
                return RedirectToAction(nameof(Details), new { id });
            }
            return View("CreateDieuChinh", BuildCorrectionForm(source, phieu));
        }

        TempData["ErrorMessage"] = "Loại phiếu này chưa hỗ trợ chỉnh sửa trực tiếp.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: PhieuNghiepVu/EditMoLo
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditMoLo(MoLoCreateViewModel model, string submitAction = "save")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!model.PhieuId.HasValue) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == model.PhieuId.Value);

        if (phieu == null || phieu.LoaiPhieu != LoaiPhieuConstants.MoLo) return NotFound();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();
        if (phieu.NguoiLapId != user.Id) return Forbid();
        if (phieu.TrangThai != TrangThaiPhieuConstants.TraLai && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Phiếu không còn ở trạng thái Nháp hoặc Trả lại.";
            return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
        }

        model.LoId = phieu.LoId;
        model.MaLo = phieu.LoNuoi?.MaLo;
        model.TenChuong = phieu.LoNuoi?.TenCacChuong;
        model.SucChuaChuong = phieu.LoNuoi?.TongSucChua ?? 0;

        if (model.PhatSinhLuc > DateTime.Now)
            ModelState.AddModelError("PhatSinhLuc", "Thời điểm mở đàn không được ở tương lai.");
        if (model.SoLuongHeo <= 0)
            ModelState.AddModelError("SoLuongHeo", "Số lượng heo mở đàn phải lớn hơn 0.");
        else if (phieu.LoNuoi != null && model.SoLuongHeo > phieu.LoNuoi.TongSucChua
            && (phieu.LoNuoi.Chuongs.Count > 0 || !TicketSemantics.IsExcelOpening(phieu)))
            ModelState.AddModelError("SoLuongHeo", $"Số lượng nhập đàn ({model.SoLuongHeo} con) vượt quá tổng sức chứa của lô ({phieu.LoNuoi.TongSucChua} con).");

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.PhieuId != phieu.PhieuId && p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

                bool sendNow = submitAction == "send";
                phieu.MaPhieu = maPhieuNormalized;
                phieu.BenNhan = model.NguonGiong?.Trim();
                phieu.GhiChu = model.GhiChu?.Trim();
                phieu.SucChuaTaiMo = phieu.LoNuoi?.Chuongs.Count > 0 ? phieu.LoNuoi.TongSucChua : null;
                if (sendNow)
                {
                    phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
                    phieu.GhiChu = StripReturnPrefix(phieu.GhiChu);
                }

                _context.ChiTietGhiNhans.RemoveRange(phieu.ChiTietGhiNhans);
                phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                {
                    STT = 1,
                    LoaiGhiNhan = LoaiGhiNhanConstants.MoDan,
                    PhatSinhLuc = model.PhatSinhLuc,
                    SoCon = model.SoLuongHeo,
                    SoKg = model.TongKhoiLuongKg,
                    NoiDung = $"Mở đàn ban đầu {model.SoLuongHeo} con{(model.TongKhoiLuongKg.HasValue ? $", tổng {model.TongKhoiLuongKg.Value:N1} kg (Bình quân {model.TrongLuongBinhQuan:N2} kg/con)" : "")}. {(string.IsNullOrWhiteSpace(model.NguonGiong) ? "" : $"Nguồn giống: {model.NguonGiong.Trim()}. ")}{model.GhiChu}".Trim()
                });

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    sendNow ? LichSuHanhDongConstants.GuiXacNhan : LichSuHanhDongConstants.CapNhat,
                    sendNow
                        ? $"Cập nhật phiếu mở đàn {phieu.MaPhieu} ({model.SoLuongHeo} con) và gửi chờ xác nhận."
                        : $"Cập nhật nội dung phiếu mở đàn {phieu.MaPhieu} ({model.SoLuongHeo} con).");

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = sendNow
                    ? $"Đã cập nhật và gửi lại phiếu mở đàn {phieu.MaPhieu} chờ Chủ trại xác nhận."
                    : $"Đã lưu thay đổi cho phiếu mở đàn {phieu.MaPhieu}.";
                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi cập nhật phiếu mở đàn: " + ex.Message);
            }
        }

        ViewBag.TrangThaiHienTai = phieu.TrangThai;
        ViewBag.IsChuTrai = isChuTrai;
        return View("EditMoLo", model);
    }

    // POST: PhieuNghiepVu/EditChamSoc
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditChamSoc(ChamSocCreateViewModel model, string submitAction = "save")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!model.PhieuId.HasValue) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == model.PhieuId.Value);

        if (phieu == null || phieu.LoaiPhieu != LoaiPhieuConstants.ChamSoc) return NotFound();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();
        if (phieu.NguoiLapId != user.Id) return Forbid();
        if (phieu.TrangThai != TrangThaiPhieuConstants.TraLai && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Phiếu không còn ở trạng thái Nháp hoặc Trả lại.";
            return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
        }

        model.LoId = phieu.LoId;
        model.MaLo = phieu.LoNuoi?.MaLo;
        model.TenChuong = phieu.LoNuoi?.TenCacChuong;
        model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);

        bool sendNow = submitAction == "send";

        if (model.PhatSinhLuc > DateTime.Now.AddMinutes(5))
            ModelState.AddModelError("PhatSinhLuc", "Không được ghi nhận nghiệp vụ trong tương lai.");

        if (model.SoConChet.HasValue && model.SoConChet.Value > 0)
        {
            model.PhatSinhLuc = await NormalizeChamSocTimeAfterMoDanAsync(phieu.LoId, model.PhatSinhLuc);
            var (validTimeline, timelineErr) = await _soPhatSinhService.ValidateStockTimelineAsync(phieu.LoId, model.PhatSinhLuc, -model.SoConChet.Value);
            if (!validTimeline)
                ModelState.AddModelError("SoConChet", timelineErr ?? $"Số heo chết vượt quá tồn đàn tại thời điểm ghi nhận ({model.SoDanHienTai} con).");
            if (string.IsNullOrWhiteSpace(model.NguyenNhanChet))
                ModelState.AddModelError("NguyenNhanChet", "Vui lòng nhập nguyên nhân hoặc biểu hiện khi có heo chết.");
        }

        bool hasValidInput = (model.SoKgCam.HasValue && model.SoKgCam.Value > 0) ||
                             (model.SoConChet.HasValue && model.SoConChet.Value > 0) ||
                             !string.IsNullOrWhiteSpace(model.BieuHienQuanSat) ||
                             model.DaKiemTraKhongChet ||
                             model.DaKiemTraKhongQuanSat;
        if (sendNow && !hasValidInput)
            ModelState.AddModelError("", "Phiếu chăm sóc phải ghi nhận ít nhất một nội dung hoặc xác nhận đã kiểm tra.");

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.PhieuId != phieu.PhieuId && p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

                phieu.MaPhieu = maPhieuNormalized;
                if (sendNow)
                {
                    phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
                    phieu.GhiChu = BuildChamSocSummaryNote(model, false);
                }
                else if (phieu.TrangThai == TrangThaiPhieuConstants.Nhap)
                {
                    phieu.GhiChu = BuildChamSocSummaryNote(model, true);
                }

                _context.ChiTietGhiNhans.RemoveRange(phieu.ChiTietGhiNhans);
                foreach (var item in BuildChamSocDetails(model))
                    phieu.ChiTietGhiNhans.Add(item);

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    sendNow ? LichSuHanhDongConstants.GuiXacNhan : LichSuHanhDongConstants.CapNhat,
                    sendNow
                        ? $"Cập nhật phiếu chăm sóc {phieu.MaPhieu} và gửi chờ xác nhận."
                        : $"Cập nhật nội dung phiếu chăm sóc {phieu.MaPhieu}.");

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = sendNow
                    ? $"Đã cập nhật và gửi lại phiếu chăm sóc {phieu.MaPhieu} chờ phê duyệt."
                    : $"Đã lưu thay đổi cho phiếu chăm sóc {phieu.MaPhieu}.";
                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi cập nhật phiếu chăm sóc: " + ex.Message);
            }
        }

        ViewBag.TrangThaiHienTai = phieu.TrangThai;
        ViewBag.GhiChuPhieu = phieu.GhiChu;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        return View("EditChamSoc", model);
    }

    // POST: PhieuNghiepVu/EditXuatBan
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditXuatBan(XuatBanCreateViewModel model, string submitAction = "save")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!model.PhieuId.HasValue) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == model.PhieuId.Value);

        if (phieu == null || phieu.LoaiPhieu != LoaiPhieuConstants.XuatBan) return NotFound();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();
        if (phieu.NguoiLapId != user.Id) return Forbid();
        if (phieu.TrangThai != TrangThaiPhieuConstants.TraLai && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Phiếu không còn ở trạng thái Nháp hoặc Trả lại.";
            return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
        }

        model.LoId = phieu.LoId;
        model.MaLo = phieu.LoNuoi?.MaLo;
        model.TenChuong = phieu.LoNuoi?.TenCacChuong;
        model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);

        if (model.PhatSinhLuc > DateTime.Now)
            ModelState.AddModelError("PhatSinhLuc", "Thời điểm xuất bán không được ở tương lai.");
        if (model.SoLuongXuat <= 0)
            ModelState.AddModelError("SoLuongXuat", "Số lượng heo xuất bán phải lớn hơn 0.");
        else
        {
            var (validTimeline, timelineErr) = await _soPhatSinhService.ValidateStockTimelineAsync(phieu.LoId, model.PhatSinhLuc, -model.SoLuongXuat);
            if (!validTimeline)
                ModelState.AddModelError("SoLuongXuat", timelineErr ?? $"Số lượng xuất vượt quá tồn đàn hợp lệ ({model.SoDanHienTai} con).");
        }

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.PhieuId != phieu.PhieuId && p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

                bool sendNow = submitAction == "send";
                phieu.MaPhieu = maPhieuNormalized;
                phieu.BenNhan = model.ThuongLai?.Trim();
                phieu.SoChungTu = model.SoChungTu?.Trim();
                phieu.DuKienLuc = model.DuKienLuc;
                phieu.GhiChu = model.GhiChu?.Trim();
                if (sendNow)
                {
                    phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
                    phieu.GhiChu = StripReturnPrefix(phieu.GhiChu);
                }

                _context.ChiTietGhiNhans.RemoveRange(phieu.ChiTietGhiNhans);
                phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                {
                    STT = 1,
                    LoaiGhiNhan = LoaiGhiNhanConstants.XuatDan,
                    PhatSinhLuc = model.PhatSinhLuc,
                    SoCon = model.SoLuongXuat,
                    SoKg = model.TongKhoiLuongKg,
                    NoiDung = $"Xuất bán {model.SoLuongXuat} con ({model.TongKhoiLuongKg:N1} kg, bình quân {model.TrongLuongBinhQuan:N2} kg/con). {(string.IsNullOrWhiteSpace(model.ThuongLai) ? "" : $"Thương lái: {model.ThuongLai.Trim()}. ")}{(string.IsNullOrWhiteSpace(model.SoChungTu) ? "" : $"Chứng từ: {model.SoChungTu.Trim()}. ")}{model.GhiChu}".Trim()
                });

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    sendNow ? LichSuHanhDongConstants.GuiXacNhan : LichSuHanhDongConstants.CapNhat,
                    sendNow
                        ? $"Cập nhật phiếu xuất bán {phieu.MaPhieu} ({model.SoLuongXuat} con) và gửi chờ xác nhận."
                        : $"Cập nhật nội dung phiếu xuất bán {phieu.MaPhieu} ({model.SoLuongXuat} con).");

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = sendNow
                    ? $"Đã cập nhật và gửi lại phiếu xuất bán {phieu.MaPhieu} chờ Chủ trại xác nhận."
                    : $"Đã lưu thay đổi cho phiếu xuất bán {phieu.MaPhieu}.";
                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi cập nhật phiếu xuất bán: " + ex.Message);
            }
        }

        ViewBag.TrangThaiHienTai = phieu.TrangThai;
        ViewBag.IsChuTrai = isChuTrai;
        return View("EditXuatBan", model);
    }

    // POST: PhieuNghiepVu/EditCanMau
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCanMau(CanMauCreateViewModel model, string submitAction = "save")
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!model.PhieuId.HasValue) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuongs)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == model.PhieuId.Value);

        if (phieu == null || phieu.LoaiPhieu != LoaiPhieuConstants.CanMau) return NotFound();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();
        if (phieu.NguoiLapId != user.Id) return Forbid();
        if (phieu.TrangThai != TrangThaiPhieuConstants.TraLai && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Phiếu không còn ở trạng thái Nháp hoặc Trả lại.";
            return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
        }

        model.LoId = phieu.LoId;
        model.MaLo = phieu.LoNuoi?.MaLo;
        model.TenChuong = phieu.LoNuoi?.TenCacChuong;
        model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);

        bool sendNow = submitAction == "send";
        if (!sendNow)
        {
            if (model.SoConCanMau <= 0) ModelState.Remove(nameof(model.SoConCanMau));
            if (model.TongKhoiLuongMauKg <= 0) ModelState.Remove(nameof(model.TongKhoiLuongMauKg));
        }

        if (model.PhatSinhLuc > DateTime.Now.AddMinutes(5))
            ModelState.AddModelError("PhatSinhLuc", "Thời điểm cân mẫu không được ở tương lai.");
        if (sendNow && model.SoConCanMau <= 0)
            ModelState.AddModelError("SoConCanMau", "Số con heo cân mẫu phải lớn hơn 0.");
        else if (model.SoConCanMau > model.SoDanHienTai)
            ModelState.AddModelError("SoConCanMau", $"Số con cân mẫu không được vượt quá tổng đàn hiện có ({model.SoDanHienTai} con).");
        if (sendNow && model.TongKhoiLuongMauKg <= 0)
            ModelState.AddModelError("TongKhoiLuongMauKg", "Tổng khối lượng mẫu phải lớn hơn 0 kg.");

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.PhieuId != phieu.PhieuId && p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

                phieu.MaPhieu = maPhieuNormalized;
                phieu.PhuongPhap = model.PhuongPhap?.Trim();
                phieu.GhiChu = model.GhiChu?.Trim();
                if (sendNow)
                {
                    phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
                    phieu.GhiChu = StripReturnPrefix(phieu.GhiChu);
                }

                _context.ChiTietGhiNhans.RemoveRange(phieu.ChiTietGhiNhans);
                decimal avgWeight = model.TrongLuongBinhQuan;
                if (model.SoConCanMau > 0 && model.TongKhoiLuongMauKg > 0)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = 1,
                        LoaiGhiNhan = LoaiGhiNhanConstants.CanMau,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoCon = model.SoConCanMau,
                        SoKg = model.TongKhoiLuongMauKg,
                        NoiDung = $"Cân mẫu {model.SoConCanMau} con, tổng {model.TongKhoiLuongMauKg:N1} kg (Bình quân {avgWeight:N2} kg/con). Phương pháp: {model.PhuongPhap}. {model.GhiChu}".Trim()
                    });
                }

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    sendNow ? LichSuHanhDongConstants.GuiXacNhan : LichSuHanhDongConstants.CapNhat,
                    sendNow
                        ? $"Cập nhật phiếu cân mẫu {phieu.MaPhieu} ({model.SoConCanMau} con) và gửi chờ xác nhận."
                        : $"Cập nhật nội dung phiếu cân mẫu {phieu.MaPhieu} ({model.SoConCanMau} con).");

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = sendNow
                    ? $"Đã cập nhật và gửi lại phiếu cân mẫu {phieu.MaPhieu} chờ xác nhận."
                    : $"Đã lưu thay đổi cho phiếu cân mẫu {phieu.MaPhieu}.";
                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi cập nhật phiếu cân mẫu: " + ex.Message);
            }
        }

        ViewBag.TrangThaiHienTai = phieu.TrangThai;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        return View("EditCanMau", model);
    }

    private async Task<SelectList> BuildOpenedBatchSelectListAsync(bool isChuTrai, long? selectedLoId)
    {
        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuongs)
            .Where(l => l.DangHoatDong);

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.TenCacChuong}"
        }).ToListAsync();

        return new SelectList(loList, "LoId", "TenHienThi", selectedLoId);
    }

    private static List<ChiTietGhiNhan> BuildChamSocDetails(ChamSocCreateViewModel model)
    {
        var list = new List<ChiTietGhiNhan>();
        int stt = 1;
        if (model.SoKgCam.HasValue && model.SoKgCam.Value > 0)
        {
            list.Add(new ChiTietGhiNhan
            {
                STT = stt++,
                LoaiGhiNhan = LoaiGhiNhanConstants.Cam,
                PhatSinhLuc = model.PhatSinhLuc,
                SoKg = model.SoKgCam.Value,
                NoiDung = $"Cấp {model.SoKgCam.Value} kg cám."
            });
        }
        if (model.SoConChet.HasValue && model.SoConChet.Value > 0)
        {
            list.Add(new ChiTietGhiNhan
            {
                STT = stt++,
                LoaiGhiNhan = LoaiGhiNhanConstants.Chet,
                PhatSinhLuc = model.PhatSinhLuc,
                SoCon = model.SoConChet.Value,
                NoiDung = $"Ghi nhận chết {model.SoConChet.Value} con. Lý do: {model.NguyenNhanChet?.Trim()}"
            });
        }
        if (!string.IsNullOrWhiteSpace(model.BieuHienQuanSat))
        {
            list.Add(new ChiTietGhiNhan
            {
                STT = stt++,
                LoaiGhiNhan = LoaiGhiNhanConstants.QuanSat,
                PhatSinhLuc = model.PhatSinhLuc,
                NoiDung = model.BieuHienQuanSat.Trim()
            });
        }
        if (model.DaKiemTraKhongChet && !(model.SoConChet > 0))
        {
            list.Add(new ChiTietGhiNhan
            {
                STT = stt++,
                LoaiGhiNhan = LoaiGhiNhanConstants.Chet,
                PhatSinhLuc = model.PhatSinhLuc,
                SoCon = 0,
                NoiDung = "Đã kiểm tra: không phát sinh heo chết."
            });
        }
        if (model.DaKiemTraKhongQuanSat && string.IsNullOrWhiteSpace(model.BieuHienQuanSat))
        {
            list.Add(new ChiTietGhiNhan
            {
                STT = stt++,
                LoaiGhiNhan = LoaiGhiNhanConstants.QuanSat,
                PhatSinhLuc = model.PhatSinhLuc,
                NoiDung = "Đã quan sát: không có biểu hiện bất thường."
            });
        }
        return list;
    }

    private static string? ExtractMortalityReason(string? noiDung)
    {
        if (string.IsNullOrWhiteSpace(noiDung)) return null;
        const string marker = "Lý do:";
        var idx = noiDung.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? noiDung[(idx + marker.Length)..].Trim() : noiDung.Trim();
    }

    private static string? StripReturnPrefix(string? ghiChu)
    {
        if (string.IsNullOrWhiteSpace(ghiChu)) return ghiChu;
        var text = ghiChu.Trim();
        while (text.StartsWith("[Trả lại:", StringComparison.OrdinalIgnoreCase))
        {
            int endIdx = text.IndexOf(']');
            if (endIdx < 0) break;
            text = text[(endIdx + 1)..].Trim();
        }
        return string.IsNullOrEmpty(text) ? null : text;
    }

    // GET: PhieuNghiepVu/CreateDieuChinh?phieuGocId=123
    [HttpGet]
    public async Task<IActionResult> CreateDieuChinh(long phieuGocId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        var phieuGoc = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == phieuGocId);

        if (phieuGoc == null) return NotFound();
        var loaiGoc = TicketSemantics.EffectiveKind(phieuGoc);
        if (!await _authService.CanManageLoAsync(User, phieuGoc.LoId)) return Forbid();

        if (phieuGoc.TrangThai != TrangThaiPhieuConstants.ChinhThuc)
        {
            TempData["ErrorMessage"] = "Chỉ được lập Phiếu Điều Chỉnh cho phiếu đã ở trạng thái Chính thức.";
            return RedirectToAction(nameof(Details), new { id = phieuGocId });
        }

        if (loaiGoc is not (LoaiPhieuConstants.MoLo or LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau or LoaiPhieuConstants.XuatBan or LoaiPhieuConstants.KiemDem))
        {
            TempData["ErrorMessage"] = "Loại phiếu này chưa hỗ trợ điều chỉnh.";
            return RedirectToAction(nameof(Details), new { id = phieuGocId });
        }

        ViewBag.IsChuTrai = isChuTrai;
        return View(BuildCorrectionForm(phieuGoc));
    }

    private const string CorrectionSourcePrefix = "DIEUCHINH_PHIEU:";

    private static bool TryGetCorrectionSourceId(PhieuNghiepVu correction, out long sourceId)
    {
        sourceId = 0;
        return correction.MaNguonNgoai?.StartsWith(CorrectionSourcePrefix, StringComparison.Ordinal) == true
            && long.TryParse(correction.MaNguonNgoai[CorrectionSourcePrefix.Length..], out sourceId);
    }

    private static DieuChinhCreateViewModel BuildCorrectionForm(PhieuNghiepVu phieuGoc, PhieuNghiepVu? replacement = null)
    {
        var loaiGoc = TicketSemantics.EffectiveKind(phieuGoc);
        int? soConCu = null;
        decimal? soKgCu = null;
        string? quanSatCu = null;
        DateTime phatSinhCu = phieuGoc.ChiTietGhiNhans.FirstOrDefault()?.PhatSinhLuc ?? phieuGoc.TaoLuc;

        if (loaiGoc == LoaiPhieuConstants.MoLo)
        {
            var d = phieuGoc.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan);
            soConCu = d?.SoCon;
            soKgCu = d?.SoKg;
        }
        else if (loaiGoc == LoaiPhieuConstants.XuatBan)
        {
            var d = phieuGoc.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan);
            soConCu = d?.SoCon;
            soKgCu = d?.SoKg;
        }
        else if (loaiGoc == LoaiPhieuConstants.CanMau)
        {
            var d = phieuGoc.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau);
            soConCu = d?.SoCon;
            soKgCu = d?.SoKg;
        }
        else if (loaiGoc == LoaiPhieuConstants.KiemDem)
        {
            soConCu = phieuGoc.ChiTietGhiNhans.Single().SoCon;
        }
        else if (loaiGoc == LoaiPhieuConstants.ChamSoc)
        {
            soKgCu = phieuGoc.ChiTietGhiNhans.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg ?? 0m);
            soConCu = phieuGoc.ChiTietGhiNhans.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(c => c.SoCon ?? 0);
            quanSatCu = phieuGoc.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat)?.NoiDung;
        }

        var model = new DieuChinhCreateViewModel
        {
            PhieuGocId = phieuGoc.PhieuId,
            MaPhieuGoc = phieuGoc.MaPhieu,
            LoaiPhieuGoc = loaiGoc,
            LoId = phieuGoc.LoId,
            MaLo = phieuGoc.LoNuoi?.MaLo ?? "",
            MaPhieu = $"DC-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = phatSinhCu,
            SoConCu = soConCu,
            SoKgCu = soKgCu,
            SoConMoi = soConCu,
            SoKgMoi = soKgCu,
            BieuHienQuanSatMoi = quanSatCu
        };

        if (replacement == null) return model;

        var rows = replacement.ChiTietGhiNhans.OrderBy(d => d.STT).ToList();
        var first = rows.FirstOrDefault();
        var reasonPrefix = $"[Điều chỉnh từ {phieuGoc.MaPhieu}] Lý do: ";
        var reasonAt = replacement.GhiChu?.LastIndexOf(reasonPrefix, StringComparison.Ordinal) ?? -1;
        model.PhieuDieuChinhId = replacement.PhieuId;
        model.RowVersionBase64 = replacement.RowVersion == null ? null : Convert.ToBase64String(replacement.RowVersion);
        model.MaPhieu = replacement.MaPhieu;
        model.RequestKey = replacement.RequestKey;
        model.PhatSinhLuc = first?.PhatSinhLuc ?? phatSinhCu;
        model.SoConMoi = loaiGoc == LoaiPhieuConstants.ChamSoc
            ? rows.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(d => d.SoCon ?? 0)
            : first?.SoCon;
        model.SoKgMoi = loaiGoc == LoaiPhieuConstants.ChamSoc
            ? rows.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(d => d.SoKg ?? 0m)
            : first?.SoKg;
        model.BieuHienQuanSatMoi = rows.FirstOrDefault(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.QuanSat)?.NoiDung;
        model.LyDoDieuChinh = reasonAt < 0 ? "" : replacement.GhiChu![(reasonAt + reasonPrefix.Length)..];
        if (model.BieuHienQuanSatMoi == $"Điều chỉnh không phát sinh. Lý do: {model.LyDoDieuChinh}")
            model.BieuHienQuanSatMoi = null;
        return model;
    }

    // POST: PhieuNghiepVu/CreateDieuChinh
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDieuChinh(DieuChinhCreateViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        if (!isChuTrai && !isQuanLy) return Forbid();

        PhieuNghiepVu? existing = null;
        if (model.PhieuDieuChinhId.HasValue)
        {
            existing = await _context.PhieuNghiepVus.Include(p => p.ChiTietGhiNhans)
                .SingleOrDefaultAsync(p => p.PhieuId == model.PhieuDieuChinhId);
            if (existing == null || existing.LoaiPhieu != LoaiPhieuConstants.DieuChinh) return NotFound();
            if (existing.NguoiLapId != user.Id || !await _authService.CanManageLoAsync(User, existing.LoId))
                return Forbid();
            if (!TryGetCorrectionSourceId(existing, out var sourceId) || sourceId != model.PhieuGocId)
                return BadRequest();
            if (existing.TrangThai is not (TrangThaiPhieuConstants.Nhap or TrangThaiPhieuConstants.TraLai)
                || existing.RowVersion == null || model.RowVersionBase64 != Convert.ToBase64String(existing.RowVersion))
            {
                TempData["ErrorMessage"] = "Phiếu đã thay đổi hoặc không còn được sửa. Vui lòng tải lại.";
                return RedirectToAction(nameof(Details), new { id = existing.PhieuId });
            }
            model.MaPhieu = existing.MaPhieu;
            model.RequestKey = existing.RequestKey;
            ModelState.Remove(nameof(model.MaPhieu));
            ModelState.Remove(nameof(model.RequestKey));
        }
        else if (await _context.PhieuNghiepVus.AnyAsync(p => p.RequestKey == model.RequestKey))
        {
            TempData["ErrorMessage"] = "Yêu cầu điều chỉnh này đã được gửi trước đó.";
            return RedirectToAction(nameof(Details), new { id = model.PhieuGocId });
        }

        var phieuGoc = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == model.PhieuGocId);

        if (phieuGoc == null || (existing != null && phieuGoc.LoId != existing.LoId)) return NotFound();
        var loaiGoc = TicketSemantics.EffectiveKind(phieuGoc);
        if (!await _authService.CanManageLoAsync(User, phieuGoc.LoId)) return Forbid();

        if (phieuGoc.TrangThai != TrangThaiPhieuConstants.ChinhThuc || loaiGoc is not (LoaiPhieuConstants.MoLo or LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau or LoaiPhieuConstants.XuatBan or LoaiPhieuConstants.KiemDem))
        {
            TempData["ErrorMessage"] = "Phiếu gốc không đủ điều kiện điều chỉnh.";
            return RedirectToAction(nameof(Details), new { id = model.PhieuGocId });
        }

        var maPhieuNormalized = (model.MaPhieu ?? "").Trim().ToUpperInvariant();
        if (existing == null && await _context.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == maPhieuNormalized))
        {
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");
        }

        if (ModelState.IsValid)
        {
            bool directConfirm = existing == null && isChuTrai && model.XacNhanNgay;
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var phieu = new PhieuNghiepVu
                {
                    MaPhieu = maPhieuNormalized,
                    LoId = phieuGoc.LoId,
                    NguoiLapId = user.Id,
                    LoaiPhieu = LoaiPhieuConstants.DieuChinh,
                    TaoLuc = DateTime.Now,
                    TrangThai = directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan,
                    SoChungTu = phieuGoc.SoChungTu,
                    BenNhan = phieuGoc.BenNhan,
                    DuKienLuc = phieuGoc.DuKienLuc,
                    ThoiDiemThucHien = phieuGoc.ThoiDiemThucHien,
                    PhuongPhap = phieuGoc.PhuongPhap,
                    SucChuaTaiMo = phieuGoc.SucChuaTaiMo,
                    MaNguonNgoai = $"{CorrectionSourcePrefix}{phieuGoc.PhieuId}",
                    GhiChu = $"[Điều chỉnh từ {phieuGoc.MaPhieu}] Lý do: {model.LyDoDieuChinh.Trim()}",
                    RequestKey = model.RequestKey,
                    NguoiXacNhanId = directConfirm ? user.Id : null,
                    XacNhanLuc = directConfirm ? DateTime.Now : null
                };

                int stt = 1;
                if (loaiGoc == LoaiPhieuConstants.MoLo)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++,
                        LoaiGhiNhan = LoaiGhiNhanConstants.MoDan,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoCon = model.SoConMoi ?? 0,
                        SoKg = model.SoKgMoi,
                        NoiDung = $"Điều chỉnh mở đàn: {model.SoConMoi ?? 0} con, {(model.SoKgMoi ?? 0):N1} kg. Lý do: {model.LyDoDieuChinh.Trim()}"
                    });
                }
                else if (loaiGoc == LoaiPhieuConstants.XuatBan)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++,
                        LoaiGhiNhan = LoaiGhiNhanConstants.XuatDan,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoCon = model.SoConMoi ?? 0,
                        SoKg = model.SoKgMoi,
                        NoiDung = $"Điều chỉnh xuất bán: {model.SoConMoi ?? 0} con, {(model.SoKgMoi ?? 0):N1} kg. Lý do: {model.LyDoDieuChinh.Trim()}"
                    });
                }
                else if (loaiGoc == LoaiPhieuConstants.CanMau)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++,
                        LoaiGhiNhan = LoaiGhiNhanConstants.CanMau,
                        PhatSinhLuc = model.PhatSinhLuc,
                        SoCon = model.SoConMoi ?? 0,
                        SoKg = model.SoKgMoi,
                        NoiDung = $"Điều chỉnh cân mẫu: {model.SoConMoi ?? 0} con, {(model.SoKgMoi ?? 0):N1} kg. Lý do: {model.LyDoDieuChinh.Trim()}"
                    });
                }
                else if (loaiGoc == LoaiPhieuConstants.KiemDem)
                {
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = stt++, LoaiGhiNhan = LoaiGhiNhanConstants.KiemDem,
                        PhatSinhLuc = model.PhatSinhLuc, SoCon = model.SoConMoi,
                        NoiDung = model.LyDoDieuChinh.Trim()
                    });
                }
                else if (loaiGoc == LoaiPhieuConstants.ChamSoc)
                {
                    if (model.SoKgMoi.HasValue && model.SoKgMoi.Value > 0)
                    {
                        phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                        {
                            STT = stt++,
                            LoaiGhiNhan = LoaiGhiNhanConstants.Cam,
                            PhatSinhLuc = model.PhatSinhLuc,
                            SoKg = model.SoKgMoi.Value,
                            NoiDung = $"Điều chỉnh cấp {model.SoKgMoi.Value:N1} kg cám."
                        });
                    }
                    if (model.SoConMoi.HasValue && model.SoConMoi.Value > 0)
                    {
                        phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                        {
                            STT = stt++,
                            LoaiGhiNhan = LoaiGhiNhanConstants.Chet,
                            PhatSinhLuc = model.PhatSinhLuc,
                            SoCon = model.SoConMoi.Value,
                            NoiDung = $"Điều chỉnh heo chết: {model.SoConMoi.Value} con. Lý do: {model.LyDoDieuChinh.Trim()}"
                        });
                    }
                    if (!string.IsNullOrWhiteSpace(model.BieuHienQuanSatMoi))
                    {
                        phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                        {
                            STT = stt++,
                            LoaiGhiNhan = LoaiGhiNhanConstants.QuanSat,
                            PhatSinhLuc = model.PhatSinhLuc,
                            NoiDung = model.BieuHienQuanSatMoi.Trim()
                        });
                    }
                    if (!phieu.ChiTietGhiNhans.Any())
                    {
                        phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                        {
                            STT = stt++,
                            LoaiGhiNhan = LoaiGhiNhanConstants.QuanSat,
                            PhatSinhLuc = model.PhatSinhLuc,
                            NoiDung = $"Điều chỉnh không phát sinh. Lý do: {model.LyDoDieuChinh.Trim()}"
                        });
                    }
                }

                if (existing != null)
                {
                    await _context.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {existing.LoId}");
                    await _context.Entry(phieuGoc).ReloadAsync();
                    if (phieuGoc.TrangThai != TrangThaiPhieuConstants.ChinhThuc)
                        throw new InvalidOperationException("Phiếu gốc không còn đủ điều kiện điều chỉnh.");
                    if (!await _authService.CanManageLoAsync(User, existing.LoId)) return Forbid();
                }

                var correctionBatch = await _context.LoNuois.Include(l => l.Chuongs).SingleAsync(l => l.LoId == phieuGoc.LoId);
                var correctionError = TicketSemantics.ValidateReplacement(phieuGoc, phieu,
                    phieuGoc.SucChuaTaiMo ?? (correctionBatch.Chuongs.Count > 0 ? correctionBatch.TongSucChua : null));
                if (correctionError != null) throw new InvalidOperationException(correctionError);
                if (existing == null)
                    _context.PhieuNghiepVus.Add(phieu);
                else
                {
                    var previousRows = existing.ChiTietGhiNhans.ToDictionary(d => d.STT);
                    foreach (var row in phieu.ChiTietGhiNhans)
                    {
                        if (!previousRows.Remove(row.STT, out var previous))
                        {
                            existing.ChiTietGhiNhans.Add(row);
                            continue;
                        }

                        previous.LoaiGhiNhan = row.LoaiGhiNhan;
                        previous.PhatSinhLuc = row.PhatSinhLuc;
                        previous.SoCon = row.SoCon;
                        previous.SoKg = row.SoKg;
                        previous.NoiDung = row.NoiDung;
                    }
                    _context.ChiTietGhiNhans.RemoveRange(previousRows.Values);
                    existing.GhiChu = phieu.GhiChu;
                    existing.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
                    existing.NguoiXacNhanId = null;
                    existing.XacNhanLuc = null;
                    phieu = existing;
                }
                await _context.SaveChangesAsync();

                await _soPhatSinhService.AddAuditLogAsync(user.Id, phieu.PhieuId,
                    existing == null ? LichSuHanhDongConstants.TaoMoi : LichSuHanhDongConstants.GuiXacNhan,
                    existing == null
                        ? $"Lập phiếu điều chỉnh {phieu.MaPhieu} thay thế cho {phieuGoc.MaPhieu}."
                        : $"Sửa và gửi lại phiếu điều chỉnh {phieu.MaPhieu} để Chủ trại phê duyệt.");

                if (directConfirm)
                {
                    var (ok, err) = await _soPhatSinhService.PostDieuChinhPhieuAsync(phieu.PhieuId, phieuGoc.PhieuId, user.Id);
                    if (!ok) throw new Exception(err ?? "Lỗi khi ghi sổ điều chỉnh.");
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["SuccessMessage"] = directConfirm
                    ? $"Đã điều chỉnh số liệu thành công từ phiếu {phieuGoc.MaPhieu} sang {phieu.MaPhieu} (đã đảo bút toán cũ)."
                    : existing == null
                        ? $"Đã gửi phiếu điều chỉnh {phieu.MaPhieu} chờ Chủ trại phê duyệt."
                        : $"Đã gửi lại phiếu điều chỉnh {phieu.MaPhieu} chờ Chủ trại phê duyệt.";
                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Phiếu đã thay đổi. Vui lòng tải lại trước khi gửi.";
                return RedirectToAction(nameof(Details), new { id = existing?.PhieuId ?? phieuGoc.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", $"Không thể lưu phiếu điều chỉnh: {ex.Message}");
            }
        }

        ViewBag.IsChuTrai = isChuTrai;
        var display = BuildCorrectionForm(phieuGoc);
        model.LoId = display.LoId;
        model.MaLo = display.MaLo;
        model.MaPhieuGoc = display.MaPhieuGoc;
        model.LoaiPhieuGoc = display.LoaiPhieuGoc;
        model.SoConCu = display.SoConCu;
        model.SoKgCu = display.SoKgCu;
        return View("CreateDieuChinh", model);
    }

    private static string BuildChamSocSummaryNote(ChamSocCreateViewModel model, bool isDraft)
    {
        var parts = new List<string>();
        if (model.SoKgCam.HasValue && model.SoKgCam.Value > 0)
            parts.Add($"Cám: {model.SoKgCam.Value:0.#} kg");
        if (model.SoConChet.HasValue && model.SoConChet.Value > 0)
            parts.Add($"Chết: {model.SoConChet.Value} con");
        else if (model.DaKiemTraKhongChet)
            parts.Add("Chết: 0 con");
        if (!string.IsNullOrWhiteSpace(model.BieuHienQuanSat))
            parts.Add($"Quan sát: {model.BieuHienQuanSat.Trim()}");
        else if (model.DaKiemTraKhongQuanSat)
            parts.Add("Quan sát: Bình thường");

        if (parts.Count == 0)
            return isDraft ? "Bản nháp phiếu chăm sóc ca trực" : "Phiếu chăm sóc hằng ngày";

        return string.Join(" | ", parts);
    }

    private async Task<DateTime> NormalizeChamSocTimeAfterMoDanAsync(long loId, DateTime phatSinhLuc)
    {
        var moDanTime = await _context.ChiTietGhiNhans
            .Where(c => c.PhieuNghiepVu != null
                     && c.PhieuNghiepVu.LoId == loId
                     && (c.PhieuNghiepVu.LoaiPhieu == LoaiPhieuConstants.MoLo || c.PhieuNghiepVu.LoaiPhieu == LoaiPhieuConstants.DieuChinh)
                     && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                     && c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
            .OrderBy(c => c.PhatSinhLuc)
            .Select(c => (DateTime?)c.PhatSinhLuc)
            .FirstOrDefaultAsync();

        if (moDanTime.HasValue && phatSinhLuc.Date == moDanTime.Value.Date && phatSinhLuc <= moDanTime.Value)
        {
            var adjusted = moDanTime.Value.AddMinutes(1);
            return adjusted <= DateTime.Now.AddMinutes(5) ? adjusted : moDanTime.Value.AddSeconds(1);
        }

        return phatSinhLuc;
    }

    private async Task UpdateDailyCheckFlagsAsync(long loId, DateTime date, bool hasCam, bool hasChet, bool hasQuanSat)
    {
        var nhatKy = await _context.NhatKyNgays.FirstOrDefaultAsync(n => n.LoId == loId && n.Ngay == date);
        if (nhatKy == null)
        {
            nhatKy = new NhatKyNgay
            {
                LoId = loId,
                Ngay = date,
                DaKiemTraCam = hasCam,
                DaKiemTraChet = hasChet,
                DaKiemTraQuanSat = hasQuanSat
            };
            _context.NhatKyNgays.Add(nhatKy);
        }
        else
        {
            if (hasCam) nhatKy.DaKiemTraCam = true;
            if (hasChet) nhatKy.DaKiemTraChet = true;
            if (hasQuanSat) nhatKy.DaKiemTraQuanSat = true;
        }

        await _context.SaveChangesAsync();
    }
}
