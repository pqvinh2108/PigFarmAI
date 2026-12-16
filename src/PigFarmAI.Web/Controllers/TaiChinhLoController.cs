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
using PigFarmAI.Web.Services.Excel;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy)]
public class TaiChinhLoController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILivestockAuthorizationService _authService;

    public TaiChinhLoController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ILivestockAuthorizationService authService)
    {
        _context = context;
        _userManager = userManager;
        _authService = authService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(long? loId, string? tab = null)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (loId.HasValue && !await _authService.CanAccessLoAsync(User, loId.Value)) return Forbid();

        var model = await BuildPageViewModelAsync(loId, tab);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> SaveHoSo([Bind(Prefix = "HoSo")] HoSoTaiChinhInputModel input)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        if (!await _authService.CanAccessLoAsync(User, input.LoId)) return Forbid();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var lo = await _context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == input.LoId);
        if (lo == null) return NotFound();

        if (!ModelState.IsValid)
        {
            var vm = await BuildPageViewModelAsync(input.LoId);
            vm.HoSo = input;
            return View("Index", vm);
        }

        decimal tongKgXuat = await GetOfficialSoldKgAsync(input.LoId);
        decimal kgApDung = input.SoKgBanTuyChon ?? tongKgXuat;
        decimal tienBanHeo = input.TienBanHeo;
        if (tienBanHeo <= 0 && input.DonGiaBanKg is > 0 && kgApDung > 0)
        {
            tienBanHeo = Math.Round(input.DonGiaBanKg.Value * kgApDung, 0);
        }

        async Task UpsertHoSoAsync()
        {
            var existing = await _context.HoSoTaiChinhLos.FirstOrDefaultAsync(h => h.LoId == input.LoId);
            if (existing == null)
            {
                existing = new HoSoTaiChinhLo
                {
                    LoId = input.LoId,
                    TienGiong = Math.Round(input.TienGiong, 0),
                    DonGiaBanKg = input.DonGiaBanKg.HasValue ? Math.Round(input.DonGiaBanKg.Value, 0) : null,
                    SoKgBanTuyChon = input.SoKgBanTuyChon.HasValue ? Math.Round(input.SoKgBanTuyChon.Value, 2) : null,
                    TienBanHeo = Math.Round(tienBanHeo, 0),
                    GhiChu = input.GhiChu?.Trim(),
                    NguoiCapNhatId = user.Id,
                    CapNhatLuc = DateTime.Now
                };
                _context.HoSoTaiChinhLos.Add(existing);
            }
            else
            {
                existing.TienGiong = Math.Round(input.TienGiong, 0);
                existing.DonGiaBanKg = input.DonGiaBanKg.HasValue ? Math.Round(input.DonGiaBanKg.Value, 0) : null;
                existing.SoKgBanTuyChon = input.SoKgBanTuyChon.HasValue ? Math.Round(input.SoKgBanTuyChon.Value, 2) : null;
                existing.TienBanHeo = Math.Round(tienBanHeo, 0);
                existing.GhiChu = input.GhiChu?.Trim();
                existing.NguoiCapNhatId = user.Id;
                existing.CapNhatLuc = DateTime.Now;
            }

            _context.LichSuXuLys.Add(new LichSuXuLy
            {
                NguoiDungId = user.Id,
                ThoiDiem = DateTime.Now,
                HanhDong = LichSuHanhDongConstants.CapNhatTaiChinhLo,
                NoiDung = $"Cập nhật thông tin thu/giống cho lô {lo.MaLo}: Tiền bán {existing.TienBanHeo:N0} đ, Tiền giống {existing.TienGiong:N0} đ."
            });

            await _context.SaveChangesAsync();
        }

        try
        {
            await UpsertHoSoAsync();
        }
        catch (DbUpdateException)
        {
            // Xử lý tranh chấp khi 2 phiên cùng tạo mới hồ sơ tài chính trên cùng 1 LoId (Unique Index)
            _context.ChangeTracker.Clear();
            await UpsertHoSoAsync();
        }

        TempData["SuccessMessage"] = $"Đã lưu thông tin doanh thu & tiền giống cho lô {lo.MaLo}.";
        return RedirectToAction(nameof(Index), new { loId = input.LoId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddExpense([Bind(Prefix = "NewExpense")] KhoanChiPhiCreateViewModel input)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = User.IsInRole(AppRoles.ChuTrai);
        var lo = await _context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == input.LoId);
        if (lo == null) return NotFound();

        if (!isChuTrai)
        {
            if (!lo.DangHoatDong || !await _authService.CanManageLoAsync(User, input.LoId))
                return Forbid();
        }

        if (!LoaiChiPhiConstants.All.Contains(input.LoaiChiPhi))
        {
            ModelState.AddModelError("NewExpense.LoaiChiPhi", "Loại chi phí không hợp lệ.");
        }

        var expenseDate = input.NgayPhatSinh.Date;
        if (expenseDate > DateTime.Today)
        {
            ModelState.AddModelError("NewExpense.NgayPhatSinh", "Ngày phát sinh không được lớn hơn ngày hôm nay.");
        }
        else if (expenseDate < lo.NgayTao.Date)
        {
            ModelState.AddModelError("NewExpense.NgayPhatSinh", $"Ngày phát sinh không được trước ngày tạo lô ({lo.NgayTao:dd/MM/yyyy}).");
        }
        else if (await IsMonthLockedAsync(input.LoId, expenseDate))
        {
            ModelState.AddModelError("NewExpense.NgayPhatSinh", $"Kỳ {expenseDate:MM/yyyy} của lô {lo.MaLo} đã khóa sổ. Cần mở khóa kỳ trước khi thêm chi phí.");
        }

        decimal thanhTien = 0m;
        decimal? soBao = null;
        decimal? kgMoiBao = null;
        decimal? donGia = null;

        if (input.LoaiChiPhi == LoaiChiPhiConstants.Cam)
        {
            if (input.SoLuongBao is null or <= 0)
                ModelState.AddModelError("NewExpense.SoLuongBao", "Vui lòng nhập số lượng bao cám (> 0).");
            if (input.DonGia is null or <= 0)
                ModelState.AddModelError("NewExpense.DonGia", "Vui lòng nhập đơn giá mỗi bao cám (> 0).");

            if (input.SoLuongBao is > 0 && input.DonGia is > 0)
            {
                soBao = Math.Round(input.SoLuongBao.Value, 2);
                kgMoiBao = Math.Round(input.KgMoiBao ?? 25m, 2);
                donGia = Math.Round(input.DonGia.Value, 0);
                if (donGia <= 0)
                    ModelState.AddModelError("NewExpense.DonGia", "Đơn giá sau khi làm tròn phải lớn hơn 0 đồng.");
                thanhTien = Math.Round(soBao.Value * donGia.Value, 0);
            }
        }
        else
        {
            if (input.ThanhTien is null || Math.Round(input.ThanhTien.Value, 0) <= 0)
                ModelState.AddModelError("NewExpense.ThanhTien", "Vui lòng nhập số tiền chi (> 0).");
            else
                thanhTien = Math.Round(input.ThanhTien.Value, 0);
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildPageViewModelAsync(input.LoId);
            vm.NewExpense = input;
            return View("Index", vm);
        }

        var entity = new KhoanChiPhiLo
        {
            LoId = input.LoId,
            LoaiChiPhi = input.LoaiChiPhi,
            NgayPhatSinh = expenseDate,
            NoiDung = input.NoiDung.Trim(),
            SoLuongBao = soBao,
            KgMoiBao = kgMoiBao,
            DonGia = donGia,
            SoTienNhap = input.LoaiChiPhi == LoaiChiPhiConstants.Cam ? null : thanhTien,
            GhiChu = input.GhiChu?.Trim(),
            NguoiTaoId = user.Id,
            TaoLuc = DateTime.Now
        };

        _context.KhoanChiPhiLos.Add(entity);
        _context.LichSuXuLys.Add(new LichSuXuLy
        {
            NguoiDungId = user.Id,
            ThoiDiem = DateTime.Now,
            HanhDong = LichSuHanhDongConstants.ThemChiPhiLo,
            NoiDung = $"Thêm khoản chi [{LoaiChiPhiConstants.GetLabel(entity.LoaiChiPhi)}] cho lô {lo.MaLo}: {entity.NoiDung} ({thanhTien:N0} đ)."
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã thêm khoản chi \"{entity.NoiDung}\" ({entity.ThanhTien:N0} đ) vào lô {lo.MaLo}.";
        return RedirectToAction(nameof(Index), new { loId = input.LoId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteExpense(long id)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var item = await _context.KhoanChiPhiLos
            .Include(k => k.LoNuoi)
            .FirstOrDefaultAsync(k => k.ChiPhiId == id);
        if (item == null) return NotFound();

        var isChuTrai = User.IsInRole(AppRoles.ChuTrai);
        var loId = item.LoId;
        var maLo = item.LoNuoi?.MaLo ?? $"#{loId}";

        if (!isChuTrai)
        {
            // Quản lý chỉ được xóa khoản chi do chính mình tạo trên lô đang hoạt động và đang phụ trách
            if (item.NguoiTaoId != user.Id
                || item.LoNuoi?.DangHoatDong != true
                || !await _authService.CanManageLoAsync(User, loId))
            {
                return Forbid();
            }
        }

        if (await IsMonthLockedAsync(loId, item.NgayPhatSinh))
        {
            TempData["ErrorMessage"] = $"Kỳ {item.NgayPhatSinh:MM/yyyy} của lô {maLo} đã khóa sổ. Cần mở khóa kỳ trước khi xóa khoản chi.";
            return RedirectToAction(nameof(Index), new { loId });
        }

        _context.KhoanChiPhiLos.Remove(item);
        _context.LichSuXuLys.Add(new LichSuXuLy
        {
            NguoiDungId = user.Id,
            ThoiDiem = DateTime.Now,
            HanhDong = LichSuHanhDongConstants.XoaChiPhiLo,
            NoiDung = $"Xóa khoản chi [{LoaiChiPhiConstants.GetLabel(item.LoaiChiPhi)}] của lô {maLo}: {item.NoiDung} ({item.ThanhTien:N0} đ)."
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã xóa khoản chi \"{item.NoiDung}\".";
        return RedirectToAction(nameof(Index), new { loId });
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> DownloadTemplate(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return Forbid();
        string? maLo = null;
        decimal? defaultSoldKg = null;
        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                maLo = lo.MaLo;
                defaultSoldKg = await GetOfficialSoldKgAsync(lo.LoId);
            }
        }

        var bytes = TaiChinhLoExcelService.BuildTemplate(maLo, defaultSoldKg);
        var fileName = string.IsNullOrWhiteSpace(maLo)
            ? $"Mau_TaiChinhLo_PigFarmAI_{DateTime.Now:yyyyMMdd}.xlsx"
            : $"Mau_TaiChinhLo_{maLo}_{DateTime.Now:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.ChuTrai)]
    public async Task<IActionResult> ImportExcel(long loId, IFormFile? file)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var lo = await _context.LoNuois.AsNoTracking().FirstOrDefaultAsync(l => l.LoId == loId);
        if (lo == null) return NotFound();

        if (file == null || file.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn tệp Excel (.xlsx) hợp lệ để nhập.";
            return RedirectToAction(nameof(Index), new { loId });
        }
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || file.Length > 5 * 1024 * 1024)
        {
            TempData["ErrorMessage"] = "Chỉ chấp nhận tệp Excel .xlsx tối đa 5 MB.";
            return RedirectToAction(nameof(Index), new { loId });
        }

        TaiChinhExcelParseResult parsed;
        await using (var stream = file.OpenReadStream())
        {
            parsed = TaiChinhLoExcelService.ParseWorkbook(stream);
        }

        var lockedMonths = await _context.KyKhoas.AsNoTracking()
            .Where(k => k.LoId == loId)
            .Select(k => k.Thang)
            .ToHashSetAsync();

        foreach (var row in parsed.Expenses)
        {
            if (row.NgayPhatSinh.Date > DateTime.Today)
                parsed.Errors.Add($"Dòng {row.RowNumber}: Ngày phát sinh ({row.NgayPhatSinh:dd/MM/yyyy}) không được ở tương lai.");
            else if (row.NgayPhatSinh.Date < lo.NgayTao.Date)
                parsed.Errors.Add($"Dòng {row.RowNumber}: Ngày phát sinh trước ngày tạo lô ({lo.NgayTao:dd/MM/yyyy}).");
            else if (lockedMonths.Contains(new DateTime(row.NgayPhatSinh.Year, row.NgayPhatSinh.Month, 1)))
                parsed.Errors.Add($"Dòng {row.RowNumber}: Kỳ {row.NgayPhatSinh:MM/yyyy} đã khóa sổ.");

            if (row.LoaiChiPhi == LoaiChiPhiConstants.Cam && (row.DonGia is null or <= 0))
                parsed.Errors.Add($"Dòng {row.RowNumber}: Khoản CAM cần DonGiaBao > 0.");
            if (row.LoaiChiPhi == LoaiChiPhiConstants.Cam && (row.SoLuongBao is null or <= 0))
                parsed.Errors.Add($"Dòng {row.RowNumber}: Số bao sau khi làm tròn phải lớn hơn 0.");
            if (row.LoaiChiPhi != LoaiChiPhiConstants.Cam && row.ThanhTien <= 0)
                parsed.Errors.Add($"Dòng {row.RowNumber}: Số tiền sau khi làm tròn phải lớn hơn 0 đồng.");
        }

        if (parsed.Errors.Count > 0)
        {
            TempData["ErrorMessage"] = "Không thể nhập Excel: " + string.Join(" | ", parsed.Errors.Take(4));
            return RedirectToAction(nameof(Index), new { loId });
        }

        if (parsed.Expenses.Count == 0 && parsed.Revenue == null)
        {
            TempData["WarningMessage"] = "Tệp Excel không có dòng chi phí hoặc doanh thu nào để nhập.";
            return RedirectToAction(nameof(Index), new { loId });
        }

        await using var tx = await _context.Database.BeginTransactionAsync();
        foreach (var row in parsed.Expenses)
        {
            _context.KhoanChiPhiLos.Add(new KhoanChiPhiLo
            {
                LoId = loId,
                LoaiChiPhi = row.LoaiChiPhi,
                NgayPhatSinh = row.NgayPhatSinh.Date,
                NoiDung = row.NoiDung,
                SoLuongBao = row.SoLuongBao,
                KgMoiBao = row.KgMoiBao,
                DonGia = row.DonGia,
                SoTienNhap = row.LoaiChiPhi == LoaiChiPhiConstants.Cam ? null : row.ThanhTien,
                GhiChu = row.GhiChu,
                NguoiTaoId = user.Id,
                TaoLuc = DateTime.Now
            });
        }

        if (parsed.Revenue is { } rev)
        {
            decimal tongKgXuat = await GetOfficialSoldKgAsync(loId);
            decimal kgApDung = rev.SoKgBan ?? tongKgXuat;
            decimal tienBan = rev.TienBanHeo ?? (rev.DonGiaBanKg is > 0 && kgApDung > 0 ? Math.Round(rev.DonGiaBanKg.Value * kgApDung, 0) : 0m);
            var existing = await _context.HoSoTaiChinhLos.FirstOrDefaultAsync(h => h.LoId == loId);
            if (existing == null)
            {
                _context.HoSoTaiChinhLos.Add(new HoSoTaiChinhLo
                {
                    LoId = loId,
                    TienGiong = Math.Round(rev.TienGiong ?? 0m, 0),
                    DonGiaBanKg = rev.DonGiaBanKg.HasValue ? Math.Round(rev.DonGiaBanKg.Value, 0) : null,
                    SoKgBanTuyChon = rev.SoKgBan.HasValue ? Math.Round(rev.SoKgBan.Value, 2) : null,
                    TienBanHeo = Math.Round(tienBan, 0),
                    GhiChu = rev.GhiChu,
                    NguoiCapNhatId = user.Id,
                    CapNhatLuc = DateTime.Now
                });
            }
            else
            {
                if (rev.TienGiong.HasValue) existing.TienGiong = Math.Round(rev.TienGiong.Value, 0);
                if (rev.DonGiaBanKg.HasValue) existing.DonGiaBanKg = Math.Round(rev.DonGiaBanKg.Value, 0);
                if (rev.SoKgBan.HasValue) existing.SoKgBanTuyChon = Math.Round(rev.SoKgBan.Value, 2);
                if (rev.TienBanHeo.HasValue || (rev.DonGiaBanKg is > 0 && kgApDung > 0)) existing.TienBanHeo = Math.Round(tienBan, 0);
                if (!string.IsNullOrWhiteSpace(rev.GhiChu)) existing.GhiChu = rev.GhiChu;
                existing.NguoiCapNhatId = user.Id;
                existing.CapNhatLuc = DateTime.Now;
            }
        }

        _context.LichSuXuLys.Add(new LichSuXuLy
        {
            NguoiDungId = user.Id,
            ThoiDiem = DateTime.Now,
            HanhDong = LichSuHanhDongConstants.NhapExcel,
            NoiDung = $"Nhập Excel tài chính lô {lo.MaLo}: {parsed.Expenses.Count} khoản chi{(parsed.Revenue != null ? " + cập nhật doanh thu/tiền giống" : "")}."
        });

        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["SuccessMessage"] = $"Đã nhập Excel cho lô {lo.MaLo}: {parsed.Expenses.Count} khoản chi phí" +
            (parsed.Revenue != null ? " và cập nhật doanh thu/tiền giống." : ".");
        return RedirectToAction(nameof(Index), new { loId });
    }

    private Task<bool> IsMonthLockedAsync(long loId, DateTime date)
    {
        var month = new DateTime(date.Year, date.Month, 1);
        return _context.KyKhoas.AsNoTracking().AnyAsync(k => k.LoId == loId && k.Thang == month);
    }

    private async Task<decimal> GetOfficialSoldKgAsync(long loId)
    {
        var ledger = await FcrPeriod.LoadLedgerAsync(_context, loId, HttpContext.RequestAborted);
        var movements = FcrPeriod.GetEffectiveLedgerDetails(ledger);
        return movements
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan)
            .Sum(c => c.SoKg ?? 0m);
    }

    private async Task<TaiChinhLoPageViewModel> BuildPageViewModelAsync(long? loId, string? tab = null)
    {
        var isChuTrai = User.IsInRole(AppRoles.ChuTrai);
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var activeTab = string.Equals(tab, "overview", StringComparison.OrdinalIgnoreCase) ? "overview" : "detail";

        IQueryable<LoNuoi> loQuery = _context.LoNuois.AsNoTracking().Include(l => l.Chuongs);
        if (!isChuTrai)
        {
            var permittedIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedIds.Contains(l.LoId));
        }

        var batches = await loQuery
            .OrderByDescending(l => l.DangHoatDong)
            .ThenByDescending(l => l.NgayTao)
            .ToListAsync(HttpContext.RequestAborted);

        var options = batches
            .Select(b => new TaiChinhLoOption(b.LoId, b.MaLo, b.TenCacChuong, b.DangHoatDong))
            .ToList();

        var selected = loId.HasValue
            ? batches.FirstOrDefault(b => b.LoId == loId.Value)
            : batches.FirstOrDefault();

        var vm = new TaiChinhLoPageViewModel
        {
            ActiveTab = activeTab,
            IsChuTrai = isChuTrai,
            LoOptions = options,
            SelectedLoId = selected?.LoId
        };

        if (batches.Count > 0)
        {
            var batchIds = batches.Select(b => b.LoId).ToList();
            var allHoSo = await _context.HoSoTaiChinhLos.AsNoTracking()
                .Where(h => batchIds.Contains(h.LoId))
                .Select(h => new { h.LoId, h.TienBanHeo, h.TienGiong })
                .ToListAsync(HttpContext.RequestAborted);
            var hoSoLookup = allHoSo.ToDictionary(x => x.LoId);

            var allExpenseGroups = await _context.KhoanChiPhiLos.AsNoTracking()
                .Where(k => batchIds.Contains(k.LoId))
                .GroupBy(k => new { k.LoId, k.LoaiChiPhi })
                .Select(g => new { g.Key.LoId, g.Key.LoaiChiPhi, Tong = g.Sum(x => x.ThanhTien), Dem = g.Count() })
                .ToListAsync(HttpContext.RequestAborted);

            var expenseLookup = allExpenseGroups
                .GroupBy(x => x.LoId)
                .ToDictionary(g => g.Key, g => g.ToList());

            vm.AllBatchSummaries = batches.Select(b =>
            {
                hoSoLookup.TryGetValue(b.LoId, out var hs);
                expenseLookup.TryGetValue(b.LoId, out var exps);
                return new TaiChinhBatchSummaryRowViewModel
                {
                    LoId = b.LoId,
                    MaLo = b.MaLo,
                    TenChuong = b.TenCacChuong,
                    DangHoatDong = b.DangHoatDong,
                    NgayTao = b.NgayTao,
                    DoanhThu = hs?.TienBanHeo ?? 0m,
                    TienGiong = hs?.TienGiong ?? 0m,
                    TienCam = exps?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Cam).Sum(x => x.Tong) ?? 0m,
                    TienChuaBenh = exps?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.ChuaBenh).Sum(x => x.Tong) ?? 0m,
                    TienNhanCong = exps?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.NhanCong).Sum(x => x.Tong) ?? 0m,
                    ChiPhiKhac = exps?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Khac).Sum(x => x.Tong) ?? 0m,
                    SoKhoanChi = exps?.Sum(x => x.Dem) ?? 0
                };
            }).ToList();

            var financeActionsAll = new[]
            {
                LichSuHanhDongConstants.CapNhatTaiChinhLo,
                LichSuHanhDongConstants.ThemChiPhiLo,
                LichSuHanhDongConstants.XoaChiPhiLo
            };

            var rawAllAudits = await _context.LichSuXuLys.AsNoTracking()
                .Where(l => l.PhieuId == null
                         && l.NoiDung != null
                         && (financeActionsAll.Contains(l.HanhDong)
                             || (l.HanhDong == LichSuHanhDongConstants.NhapExcel && l.NoiDung.Contains("tài chính lô "))))
                .OrderByDescending(l => l.ThoiDiem)
                .ThenByDescending(l => l.LichSuId)
                .Take(250)
                .Select(l => new
                {
                    l.LichSuId,
                    l.ThoiDiem,
                    l.HanhDong,
                    NoiDung = l.NoiDung ?? string.Empty,
                    NguoiThucHien = l.NguoiDung != null
                        ? (!string.IsNullOrEmpty(l.NguoiDung.HoTen) ? l.NguoiDung.HoTen : (l.NguoiDung.UserName ?? "Người dùng"))
                        : "Người dùng"
                })
                .ToListAsync(HttpContext.RequestAborted);

            var batchByMarker = batches.Select(b => (Marker: $"lô {b.MaLo}:", b.LoId, b.MaLo)).ToList();
            var scopedAudits = new List<TaiChinhAuditItemViewModel>(100);
            foreach (var row in rawAllAudits)
            {
                var matched = batchByMarker.FirstOrDefault(m => row.NoiDung.Contains(m.Marker, StringComparison.OrdinalIgnoreCase));
                if (matched.LoId == 0)
                {
                    if (!isChuTrai) continue;
                    // Giữ bản ghi cũ nếu lô đã đổi mã hoặc xóa nhưng vẫn thuộc Chủ trại
                    scopedAudits.Add(new TaiChinhAuditItemViewModel
                    {
                        LichSuId = row.LichSuId,
                        ThoiDiem = row.ThoiDiem,
                        HanhDong = row.HanhDong,
                        MaLo = "—",
                        LoId = null,
                        NguoiThucHien = row.NguoiThucHien,
                        NoiDung = row.NoiDung
                    });
                }
                else
                {
                    scopedAudits.Add(new TaiChinhAuditItemViewModel
                    {
                        LichSuId = row.LichSuId,
                        ThoiDiem = row.ThoiDiem,
                        HanhDong = row.HanhDong,
                        MaLo = matched.MaLo,
                        LoId = matched.LoId,
                        NguoiThucHien = row.NguoiThucHien,
                        NoiDung = row.NoiDung
                    });
                }

                if (scopedAudits.Count >= 100) break;
            }
            vm.AllBatchAudits = scopedAudits;
        }

        if (selected == null)
        {
            return vm;
        }

        var canManageSelected = isChuTrai || (selected.DangHoatDong && await _authService.CanManageLoAsync(User, selected.LoId));
        var lockedMonths = await _context.KyKhoas.AsNoTracking()
            .Where(k => k.LoId == selected.LoId)
            .OrderByDescending(k => k.Thang)
            .Select(k => k.Thang)
            .ToListAsync(HttpContext.RequestAborted);
        var lockedSet = lockedMonths.ToHashSet();

        vm.MaLo = selected.MaLo;
        vm.TenChuong = selected.TenCacChuong;
        vm.DangHoatDong = selected.DangHoatDong;
        vm.NgayTaoLo = selected.NgayTao;
        vm.CanEditHoSo = isChuTrai;
        vm.CanAddExpense = canManageSelected;
        vm.CanImportExcel = isChuTrai;
        vm.LockedMonths = lockedMonths;

        var ledger = await FcrPeriod.LoadLedgerAsync(_context, selected.LoId, HttpContext.RequestAborted);
        var movements = FcrPeriod.GetEffectiveLedgerDetails(ledger);
        vm.TongMoDan = movements.Where(m => m.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(m => m.SoCon ?? 0);
        vm.TongChet = movements.Where(m => m.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(m => m.SoCon ?? 0);
        vm.TongXuatBanCon = movements.Where(m => m.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(m => m.SoCon ?? 0);
        vm.TongKgXuatThucTe = movements.Where(m => m.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(m => m.SoKg ?? 0m);
        vm.SoDanHienTai = vm.TongMoDan - vm.TongChet - vm.TongXuatBanCon;

        vm.TongCamKgTrenSo = await _context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.PhieuNghiepVu != null
                     && c.PhieuNghiepVu.LoId == selected.LoId
                     && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                     && c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam)
            .SumAsync(c => c.SoKg ?? 0m, HttpContext.RequestAborted);

        var hoSo = await _context.HoSoTaiChinhLos.AsNoTracking()
            .FirstOrDefaultAsync(h => h.LoId == selected.LoId, HttpContext.RequestAborted);

        vm.HoSo = new HoSoTaiChinhInputModel
        {
            LoId = selected.LoId,
            TienGiong = hoSo?.TienGiong ?? 0m,
            DonGiaBanKg = hoSo?.DonGiaBanKg,
            SoKgBanTuyChon = hoSo?.SoKgBanTuyChon,
            TienBanHeo = hoSo?.TienBanHeo ?? 0m,
            GhiChu = hoSo?.GhiChu
        };

        vm.NewExpense = new KhoanChiPhiCreateViewModel
        {
            LoId = selected.LoId,
            LoaiChiPhi = LoaiChiPhiConstants.Cam,
            NgayPhatSinh = DateTime.Today,
            KgMoiBao = 25m
        };

        var rawItems = await _context.KhoanChiPhiLos.AsNoTracking()
            .Where(k => k.LoId == selected.LoId)
            .OrderByDescending(k => k.NgayPhatSinh)
            .ThenByDescending(k => k.ChiPhiId)
            .Select(k => new KhoanChiPhiItemViewModel
            {
                ChiPhiId = k.ChiPhiId,
                LoaiChiPhi = k.LoaiChiPhi,
                NgayPhatSinh = k.NgayPhatSinh,
                NoiDung = k.NoiDung,
                SoLuongBao = k.SoLuongBao,
                KgMoiBao = k.KgMoiBao,
                DonGia = k.DonGia,
                ThanhTien = k.ThanhTien,
                GhiChu = k.GhiChu,
                NguoiTaoId = k.NguoiTaoId,
                NguoiTaoTen = k.NguoiTao != null
                    ? (!string.IsNullOrEmpty(k.NguoiTao.HoTen) ? k.NguoiTao.HoTen : (k.NguoiTao.UserName ?? "Người dùng"))
                    : "Người dùng",
                TaoLuc = k.TaoLuc
            })
            .ToListAsync(HttpContext.RequestAborted);

        foreach (var item in rawItems)
        {
            var isLocked = lockedSet.Contains(new DateTime(item.NgayPhatSinh.Year, item.NgayPhatSinh.Month, 1));
            item.CanDelete = !isLocked && (isChuTrai || (canManageSelected && item.NguoiTaoId == currentUserId));
        }
        vm.ChiPhiItems = rawItems;

        vm.LichSuThayDoi = vm.AllBatchAudits
            .Where(a => a.LoId == selected.LoId)
            .Take(50)
            .ToList();

        return vm;
    }
}
