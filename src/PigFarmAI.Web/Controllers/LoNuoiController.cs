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
public class LoNuoiController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;
    private readonly ISoPhatSinhService _soPhatSinhService;
    private readonly ILoNuoiExcelImportService _excelImportService;
    private readonly ILivestockMetricService _metricService;

    public LoNuoiController(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager,
        ILivestockAuthorizationService authService,
        ISoPhatSinhService soPhatSinhService,
        ILoNuoiExcelImportService excelImportService,
        ILivestockMetricService metricService)
    {
        _context = context;
        _userManager = userManager;
        _authService = authService;
        _soPhatSinhService = soPhatSinhService;
        _excelImportService = excelImportService;
        _metricService = metricService;
    }

    // GET: LoNuoi
    public async Task<IActionResult> Index(string? q = null, string? status = null, int pageNumber = 1, int pageSize = 10)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        var baseQuery = _context.LoNuois.AsNoTracking();
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            baseQuery = baseQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        q = q?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            const string searchCollation = "Latin1_General_100_CI_AI";
            var term = q.Replace('đ', 'd').Replace('Đ', 'D');
            baseQuery = baseQuery.Where(l =>
                EF.Functions.Collate(l.MaLo.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term) ||
                (l.GhiChu != null && EF.Functions.Collate(l.GhiChu.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term)) ||
                l.Chuongs.Any(c =>
                    EF.Functions.Collate(c.MaChuong.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term) ||
                    EF.Functions.Collate(c.TenChuong.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term)));
        }

        var activeCount = await baseQuery.CountAsync(l => l.DangHoatDong);
        var closedCount = await baseQuery.CountAsync(l => !l.DangHoatDong);

        var query = baseQuery;
        if (status == "active") query = query.Where(l => l.DangHoatDong);
        if (status == "closed") query = query.Where(l => !l.DangHoatDong);

        var normalizedPageSize = pageSize is 10 or 20 or 50 ? pageSize : 10;
        var total = await query.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)normalizedPageSize));
        var page = Math.Clamp(pageNumber, 1, pageCount);
        var now = DateTime.Now;
        var rows = await query
            .OrderByDescending(l => l.NgayTao)
            .ThenByDescending(l => l.LoId)
            .Skip((page - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(l => new
            {
                l.LoId,
                l.MaLo,
                l.GhiChu,
                l.NgayTao,
                l.DangHoatDong,
                Barns = l.Chuongs.OrderBy(c => c.MaChuong).Select(c => new { c.ChuongId, c.MaChuong, c.TenChuong, c.SucChua }).ToList(),
                StaffCount = l.PhanCongs.Count(p => p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
            })
            .ToListAsync();

        var pageLoIds = rows.Select(r => r.LoId).ToList();
        var (stocksByLo, barnCounts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, pageLoIds);

        var items = rows.Select(l => new LoNuoiViewModel
        {
            LoId = l.LoId,
            MaLo = l.MaLo,
            GhiChu = l.GhiChu,
            NgayTao = l.NgayTao,
            DangHoatDong = l.DangHoatDong,
            TenChuong = string.Join(", ", l.Barns.Select(c => c.TenChuong)),
            MaChuong = string.Join(", ", l.Barns.Select(c => c.MaChuong)),
            SucChuaChuong = l.Barns.Sum(c => c.SucChua),
            SoConHienTai = stocksByLo.GetValueOrDefault(l.LoId).Count,
            BarnStocks = l.Barns.Select(c => new BarnStockRow(
                c.MaChuong,
                c.TenChuong,
                c.SucChua,
                barnCounts.GetValueOrDefault((l.LoId, c.ChuongId)))).ToList(),
            SoNhanSuPhanCong = l.StaffCount
        }).ToList();

        var pageTotalPigs = items.Sum(i => i.SoConHienTai);
        var pageTotalCapacity = items.Sum(i => i.SucChuaChuong);
        var pageTotalBarns = items.Sum(i => i.BarnStocks.Count);
        var pageUnconfirmedSplit = items.Count(i => i.DangHoatDong && i.BarnStocks.Count > 1 && i.BarnStocks.Any(b => !b.Count.HasValue));

        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = User.IsInRole(AppRoles.QuanLy);
        return View(new LoNuoiIndexViewModel(
            items,
            q,
            status,
            page,
            pageCount,
            total,
            normalizedPageSize,
            activeCount,
            closedCount,
            pageTotalPigs,
            pageTotalCapacity,
            pageTotalBarns,
            pageUnconfirmedSplit));
    }

    // GET: LoNuoi/Details/5 (Kiểm tra truy cập trực tiếp bằng URL)
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        // Kiểm tra quyền truy cập lô trực tiếp bằng URL
        var canAccess = await _authService.CanAccessLoAsync(User, id.Value);
        if (!canAccess)
        {
            return Forbid(); // Chặn URL trực tiếp nếu không thuộc phân công
        }

        var loNuoi = await _context.LoNuois
            .Include(l => l.Chuongs)
            .Include(l => l.PhanCongs)
                .ThenInclude(p => p.NguoiDung)
            .FirstOrDefaultAsync(m => m.LoId == id);

        if (loNuoi == null) return NotFound();

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        var isQuanLy = User.IsInRole(AppRoles.QuanLy);
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;

        var chiTiets = await _context.ChiTietGhiNhans
            .Where(c => c.PhieuNghiepVu!.LoId == loNuoi.LoId && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .ToListAsync();

        var (stocks, barnCounts) = await BarnStock.LoadAsync(_context, _soPhatSinhService, [loNuoi.LoId]);
        ViewBag.SoDanHienTai = stocks[loNuoi.LoId].Count;
        ViewBag.BarnStocks = BarnStock.Describe(loNuoi, barnCounts);
        ViewBag.TongMoDan = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoCon ?? 0);
        ViewBag.TongChet = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(c => c.SoCon ?? 0);
        ViewBag.TongXuatBan = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(c => c.SoCon ?? 0);
        ViewBag.TongCamKg = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg ?? 0m);

        var moLoPhieu = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.LoId == loNuoi.LoId
                && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                && (p.LoaiPhieu == LoaiPhieuConstants.MoLo || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan))));

        var canMauGanNhat = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == loNuoi.LoId
                && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                && (p.LoaiPhieu == LoaiPhieuConstants.CanMau || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau))))
            .OrderByDescending(p => p.ChiTietGhiNhans.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau).Max(d => (DateTime?)d.PhatSinhLuc))
            .FirstOrDefaultAsync();

        var xuatBanPhieu = await _context.PhieuNghiepVus
            .Where(p => p.LoId == loNuoi.LoId && p.LoaiPhieu == LoaiPhieuConstants.XuatBan && p.TrangThai != TrangThaiPhieuConstants.Huy)
            .OrderByDescending(p => p.TaoLuc)
            .FirstOrDefaultAsync();

        ViewBag.NguonGiong = moLoPhieu?.BenNhan;
        var moLoDetail = moLoPhieu?.ChiTietGhiNhans.FirstOrDefault();
        ViewBag.TongKgGiong = moLoDetail?.SoKg;
        decimal? trongLuongGiongBinhQuan = (moLoDetail?.SoCon > 0 && moLoDetail.SoKg.HasValue) ? Math.Round(moLoDetail.SoKg.Value / moLoDetail.SoCon.Value, 1) : (decimal?)null;
        ViewBag.TrongLuongGiongBinhQuan = trongLuongGiongBinhQuan;

        var cmDetail = canMauGanNhat?.ChiTietGhiNhans.FirstOrDefault();
        ViewBag.NgayCanMauGanNhat = cmDetail?.PhatSinhLuc;
        ViewBag.TrongLuongCanMauBinhQuan = (cmDetail?.SoCon > 0 && cmDetail.SoKg.HasValue) ? Math.Round(cmDetail.SoKg.Value / cmDetail.SoCon.Value, 2) : (decimal?)null;

        DateTime? duKienXuat = xuatBanPhieu?.DuKienLuc;
        if (!duKienXuat.HasValue && moLoDetail != null)
        {
            duKienXuat = moLoDetail.PhatSinhLuc.AddDays(125);
        }
        ViewBag.DuKienXuatBan = duKienXuat;

        // Lịch sử cân mẫu và chỉ số tăng trọng
        var allCanMauPhieus = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == loNuoi.LoId && (p.LoaiPhieu == LoaiPhieuConstants.CanMau || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau))) && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .OrderBy(p => p.TaoLuc)
            .ToListAsync();

        DateTime? startDate = moLoDetail?.PhatSinhLuc;
        int soNgayNuoi = startDate.HasValue ? _metricService.CalculateAgeInDays(startDate.Value, DateTime.Today) : 0;
        ViewBag.SoNgayNuoi = soNgayNuoi;

        var canMauHistory = new List<DotCanMauHistoryItem>();
        decimal? previousWeight = trongLuongGiongBinhQuan;
        DateTime? previousDate = startDate;

        foreach (var p in allCanMauPhieus)
        {
            var ct = p.ChiTietGhiNhans.FirstOrDefault(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau);
            if (ct == null || (ct.SoCon ?? 0) <= 0 || (ct.SoKg ?? 0) <= 0) continue;

            int soCon = ct.SoCon!.Value;
            decimal tongKg = ct.SoKg!.Value;
            decimal avgKg = Math.Round(tongKg / soCon, 1);
            int ngayTuoi = startDate.HasValue ? Math.Max(0, (int)(ct.PhatSinhLuc.Date - startDate.Value.Date).TotalDays) : 0;

            decimal? diffKg = previousWeight.HasValue ? avgKg - previousWeight.Value : null;
            decimal? adg = null;
            if (diffKg.HasValue && previousDate.HasValue)
            {
                int days = Math.Max(1, (int)(ct.PhatSinhLuc.Date - previousDate.Value.Date).TotalDays);
                adg = Math.Round((diffKg.Value / days) * 1000m, 1); // g / con / ngày
            }

            canMauHistory.Add(new DotCanMauHistoryItem
            {
                PhieuId = p.PhieuId,
                MaPhieu = p.MaPhieu,
                NgayCan = ct.PhatSinhLuc,
                NgayTuoiNuoi = ngayTuoi,
                SoConCanMau = soCon,
                TongKhoiLuongMauKg = tongKg,
                TrongLuongBinhQuanKg = avgKg,
                TangTrongKgSoVoiTruoc = diffKg,
                AdgGramNgay = adg,
                PhuongPhap = p.PhuongPhap,
                GhiChu = p.GhiChu
            });

            previousWeight = avgKg;
            previousDate = ct.PhatSinhLuc;
        }

        ViewBag.CanMauHistory = canMauHistory;

        int tongMoDan = ViewBag.TongMoDan is int md ? md : 0;
        int tongChet = ViewBag.TongChet is int c ? c : 0;

        // Trọng lượng bình quân hiện tại ước tính (thống nhất qua ILivestockMetricService)
        decimal currentAvgWeight = _metricService.EstimateCurrentWeightKg(previousWeight, trongLuongGiongBinhQuan, soNgayNuoi, tongMoDan)
            ?? (trongLuongGiongBinhQuan ?? LivestockMetricService.DefaultStarterWeightKg);
        ViewBag.TrongLuongHienTaiUocTinh = currentAvgWeight;

        // Whole-period ADG uses the opening weight and the date of the latest measurement.
        decimal? adgAverage = startDate.HasValue && previousDate.HasValue
            ? _metricService.CalculateAdgGramPerDay(previousWeight, trongLuongGiongBinhQuan,
                _metricService.CalculateAgeInDays(startDate.Value, previousDate.Value)) : null;
        ViewBag.AdgAverage = adgAverage;

        // Hao hụt (dùng decimal để khớp với unboxing decimal? tại Views/LoNuoi/Details.cshtml)
        decimal tyLeHaoHut = (decimal)_metricService.CalculateMortalityRatePercent(tongMoDan, tongChet);
        ViewBag.TyLeHaoHut = tyLeHaoHut;

        var fcr = await LoadFcrAsync(loNuoi, chiTiets);
        ViewBag.FcrEstimated = fcr?.Value;
        ViewBag.FcrReading = fcr;

        ViewBag.CanDeleteBatch = isChuTrai && !await BatchDeletionGuard.HasActivityAsync(_context, loNuoi.LoId, HttpContext.RequestAborted);
        if (isChuTrai || isQuanLy)
        {
            ViewBag.LifecycleProposals = await LifecycleTickets(loNuoi.LoId).AsNoTracking()
                .Include(p => p.NguoiLap).Include(p => p.NguoiXacNhan)
                .OrderByDescending(p => p.PhieuId).Take(10).ToListAsync();
            ViewBag.CanProposeLifecycle = isChuTrai || !loNuoi.DangHoatDong ||
                await _authService.CanManageLoAsync(User, loNuoi.LoId);
        }
        ViewBag.CanManageLo = await _authService.CanManageLoAsync(User, loNuoi.LoId);
        return View(loNuoi);
    }

    // GET: LoNuoi/Settlement/5 (Biên bản Nghiệm thu & Quyết toán Lô nuôi)
    [Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
    public async Task<IActionResult> Settlement(long? id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (id == null) return NotFound();
        if (!await _authService.CanAccessLoAsync(User, id.Value)) return Forbid();

        var loNuoi = await _context.LoNuois
            .Include(l => l.Chuongs)
            .FirstOrDefaultAsync(l => l.LoId == id.Value);
        if (loNuoi == null) return NotFound();

        var ledger = await FcrPeriod.LoadLedgerAsync(_context, loNuoi.LoId, HttpContext.RequestAborted);
        var movements = FcrPeriod.GetEffectiveLedgerDetails(ledger);
        var chiTiets = await _context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.PhieuNghiepVu != null
                     && c.PhieuNghiepVu.LoId == loNuoi.LoId
                     && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                     && c.LoaiGhiNhan != LoaiGhiNhanConstants.MoDan
                     && c.LoaiGhiNhan != LoaiGhiNhanConstants.Chet
                     && c.LoaiGhiNhan != LoaiGhiNhanConstants.XuatDan)
            .ToListAsync(HttpContext.RequestAborted);
        chiTiets.AddRange(movements);

        var opening = movements.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).ToList();
        var sales = movements.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).ToList();
        int tongMoDan = opening.Sum(c => c.SoCon ?? 0);
        decimal tongKgGiong = opening.Sum(c => c.SoKg ?? 0m);
        int tongChet = movements.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(c => c.SoCon ?? 0);
        int tongXuatBan = sales.Sum(c => c.SoCon ?? 0);
        decimal tongKgXuat = sales.Sum(c => c.SoKg ?? 0m);
        int soDanHienTai = tongMoDan - tongChet - tongXuatBan;
        decimal tongCamKg = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg ?? 0m);

        var startDate = opening.Min(c => (DateTime?)c.PhatSinhLuc) ?? loNuoi.NgayTao;
        var endDate = loNuoi.DangHoatDong ? DateTime.Today : (chiTiets.OrderByDescending(c => c.PhatSinhLuc).Select(c => (DateTime?)c.PhatSinhLuc).FirstOrDefault() ?? DateTime.Today);
        int soNgayNuoi = _metricService.CalculateAgeInDays(startDate, endDate);

        decimal? tlGiongBq = (tongMoDan > 0 && tongKgGiong > 0) ? Math.Round(tongKgGiong / tongMoDan, 2) : null;
        var canMauCuoi = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau && c.SoCon > 0 && c.SoKg > 0)
            .OrderByDescending(c => c.PhatSinhLuc).ThenByDescending(c => c.ChiTietId).FirstOrDefault();
        decimal? tlCanMau = canMauCuoi != null ? Math.Round(canMauCuoi.SoKg!.Value / canMauCuoi.SoCon!.Value, 1) : null;
        decimal? tlHienTai = !loNuoi.DangHoatDong && tongXuatBan > 0 && tongKgXuat > 0
            ? Math.Round(tongKgXuat / tongXuatBan, 1)
            : _metricService.EstimateCurrentWeightKg(tlCanMau, tlGiongBq, soNgayNuoi, tongMoDan);

        var feed = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam)
            .Select(c => (c.PhatSinhLuc, c.SoKg ?? 0m));
        var fcr = FcrPeriod.CalculateFromEffectiveDetails(loNuoi.DangHoatDong, movements, feed, canMauCuoi);
        double tyLeSong = _metricService.CalculateSurvivalRatePercent(tongMoDan, tongChet);
        double tyLeChet = _metricService.CalculateMortalityRatePercent(tongMoDan, tongChet);

        ViewBag.SoDanHienTai = soDanHienTai;
        ViewBag.TongMoDan = tongMoDan;
        ViewBag.TongKgGiong = tongKgGiong;
        ViewBag.TrongLuongGiongBq = tlGiongBq;
        ViewBag.TongChet = tongChet;
        ViewBag.TongXuatBan = tongXuatBan;
        ViewBag.TongKgXuat = tongKgXuat;
        ViewBag.TongCamKg = tongCamKg;
        ViewBag.SoNgayNuoi = soNgayNuoi;
        ViewBag.StartDate = startDate;
        ViewBag.EndDate = endDate;
        ViewBag.TrongLuongBinhQuan = tlHienTai;
        ViewBag.Fcr = fcr?.Value;
        ViewBag.FcrReading = fcr;
        ViewBag.TyLeSong = tyLeSong;
        ViewBag.TyLeChet = tyLeChet;

        ViewBag.CanManageLo = await _authService.CanManageLoAsync(User, loNuoi.LoId);
        return View(loNuoi);
    }

    private async Task<FcrReading?> LoadFcrAsync(LoNuoi batch, List<ChiTietGhiNhan> details)
    {
        var entries = await FcrPeriod.LoadLedgerAsync(_context, batch.LoId, HttpContext.RequestAborted);
        var lastSample = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau && d.SoCon > 0 && d.SoKg > 0)
            .OrderByDescending(d => d.PhatSinhLuc).ThenByDescending(d => d.ChiTietId).FirstOrDefault();
        var feed = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam)
            .Select(d => (d.PhatSinhLuc, d.SoKg ?? 0m));

        return FcrPeriod.Calculate(batch.DangHoatDong, entries, feed, lastSample);
    }

    public async Task<IActionResult> Create()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        await LoadBarnOptionsAsync();
        return View(new LoNuoiViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Create(LoNuoiViewModel model) => SaveBatchAsync(null, model);

    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var batch = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == id);
        if (batch == null) return NotFound();

        var model = new LoNuoiViewModel
        {
            LoId = batch.LoId,
            ChuongIds = batch.Chuongs.Select(c => c.ChuongId).ToList(),
            MaLo = batch.MaLo,
            GhiChu = batch.GhiChu,
            DangHoatDong = batch.DangHoatDong
        };
        await LoadBarnOptionsAsync(id, model.ChuongIds);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(long id, LoNuoiViewModel model)
        => id != model.LoId ? Task.FromResult<IActionResult>(NotFound()) : SaveBatchAsync(id, model);

    private async Task<IActionResult> SaveBatchAsync(long? id, LoNuoiViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            var batch = new LoNuoi();
            if (id.HasValue)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {id.Value}");

                var existing = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == id.Value);
                if (existing == null) return NotFound();
                batch = existing;
            }

            if (id.HasValue && batch.DangHoatDong != model.DangHoatDong)
                ModelState.AddModelError(nameof(model.DangHoatDong), "Dùng đề xuất vòng đời để kết thúc hoặc mở lại lô.");

            var barns = await ValidateBarnsAsync(model.ChuongIds, id, model.DangHoatDong);
            if (id.HasValue && batch.Chuongs.Count == 0 && barns.Count > 0 &&
                barns.Sum(c => (long)c.SucChua) < await _soPhatSinhService.GetCurrentStockAsync(id.Value))
            {
                ModelState.AddModelError(nameof(model.ChuongIds), "Tổng sức chứa của các chuồng đã chọn thấp hơn tồn đàn hiện tại.");
            }
            var code = model.MaLo.Trim().ToUpperInvariant();
            if (await _context.LoNuois.AnyAsync(l => l.LoId != id && l.MaLo == code))
                ModelState.AddModelError(nameof(model.MaLo), $"Mã lô '{code}' đã được sử dụng.");

            if (id.HasValue && await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == id.Value && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc))
            {
                var selected = model.ChuongIds.ToHashSet();
                if (batch.Chuongs.Any(c => !selected.Contains(c.ChuongId)) ||
                    batch.DangHoatDong != model.DangHoatDong ||
                    (!batch.DangHoatDong && selected.Count != batch.Chuongs.Count))
                {
                    ModelState.AddModelError("", "Lô đã có nghiệp vụ chính thức. Chỉ có thể bổ sung chuồng cho lô đang hoạt động. Hãy dùng chức năng kết thúc hoặc mở lại lô để đổi trạng thái.");
                }
            }

            if (ModelState.IsValid)
            {
                batch.Chuongs = barns;
                batch.MaLo = code;
                batch.GhiChu = model.GhiChu?.Trim();
                batch.DangHoatDong = model.DangHoatDong;
                if (!id.HasValue) _context.LoNuois.Add(batch);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["SuccessMessage"] = $"Đã lưu hồ sơ lô nuôi {batch.MaLo}.";
                return RedirectToAction(nameof(Index));
            }
        }

        await LoadBarnOptionsAsync(id, model.ChuongIds);
        return View(id.HasValue ? nameof(Edit) : nameof(Create), model);
    }

    private async Task LoadBarnOptionsAsync(long? batchId = null, List<long>? selectedIds = null)
    {
        selectedIds ??= [];
        var selectedSet = selectedIds.ToHashSet();
        var barns = await _context.Chuongs.AsNoTracking()
            .Where(c => (c.DangHoatDong && !c.LoNuois.Any(l => l.LoId != batchId && l.DangHoatDong)) ||
                c.LoNuois.Any(l => l.LoId == batchId) || selectedIds.Contains(c.ChuongId))
            .OrderBy(c => c.MaChuong)
            .Select(c => new
            {
                c.ChuongId,
                c.MaChuong,
                c.TenChuong,
                c.SucChua,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();
        ViewBag.ChuongList = new MultiSelectList(barns, "ChuongId", "TenHienThi", selectedIds);
        ViewBag.BarnOptionItems = barns
            .Select(b => new BarnOptionItem(b.ChuongId, b.MaChuong, b.TenChuong, b.SucChua, selectedSet.Contains(b.ChuongId)))
            .ToList();
    }

    // Call inside the transaction so concurrent assignments and barn status changes use the same locks.
    private async Task<List<Chuong>> ValidateBarnsAsync(IEnumerable<long> selectedIds, long? batchId, bool active)
    {
        var ids = selectedIds.Distinct().Order().ToList();
        foreach (var barnId in ids)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT ChuongId FROM Chuong WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {barnId}");
        }

        var barns = await _context.Chuongs.Where(c => ids.Contains(c.ChuongId)).ToListAsync();
        if (ids.Count == 0 || barns.Count != ids.Count ||
            await _context.Chuongs.AnyAsync(c => ids.Contains(c.ChuongId) && !c.DangHoatDong &&
                (active || !c.LoNuois.Any(l => l.LoId == batchId))))
        {
            ModelState.AddModelError(nameof(LoNuoiViewModel.ChuongIds), "Vui lòng chọn ít nhất một chuồng hợp lệ.");
        }

        if (active && await _context.Chuongs.AnyAsync(c => ids.Contains(c.ChuongId) &&
            c.LoNuois.Any(l => l.LoId != batchId && l.DangHoatDong)))
        {
            ModelState.AddModelError(nameof(LoNuoiViewModel.ChuongIds), "Có chuồng đã được gán cho lô khác đang hoạt động.");
        }

        return barns;
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        if (await _authService.IsAdminRestrictedAsync(User) || !await _authService.CanManageBarnsAndBatchesAsync(User))
            return Forbid();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {id}", ct);
            var batch = await _context.LoNuois.FindAsync([id], ct);
            if (batch == null) return NotFound();
            if (await BatchDeletionGuard.HasActivityAsync(_context, id, ct))
            {
                TempData["ErrorMessage"] = "Lô đã có hồ sơ nghiệp vụ. Hãy giữ lô để tra cứu hoặc dùng chức năng kết thúc lô.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.LoNuois.Remove(batch);
            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, "XOA_LO", $"Xóa lô chưa có nghiệp vụ {batch.MaLo} (#{id}).");
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            TempData["SuccessMessage"] = $"Đã xóa lô {batch.MaLo}.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
        {
            TempData["ErrorMessage"] = "Không thể xóa lô vì dữ liệu đã thay đổi hoặc còn hồ sơ liên quan.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
    public async Task<IActionResult> ProposeLifecycle(long id, bool endBatch, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return Forbid();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!await _authService.CanAccessLoAsync(User, id)) return Forbid();

        await using var tx = await _context.Database.BeginTransactionAsync();
        await LockLifecycleBatchAsync(id);
        var batch = await _context.LoNuois.FindAsync(id);
        if (batch == null) return NotFound();
        if (batch.DangHoatDong && !await _authService.CanManageLoAsync(User, id)) return Forbid();
        if (batch.DangHoatDong != endBatch)
            return LifecycleError(id, "Trạng thái lô đã thay đổi. Vui lòng tải lại trước khi gửi đề xuất.");

        var reason = lyDo?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 400)
            return LifecycleError(id, "Nhập lý do đề xuất từ 1 đến 400 ký tự.");

        if (await LifecycleTickets(id).AnyAsync(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan))
            return LifecycleError(id, "Lô đã có đề xuất đang chờ duyệt.");

        var proposal = new PhieuNghiepVu
        {
            LoId = id,
            MaPhieu = $"VD-{Guid.NewGuid():N}",
            LoaiPhieu = endBatch ? LoaiPhieuConstants.KetThucLo : LoaiPhieuConstants.MoLaiLo,
            NguoiLapId = user.Id,
            TrangThai = TrangThaiPhieuConstants.ChoXacNhan,
            GhiChu = reason
        };
        _context.PhieuNghiepVus.Add(proposal);
        await _context.SaveChangesAsync();
        await _soPhatSinhService.AddAuditLogAsync(user.Id, proposal.PhieuId, LichSuHanhDongConstants.GuiXacNhan,
            endBatch ? "Đề xuất kết thúc lô." : "Đề xuất mở lại lô.");
        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["SuccessMessage"] = "Đã gửi đề xuất chờ Chủ trại duyệt.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> ReviewLifecycle(long id, long proposalId, bool approve, string? lyDo)
    {
        if (!await _authService.CanManageBarnsAndBatchesAsync(User) ||
            await _authService.IsAdminRestrictedAsync(User)) return Forbid();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        await using var tx = await _context.Database.BeginTransactionAsync();
        await LockLifecycleBatchAsync(id);
        var batch = await _context.LoNuois.Include(l => l.PhanCongs).Include(l => l.Chuongs)
            .SingleOrDefaultAsync(l => l.LoId == id);
        if (batch == null) return NotFound();

        var proposal = await LifecycleTickets(id).SingleOrDefaultAsync(p => p.PhieuId == proposalId);
        if (proposal == null) return NotFound();
        if (proposal.TrangThai != TrangThaiPhieuConstants.ChoXacNhan)
            return LifecycleError(id, "Đề xuất đã được xử lý.");

        var now = DateTime.Now;
        var endBatch = proposal.LoaiPhieu == LoaiPhieuConstants.KetThucLo;
        if (approve)
        {
            if (batch.DangHoatDong != endBatch)
                return LifecycleError(id, "Trạng thái lô đã thay đổi. Hãy từ chối đề xuất này và lập đề xuất mới nếu cần.");

            if (endBatch)
            {
                var hasUnfinished = await _context.PhieuNghiepVus.AnyAsync(p =>
                    p.LoId == id && p.PhieuId != proposalId &&
                    (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai));
                if (hasUnfinished)
                    return LifecycleError(id, "Lô còn phiếu nghiệp vụ chưa hoàn tất.");
                if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == id && n.ChotLuc == null))
                    return LifecycleError(id, "Lô còn nhật ký ngày chưa chốt.");
                if (await StockReconciliation.HasUnresolvedAsync(_context, _soPhatSinhService, id))
                    return LifecycleError(id, "Lô còn kiểm đếm chưa đối chiếu hoặc lệch số sổ.");
                if (await _soPhatSinhService.GetCurrentStockAsync(id) != 0)
                    return LifecycleError(id, "Chỉ có thể kết thúc lô khi tồn đàn bằng 0.");

                var assignments = batch.PhanCongs.Where(p => p.DenLuc == null || p.DenLuc > now).ToList();
                _context.PhanCongs.RemoveRange(assignments.Where(p => p.TuLuc >= now));
                foreach (var assignment in assignments.Where(p => p.TuLuc < now))
                    assignment.DenLuc = now;
            }
            else
            {
                await ValidateBarnsAsync(batch.Chuongs.Select(c => c.ChuongId), id, active: true);
                if (!ModelState.IsValid)
                    return LifecycleError(id, string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            }
            batch.DangHoatDong = !endBatch;
        }
        else
        {
            var reason = lyDo?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length > 400)
                return LifecycleError(id, "Nhập lý do từ chối từ 1 đến 400 ký tự.");
            proposal.GhiChu = $"{proposal.GhiChu}\nLý do từ chối: {reason}";
        }

        proposal.TrangThai = approve ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.Huy;
        proposal.NguoiXacNhanId = user.Id;
        proposal.XacNhanLuc = now;
        var decision = approve ? (endBatch ? "Đã duyệt kết thúc lô." : "Đã duyệt mở lại lô.") : "Đã từ chối đề xuất.";
        await _soPhatSinhService.AddAuditLogAsync(user.Id, proposal.PhieuId,
            approve ? LichSuHanhDongConstants.PheDuyet : LichSuHanhDongConstants.Huy,
            approve ? decision : $"{decision} Lý do: {lyDo?.Trim()}");
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["SuccessMessage"] = decision;
        return RedirectToAction(nameof(Details), new { id });
    }

    private IQueryable<PhieuNghiepVu> LifecycleTickets(long id) => _context.PhieuNghiepVus.Where(p =>
        p.LoId == id && (p.LoaiPhieu == LoaiPhieuConstants.KetThucLo || p.LoaiPhieu == LoaiPhieuConstants.MoLaiLo));

    private Task LockLifecycleBatchAsync(long id) => _context.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT LoId FROM LoNuoi WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {id}");

    private IActionResult LifecycleError(long id, string message)
    {
        TempData["ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ==========================================
    // NHẬP EXCEL LÔ NUÔI (SHEET 2) - DÀNH CHO CHỦ TRẠI
    // ==========================================

    // GET: LoNuoi/NhapExcel
    public async Task<IActionResult> NhapExcel(Guid? token)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        LoNuoiImportPreview? preview = null;
        if (token.HasValue)
        {
            preview = _excelImportService.GetPreview(token.Value, user.Id);
        }

        ViewBag.IsChuTrai = true;
        return View(preview);
    }

    // GET: LoNuoi/DownloadExcelTemplate
    public async Task<IActionResult> DownloadExcelTemplate()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var bytes = await _excelImportService.BuildTemplateAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "PigFarmAI_Mau_Nhap_Lo_Heo.xlsx");
    }

    // POST: LoNuoi/PreviewExcel
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewExcel(IFormFile? file)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (file == null || file.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn tệp Excel (.xlsx) trước khi tải lên.";
            return RedirectToAction(nameof(NhapExcel));
        }

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Chỉ chấp nhận tệp định dạng Excel (.xlsx).";
            return RedirectToAction(nameof(NhapExcel));
        }

        if (file.Length > 10 * 1024 * 1024)
        {
            TempData["ErrorMessage"] = "Dung lượng tệp vượt quá giới hạn 10MB.";
            return RedirectToAction(nameof(NhapExcel));
        }

        using var stream = file.OpenReadStream();
        var preview = await _excelImportService.PreviewAsync(stream, file.FileName, user.Id);

        ViewBag.IsChuTrai = true;
        return View(nameof(NhapExcel), preview);
    }

    // POST: LoNuoi/ConfirmImportExcel
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmImportExcel(Guid token, bool xacNhanNgay = false)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var result = await _excelImportService.CommitAsync(token, user.Id, xacNhanNgay);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Có lỗi xảy ra khi nhập dữ liệu từ Excel.";
            return RedirectToAction(nameof(NhapExcel));
        }

        return RedirectToAction(nameof(KetQuaNhapExcel), new { token });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> CancelExcelImport(Guid token, CancellationToken ct)
    {
        if (await _authService.IsAdminRestrictedAsync(User) || !await _authService.CanManageBarnsAndBatchesAsync(User))
            return Forbid();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var error = await _excelImportService.CancelAsync(token, user.Id, ct);
        if (error != null)
        {
            TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(KetQuaNhapExcel), new { token });
        }
        TempData["SuccessMessage"] = "Đã hủy lần nhập Excel.";
        return RedirectToAction(nameof(NhapExcel));
    }

    // GET: LoNuoi/KetQuaNhapExcel
    public async Task<IActionResult> KetQuaNhapExcel(Guid token)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var result = _excelImportService.GetResult(token, user.Id);
        if (result == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy kết quả của phiên nhập dữ liệu hoặc phiên đã hết hạn.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.IsChuTrai = true;
        return View(result);
    }
}
