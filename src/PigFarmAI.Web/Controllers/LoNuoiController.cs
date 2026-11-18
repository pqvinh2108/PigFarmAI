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
    public async Task<IActionResult> Index()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var isChuTrai = await _authService.CanManageBarnsAndBatchesAsync(User);
        IQueryable<LoNuoi> query = _context.LoNuois
            .AsNoTracking()
            .Include(l => l.Chuong)
            .Include(l => l.PhanCongs);

        if (!isChuTrai)
        {
            // Quản lý hoặc Nhân viên: Chỉ xem các lô mình được phân công
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loNuois = await query
            .OrderByDescending(l => l.NgayTao)
            .Select(l => new LoNuoiViewModel
            {
                LoId = l.LoId,
                ChuongId = l.ChuongId,
                TenChuong = l.Chuong != null ? l.Chuong.TenChuong : "Chưa gắn chuồng",
                MaChuong = l.Chuong != null ? l.Chuong.MaChuong : "",
                SucChuaChuong = l.Chuong != null ? l.Chuong.SucChua : 0,
                MaLo = l.MaLo,
                GhiChu = l.GhiChu,
                NgayTao = l.NgayTao,
                DangHoatDong = l.DangHoatDong,
                SoNhanSuPhanCong = l.PhanCongs.Count(p => p.TuLuc <= DateTime.Now && (p.DenLuc == null || p.DenLuc > DateTime.Now))
            })
            .ToListAsync();

        ViewBag.IsChuTrai = isChuTrai;
        return View(loNuois);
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
            .Include(l => l.Chuong)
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

        // Giai đoạn 3: Tính toán chi tiết tiến độ tăng trọng & Lịch chăn nuôi 4 giai đoạn
        var allCanMauPhieus = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == loNuoi.LoId && (p.LoaiPhieu == LoaiPhieuConstants.CanMau || (p.LoaiPhieu == LoaiPhieuConstants.DieuChinh && p.ChiTietGhiNhans.Any(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau))) && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .OrderBy(p => p.TaoLuc)
            .ToListAsync();

        DateTime? startDate = moLoDetail?.PhatSinhLuc;
        int soNgayNuoi = startDate.HasValue ? _metricService.CalculateAgeInDays(startDate.Value, DateTime.Today) : 0;
        ViewBag.SoNgayNuoi = soNgayNuoi;
        ViewBag.TienDoVongDoiPercent = Math.Clamp((int)Math.Round((double)soNgayNuoi / 125 * 100), 0, 100);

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
        decimal tongKgXuat = chiTiets.Where(ct => ct.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(ct => ct.SoKg ?? 0m);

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

        // FCR ước tính (thống nhất qua ILivestockMetricService, sử dụng tổng kg xuất thực tế)
        decimal tongCamKg = ViewBag.TongCamKg is decimal cam ? cam : 0m;
        int soDanHienTai = ViewBag.SoDanHienTai is int sd ? sd : 0;
        decimal? fcr = _metricService.CalculateFcr(tongCamKg, soDanHienTai, currentAvgWeight, trongLuongGiongBinhQuan, tongKgXuat, tongMoDan);
        ViewBag.FcrEstimated = fcr;

        // Lịch chăn nuôi 4 giai đoạn chuẩn hóa toàn hệ thống (1-30, 31-70, 71-110, >110)
        var giaiDoans = new List<LichChanNuoiGiaiDoanViewModel>
        {
            new()
            {
                GiaiDoanSo = 1,
                TenGiaiDoan = "Giai đoạn 1: Úm & Tập Ăn",
                MoTa = "Heo con mới nhập chuồng, làm quen môi trường, tiêm vaccine bổ sung và tập ăn thức ăn đậm đặc.",
                KhoangNgay = "Ngày 1 - 30",
                LoaiThucAn = "Cám tập ăn / Tiền tăng trưởng (Độ đạm cao 19-21%)",
                MucTieuTrongLuong = "20kg ➔ 40kg",
                DaQua = soNgayNuoi > 30,
                DangDienRa = soNgayNuoi >= 1 && soNgayNuoi <= 30,
                SapToi = soNgayNuoi < 1,
                NhacNhoHanhDong = (soNgayNuoi >= 27 && soNgayNuoi <= 33) ? "Đến lịch Cân mẫu đợt 1 (Mốc 30 ngày) & Chuẩn bị chuyển cám GĐ2" : null
            },
            new()
            {
                GiaiDoanSo = 2,
                TenGiaiDoan = "Giai đoạn 2: Tăng Trưởng (Choai)",
                MoTa = "Phát triển khung xương và cơ bắp, tốc độ tăng trưởng nhanh nhất trong chu kỳ.",
                KhoangNgay = "Ngày 31 - 70",
                LoaiThucAn = "Cám tăng trưởng (Độ đạm 16-18%)",
                MucTieuTrongLuong = "40kg ➔ 75kg",
                DaQua = soNgayNuoi > 70,
                DangDienRa = soNgayNuoi >= 31 && soNgayNuoi <= 70,
                SapToi = soNgayNuoi < 31,
                NhacNhoHanhDong = (soNgayNuoi >= 57 && soNgayNuoi <= 63) ? "Đến lịch Cân mẫu đợt 2 (Mốc 60 ngày)" : null
            },
            new()
            {
                GiaiDoanSo = 3,
                TenGiaiDoan = "Giai đoạn 3: Vỗ Béo Hoàn Thiện",
                MoTa = "Tích lũy khối lượng nạc và mỡ thăn, chuẩn bị đạt trọng lượng xuất chuồng tối ưu.",
                KhoangNgay = "Ngày 71 - 110",
                LoaiThucAn = "Cám vỗ béo / Xuất chuồng (Độ đạm 14-16%)",
                MucTieuTrongLuong = "75kg ➔ 105-110kg",
                DaQua = soNgayNuoi > 110,
                DangDienRa = soNgayNuoi >= 71 && soNgayNuoi <= 110,
                SapToi = soNgayNuoi < 71,
                NhacNhoHanhDong = (soNgayNuoi >= 87 && soNgayNuoi <= 93) ? "Đến lịch Cân mẫu đợt 3 (Mốc 90 ngày)" :
                                 (soNgayNuoi >= 107 && soNgayNuoi <= 110) ? "Đến lịch Cân mẫu đợt 4 (Mốc 110 ngày - Chốt trọng lượng xuất)" : null
            },
            new()
            {
                GiaiDoanSo = 4,
                TenGiaiDoan = "Giai đoạn 4: Sẵn Sàng Xuất Bán",
                MoTa = "Liên hệ thương lái, chốt giá cân xe, chuẩn bị thủ tục kiểm dịch và xuất bán toàn bộ hoặc theo đợt.",
                KhoangNgay = "Ngày > 110",
                LoaiThucAn = "Duy trì khẩu phần ổn định trước khi xuất",
                MucTieuTrongLuong = "105kg - 115kg+ (Đạt tiêu chuẩn xuất bán)",
                DaQua = !loNuoi.DangHoatDong,
                DangDienRa = soNgayNuoi > 110 && loNuoi.DangHoatDong,
                SapToi = soNgayNuoi <= 110,
                NhacNhoHanhDong = loNuoi.DangHoatDong && soNgayNuoi > 110 ? "Lô đã đủ điều kiện xuất bán. Hãy lập phiếu Xuất bán!" : null
            }
        };

        ViewBag.LichChanNuoiGiaiDoans = giaiDoans;
        ViewBag.GiaiDoanHienTai = giaiDoans.FirstOrDefault(g => g.DangDienRa)?.TenGiaiDoan ?? (soNgayNuoi > 110 ? "Đến kỳ xuất bán" : "Chưa nhập đàn");

        ViewBag.PhieuChuaHoanTatCount = await _context.PhieuNghiepVus.CountAsync(p =>
            p.LoId == loNuoi.LoId &&
            (p.TrangThai == TrangThaiPhieuConstants.Nhap || p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai));
        ViewBag.HasOtherActiveBatchInBarn = await _context.LoNuois.AnyAsync(l =>
            l.LoId != loNuoi.LoId && l.ChuongId == loNuoi.ChuongId && l.DangHoatDong);

        return View(loNuoi);
    }

    // GET: LoNuoi/Settlement/5 (Biên bản Nghiệm thu & Quyết toán Lô nuôi)
    public async Task<IActionResult> Settlement(long? id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (id == null) return NotFound();
        if (!await _authService.CanAccessLoAsync(User, id.Value)) return Forbid();

        var loNuoi = await _context.LoNuois
            .Include(l => l.Chuong)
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

        decimal? fcr = _metricService.CalculateFcr(tongCamKg, soDanHienTai, tlHienTai, tlGiongBq, tongKgXuat, tongMoDan);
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
        ViewBag.Fcr = fcr;
        ViewBag.TyLeSong = tyLeSong;
        ViewBag.TyLeChet = tyLeChet;

        return View(loNuoi);
    }

    // GET: LoNuoi/Create
    public async Task<IActionResult> Create()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var chuongs = await _context.Chuongs
            .Where(c => c.DangHoatDong)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi");
        return View(new LoNuoiViewModel { DangHoatDong = true });
    }

    // POST: LoNuoi/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LoNuoiViewModel model)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        using var batchTransaction = await _context.Database.BeginTransactionAsync();
        if (ModelState.IsValid)
        {
            await _context.Database.ExecuteSqlRawAsync("SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", model.ChuongId);
            if (!await _context.Chuongs.AnyAsync(c => c.ChuongId == model.ChuongId && c.DangHoatDong))
                ModelState.AddModelError("ChuongId", "Vui lòng chọn chuồng đang hoạt động.");

            // Kiểm tra trùng mã lô
            var exists = await _context.LoNuois.AnyAsync(l => l.MaLo.ToUpper() == model.MaLo.Trim().ToUpper());
            if (exists)
            {
                ModelState.AddModelError("MaLo", $"Mã lô '{model.MaLo}' đã tồn tại trong hệ thống.");
            }

            // Quy tắc BR-01: Một chuồng tại một thời điểm chỉ có tối đa một lô đang hoạt động
            var chuongActive = await _context.LoNuois
                .AnyAsync(l => l.ChuongId == model.ChuongId && l.DangHoatDong);
            if (chuongActive)
            {
                ModelState.AddModelError("ChuongId", "Chuồng này hiện đang có một lô nuôi hoạt động. Mỗi chuồng tại một thời điểm chỉ được có tối đa 1 lô đang hoạt động.");
            }

            if (ModelState.IsValid)
            {
                var loNuoi = new LoNuoi
                {
                    ChuongId = model.ChuongId,
                    MaLo = model.MaLo.Trim().ToUpper(),
                    GhiChu = model.GhiChu?.Trim(),
                    NgayTao = DateTime.Now,
                    DangHoatDong = model.DangHoatDong
                };

                _context.LoNuois.Add(loNuoi);
                await _context.SaveChangesAsync();
                await batchTransaction.CommitAsync();
                TempData["SuccessMessage"] = $"Đã tạo thành công hồ sơ lô nuôi {loNuoi.MaLo}. (Lưu ý: Chưa tăng số đàn; số đàn chỉ phát sinh khi mở đàn chính thức).";
                return RedirectToAction(nameof(Index));
            }
        }

        var chuongs = await _context.Chuongs
            .Where(c => c.DangHoatDong)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi", model.ChuongId);
        return View(model);
    }

    // GET: LoNuoi/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        var loNuoi = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == id);
        if (loNuoi == null) return NotFound();

        var model = new LoNuoiViewModel
        {
            LoId = loNuoi.LoId,
            ChuongId = loNuoi.ChuongId,
            TenChuong = loNuoi.Chuong?.TenChuong,
            MaChuong = loNuoi.Chuong?.MaChuong,
            MaLo = loNuoi.MaLo,
            GhiChu = loNuoi.GhiChu,
            DangHoatDong = loNuoi.DangHoatDong
        };

        var chuongs = await _context.Chuongs
            .Where(c => c.DangHoatDong || c.ChuongId == loNuoi.ChuongId)
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi", model.ChuongId);
        return View(model);
    }

    // POST: LoNuoi/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, LoNuoiViewModel model)
    {
        if (id != model.LoId) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanManageBarnsAndBatchesAsync(User)) return Forbid();

        using var batchTransaction = await _context.Database.BeginTransactionAsync();
        if (ModelState.IsValid)
        {
            await _context.Database.ExecuteSqlRawAsync("SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", model.ChuongId);
            if (!await _context.Chuongs.AnyAsync(c => c.ChuongId == model.ChuongId && c.DangHoatDong))
                ModelState.AddModelError("ChuongId", "Vui lòng chọn chuồng đang hoạt động.");

            var exists = await _context.LoNuois.AnyAsync(l => l.LoId != id && l.MaLo.ToUpper() == model.MaLo.Trim().ToUpper());
            if (exists)
            {
                ModelState.AddModelError("MaLo", $"Mã lô '{model.MaLo}' đã được sử dụng cho lô khác.");
            }

            var loNuoi = await _context.LoNuois.FindAsync(id);
            if (loNuoi == null) return NotFound();

            if (model.DangHoatDong)
            {
                var chuongActive = await _context.LoNuois
                    .AnyAsync(l => l.LoId != id && l.ChuongId == model.ChuongId && l.DangHoatDong);
                if (chuongActive)
                {
                    ModelState.AddModelError("ChuongId", "Chuồng đích hiện đang có một lô khác đang hoạt động.");
                }
            }

            if (ModelState.IsValid)
            {
                var hasPosted = await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == id && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);
                if (hasPosted && (loNuoi.ChuongId != model.ChuongId || loNuoi.DangHoatDong != model.DangHoatDong))
                {
                    ModelState.AddModelError("", "Lô đã có nghiệp vụ chính thức. Không được đổi chuồng hoặc trạng thái trực tiếp.");
                    ViewBag.ChuongList = new SelectList(await _context.Chuongs.ToListAsync(), "ChuongId", "TenChuong", model.ChuongId);
                    return View(model);
                }
                loNuoi.ChuongId = model.ChuongId;
                loNuoi.MaLo = model.MaLo.Trim().ToUpper();
                loNuoi.GhiChu = model.GhiChu?.Trim();
                loNuoi.DangHoatDong = model.DangHoatDong;

                await _context.SaveChangesAsync();
                await batchTransaction.CommitAsync();
                TempData["SuccessMessage"] = $"Đã cập nhật thông tin hồ sơ lô nuôi {loNuoi.MaLo}.";
                return RedirectToAction(nameof(Index));
            }
        }

        var chuongs = await _context.Chuongs
            .Select(c => new
            {
                c.ChuongId,
                TenHienThi = $"{c.MaChuong} - {c.TenChuong} (Sức chứa: {c.SucChua})"
            })
            .ToListAsync();

        ViewBag.ChuongList = new SelectList(chuongs, "ChuongId", "TenHienThi", model.ChuongId);
        return View(model);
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

            foreach (var pc in loNuoi.PhanCongs.Where(p => p.DenLuc == null || p.DenLuc > now))
            {
                pc.DenLuc = now;
            }

            await _soPhatSinhService.AddAuditLogAsync(user.Id, null, LichSuHanhDongConstants.CapNhat,
                $"Kết thúc lô nuôi {loNuoi.MaLo} và đóng phân công đang hiệu lực. Lý do: {(string.IsNullOrWhiteSpace(lyDo) ? "Hoàn tất lứa nuôi" : lyDo.Trim())}");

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

        var loCheck = await _context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == id);
        if (loCheck == null) return NotFound();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlRawAsync(
                "SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", loCheck.ChuongId);

            var loNuoi = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == id);
            if (loNuoi == null) return NotFound();

            if (loNuoi.DangHoatDong)
            {
                TempData["ErrorMessage"] = $"Lô {loNuoi.MaLo} hiện đang hoạt động.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (loNuoi.Chuong == null || !loNuoi.Chuong.DangHoatDong)
            {
                TempData["ErrorMessage"] = "Không thể mở lại lô vì chuồng đang ngưng hoạt động.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (await _context.LoNuois.AnyAsync(l => l.LoId != id && l.ChuongId == loNuoi.ChuongId && l.DangHoatDong))
            {
                TempData["ErrorMessage"] = "Không thể mở lại lô vì chuồng này đang có một lô khác hoạt động.";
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
    public async Task<IActionResult> ConfirmImportExcel(Guid token, bool xacNhanNgay = true)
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
