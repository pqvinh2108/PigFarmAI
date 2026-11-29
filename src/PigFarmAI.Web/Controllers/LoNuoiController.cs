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
    public async Task<IActionResult> Index(string? q = null, string? status = null, int pageNumber = 1)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        var query = _context.LoNuois.AsNoTracking();
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(l => permittedLoIds.Contains(l.LoId));
        }

        q = q?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            const string searchCollation = "Latin1_General_100_CI_AI";
            var term = q.Replace('đ', 'd').Replace('Đ', 'D');
            query = query.Where(l =>
                EF.Functions.Collate(l.MaLo.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term) ||
                (l.GhiChu != null && EF.Functions.Collate(l.GhiChu.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term)) ||
                l.Chuongs.Any(c =>
                    EF.Functions.Collate(c.MaChuong.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term) ||
                    EF.Functions.Collate(c.TenChuong.Replace("đ", "d").Replace("Đ", "D"), searchCollation).Contains(term)));
        }
        if (status == "active") query = query.Where(l => l.DangHoatDong);
        if (status == "closed") query = query.Where(l => !l.DangHoatDong);

        const int pageSize = 10;
        var total = await query.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var page = Math.Clamp(pageNumber, 1, pageCount);
        var now = DateTime.Now;
        var rows = await query
            .OrderByDescending(l => l.NgayTao)
            .ThenByDescending(l => l.LoId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new
            {
                l.LoId,
                l.MaLo,
                l.GhiChu,
                l.NgayTao,
                l.DangHoatDong,
                Barns = l.Chuongs.OrderBy(c => c.MaChuong).Select(c => new { c.MaChuong, c.TenChuong }).ToList(),
                StaffCount = l.PhanCongs.Count(p => p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
            })
            .ToListAsync();

        ViewBag.IsChuTrai = isChuTrai;
        return View(new LoNuoiIndexViewModel(
            rows.Select(l => new LoNuoiViewModel
            {
                LoId = l.LoId,
                MaLo = l.MaLo,
                GhiChu = l.GhiChu,
                NgayTao = l.NgayTao,
                DangHoatDong = l.DangHoatDong,
                TenChuong = string.Join(", ", l.Barns.Select(c => c.TenChuong)),
                MaChuong = string.Join(", ", l.Barns.Select(c => c.MaChuong)),
                SoNhanSuPhanCong = l.StaffCount
            }).ToList(),
            q, status, page, pageCount, total));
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

        ViewBag.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(loNuoi.LoId);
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

        ViewBag.PhieuChuaHoanTatCount = await _context.PhieuNghiepVus.CountAsync(p =>
            p.LoId == loNuoi.LoId &&
            (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai));
        var barnIds = loNuoi.Chuongs.Select(c => c.ChuongId).ToList();
        ViewBag.HasOtherActiveBatchInBarn = await _context.Chuongs.AnyAsync(c => barnIds.Contains(c.ChuongId) &&
            c.LoNuois.Any(l => l.LoId != id && l.DangHoatDong));

        ViewBag.CanDeleteBatch = isChuTrai && !await BatchDeletionGuard.HasActivityAsync(_context, loNuoi.LoId, HttpContext.RequestAborted);
        return View(loNuoi);
    }

    // GET: LoNuoi/Settlement/5 (Biên bản Nghiệm thu & Quyết toán Lô nuôi)
    public async Task<IActionResult> Settlement(long? id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (id == null) return NotFound();
        if (!await _authService.CanAccessLoAsync(User, id.Value)) return Forbid();

        var loNuoi = await _context.LoNuois
            .Include(l => l.Chuongs)
            .FirstOrDefaultAsync(l => l.LoId == id.Value);
        if (loNuoi == null) return NotFound();

        var chiTiets = await _context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.PhieuNghiepVu != null
                     && c.PhieuNghiepVu.LoId == loNuoi.LoId
                     && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .ToListAsync();

        int soDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(loNuoi.LoId);
        int tongMoDan = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoCon ?? 0);
        decimal tongKgGiong = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoKg ?? 0m);
        int tongChet = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(c => c.SoCon ?? 0);
        int tongXuatBan = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(c => c.SoCon ?? 0);
        decimal tongKgXuat = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(c => c.SoKg ?? 0m);
        decimal tongCamKg = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(c => c.SoKg ?? 0m);

        var startDate = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).OrderBy(c => c.PhatSinhLuc).Select(c => (DateTime?)c.PhatSinhLuc).FirstOrDefault() ?? loNuoi.NgayTao;
        var endDate = loNuoi.DangHoatDong ? DateTime.Today : (chiTiets.OrderByDescending(c => c.PhatSinhLuc).Select(c => (DateTime?)c.PhatSinhLuc).FirstOrDefault() ?? DateTime.Today);
        int soNgayNuoi = _metricService.CalculateAgeInDays(startDate, endDate);

        decimal? tlGiongBq = (tongMoDan > 0 && tongKgGiong > 0) ? Math.Round(tongKgGiong / tongMoDan, 2) : null;
        var canMauCuoi = chiTiets.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau && c.SoCon > 0 && c.SoKg > 0).OrderByDescending(c => c.PhatSinhLuc).FirstOrDefault();
        decimal? tlCanMau = canMauCuoi != null ? Math.Round(canMauCuoi.SoKg!.Value / canMauCuoi.SoCon!.Value, 1) : null;
        decimal? tlHienTai = !loNuoi.DangHoatDong && tongXuatBan > 0 && tongKgXuat > 0
            ? Math.Round(tongKgXuat / tongXuatBan, 1)
            : _metricService.EstimateCurrentWeightKg(tlCanMau, tlGiongBq, soNgayNuoi, tongMoDan);

        var fcr = await LoadFcrAsync(loNuoi, chiTiets);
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
                    $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {id.Value}");

                var existing = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == id.Value);
                if (existing == null) return NotFound();
                batch = existing;
            }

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
        var barns = await _context.Chuongs.AsNoTracking()
            .Where(c => (c.DangHoatDong && !c.LoNuois.Any(l => l.LoId != batchId && l.DangHoatDong)) ||
                c.LoNuois.Any(l => l.LoId == batchId) || selectedIds.Contains(c.ChuongId))
            .OrderBy(c => c.MaChuong)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();
        ViewBag.ChuongList = new MultiSelectList(barns, "ChuongId", "TenHienThi", selectedIds);
    }

    // Call inside the transaction so concurrent assignments and barn status changes use the same locks.
    private async Task<List<Chuong>> ValidateBarnsAsync(IEnumerable<long> selectedIds, long? batchId, bool active)
    {
        var ids = selectedIds.Distinct().Order().ToList();
        foreach (var barnId in ids)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {barnId}");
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
                $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {id}", ct);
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

    // POST: LoNuoi/CloseBatch/5 (Kết thúc lô nuôi có kiểm soát)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseBatch(long id, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlRawAsync(
                "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", id);

            var loNuoi = await _context.LoNuois.Include(l => l.PhanCongs).FirstOrDefaultAsync(l => l.LoId == id);
            if (loNuoi == null) return NotFound();

            if (!loNuoi.DangHoatDong)
            {
                TempData["ErrorMessage"] = $"Lô {loNuoi.MaLo} đã kết thúc trước đó.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var unfinishedCount = await _context.PhieuNghiepVus.CountAsync(p =>
                p.LoId == id &&
                (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai));
            if (unfinishedCount > 0)
            {
                TempData["ErrorMessage"] = $"Không thể kết thúc lô {loNuoi.MaLo} vì còn {unfinishedCount} phiếu chưa hoàn tất (Nháp / Chờ xác nhận / Trả lại).";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (await StockReconciliation.HasUnresolvedAsync(_context, _soPhatSinhService, id))
                throw new InvalidOperationException("Lô còn kiểm đếm chưa đối chiếu hoặc lệch số sổ.");
            var currentStock = await _soPhatSinhService.GetCurrentStockAsync(id);
            if (currentStock > 0)
            {
                TempData["ErrorMessage"] = $"Không thể kết thúc lô {loNuoi.MaLo} khi Sổ phát sinh vẫn còn {currentStock} con. Vui lòng lập phiếu Xuất bán hết đàn trước khi đóng lô.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var now = DateTime.Now;
            loNuoi.DangHoatDong = false;
            if (!string.IsNullOrWhiteSpace(lyDo))
            {
                loNuoi.GhiChu = string.IsNullOrWhiteSpace(loNuoi.GhiChu)
                    ? $"[Kết thúc {now:dd/MM/yyyy}: {lyDo.Trim()}]"
                    : $"{loNuoi.GhiChu} | [Kết thúc {now:dd/MM/yyyy}: {lyDo.Trim()}]";
            }

            var assignments = loNuoi.PhanCongs.Where(p => p.DenLuc == null || p.DenLuc > now).ToList();
            var scheduled = assignments.Where(p => p.TuLuc >= now).ToList();
            _context.PhanCongs.RemoveRange(scheduled);
            foreach (var assignment in assignments.Where(p => p.TuLuc < now))
                assignment.DenLuc = now;

            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.CapNhat,
                $"Kết thúc lô nuôi {loNuoi.MaLo} và đóng phân công đang hiệu lực, hủy {scheduled.Count} lịch chưa bắt đầu. Lý do: {(string.IsNullOrWhiteSpace(lyDo) ? "Hoàn tất lứa nuôi" : lyDo.Trim())}");

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã kết thúc lô {loNuoi.MaLo} thành công. Chuồng hiện đã sẵn sàng cho lứa nuôi mới.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi khi kết thúc lô nuôi: " + ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: LoNuoi/ReopenBatch/5 (Mở lại lô đã kết thúc nếu chuồng đang trống)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReopenBatch(long id, string? lyDo)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();


        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlRawAsync(
                "SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {0}", id);

            var loNuoi = await _context.LoNuois.Include(l => l.Chuongs).FirstOrDefaultAsync(l => l.LoId == id);
            if (loNuoi == null) return NotFound();

            if (loNuoi.DangHoatDong)
            {
                TempData["ErrorMessage"] = $"Lô {loNuoi.MaLo} hiện đang hoạt động.";
                return RedirectToAction(nameof(Details), new { id });
            }

            await ValidateBarnsAsync(loNuoi.Chuongs.Select(c => c.ChuongId), id, active: true);
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return RedirectToAction(nameof(Details), new { id });
            }

            loNuoi.DangHoatDong = true;
            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.CapNhat,
                $"Mở lại lô nuôi {loNuoi.MaLo}. Lý do: {(string.IsNullOrWhiteSpace(lyDo) ? "Cần bổ sung nghiệp vụ" : lyDo.Trim())}");

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Đã mở lại trạng thái hoạt động cho lô {loNuoi.MaLo}.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Lỗi khi mở lại lô nuôi: " + ex.Message;
        }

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
