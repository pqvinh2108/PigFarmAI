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
public class PhieuNghiepVuController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISoPhatSinhService _soPhatSinhService;
    private readonly ILivestockAuthorizationService _authService;

    public PhieuNghiepVuController(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager,
        ISoPhatSinhService soPhatSinhService,
        ILivestockAuthorizationService authService)
    {
        _context = context;
        _userManager = userManager;
        _soPhatSinhService = soPhatSinhService;
        _authService = authService;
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
                .ThenInclude(l => l!.Chuong)
            .Include(p => p.NguoiLap)
            .Include(p => p.NguoiXacNhan)
            .Include(p => p.ChiTietGhiNhans);

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            query = query.Where(p => permittedLoIds.Contains(p.LoId) || p.NguoiLapId == user.Id);
        }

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
                TenChuong = p.LoNuoi != null && p.LoNuoi.Chuong != null ? p.LoNuoi.Chuong.TenChuong : "",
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
        ViewBag.IsNhanVien = isNhanVien;
        ViewBag.CurrentUserId = user.Id;
        ViewBag.LoId = loId;
        ViewBag.LoaiPhieu = loaiPhieu;
        ViewBag.TrangThai = trangThai;

        return View("Index", phieus);
    }

    // GET: PhieuNghiepVu/PendingApproval (Danh sách chờ xác nhận)
    public async Task<IActionResult> PendingApproval(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);

        if (!isChuTrai && !isQuanLy) return Forbid(); // Nhân viên không có quyền duyệt phiếu

        return await Index(loId, null, TrangThaiPhieuConstants.ChoXacNhan);
    }

    // GET: PhieuNghiepVu/Details/5
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.LoNuoi)
                .ThenInclude(l => l!.Chuong)
            .Include(p => p.NguoiLap)
            .Include(p => p.NguoiXacNhan)
            .Include(p => p.ChiTietGhiNhans)
            .Include(p => p.LichSuXuLys)
                .ThenInclude(ls => ls.NguoiDung)
            .FirstOrDefaultAsync(p => p.PhieuId == id);

        if (phieu == null) return NotFound();
        if (!await _authService.CanAccessLoAsync(User, phieu.LoId)) return Forbid();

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
            TenChuong = phieu.LoNuoi?.Chuong?.TenChuong ?? "",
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

        return View(viewModel);
    }

    // GET: PhieuNghiepVu/CreateMoLo
    public async Task<IActionResult> CreateMoLo(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid();

        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuong).Where(l => l.DangHoatDong);

        // Lô chưa từng có phiếu mở đàn chính thức hoặc chờ duyệt
        var existingMoLoLoIds = await _context.PhieuNghiepVus
            .Where(p => p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai != TrangThaiPhieuConstants.Huy)
            .Select(p => p.LoId)
            .ToListAsync();

        loQuery = loQuery.Where(l => !existingMoLoLoIds.Contains(l.LoId));

        if (!isChuTrai)
        {
            var managedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => managedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.Chuong!.TenChuong} (Sức chứa: {l.Chuong.SucChua})"
        }).ToListAsync();

        ViewBag.LoList = new SelectList(loList, "LoId", "TenHienThi", loId);
        ViewBag.IsChuTrai = isChuTrai;

        var model = new MoLoCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"ML-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = DateTime.Now,
            RequestKey = Guid.NewGuid()
        };

        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.Chuong?.TenChuong;
                model.SucChuaChuong = lo.Chuong?.SucChua ?? 0;
            }
        }

        return View(model);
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
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        if (!isChuTrai && !isQuanLy && !isNhanVien) return Forbid();

        // Chống gửi lặp bằng RequestKey
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.RequestKey == model.RequestKey))
        {
            TempData["ErrorMessage"] = "Yêu cầu này đã được gửi trước đó (trùng RequestKey).";
            return RedirectToAction(nameof(Index), new { loId = model.LoId });
        }

        var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == model.LoId);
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

            // Quy tắc: Một lô chỉ mở đàn một lần
            var hasMoLo = await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == model.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai != TrangThaiPhieuConstants.Huy);
            if (hasMoLo)
            {
                ModelState.AddModelError("LoId", "Lô nuôi này đã có phiếu mở đàn trong hệ thống.");
            }

            // Quy tắc: Số con dương, không vượt sức chứa chuồng
            if (model.SoLuongHeo <= 0)
            {
                ModelState.AddModelError("SoLuongHeo", "Số lượng heo mở đàn phải lớn hơn 0.");
            }
            else if (lo.Chuong != null && model.SoLuongHeo > lo.Chuong.SucChua)
            {
                ModelState.AddModelError("SoLuongHeo", $"Số lượng nhập đàn ({model.SoLuongHeo} con) vượt quá sức chứa thiết kế của chuồng ({lo.Chuong.SucChua} con).");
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
            bool directConfirm = isChuTrai && model.XacNhanNgay && !isDraft;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Khóa hàng Lô nuôi ở mức SQL Server
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", lo.LoId);

                if (!lo.DangHoatDong || model.PhatSinhLuc > DateTime.Now)
                    throw new InvalidOperationException("Lô phải đang hoạt động và thời điểm mở đàn không được ở tương lai.");
                if (await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == lo.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai != TrangThaiPhieuConstants.Huy))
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
                    SucChuaTaiMo = lo.Chuong?.SucChua,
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

        // Reload dropdown
        IQueryable<LoNuoi> loQueryReload = _context.LoNuois.Include(l => l.Chuong).Where(l => l.DangHoatDong);
        if (!isChuTrai)
        {
            var managedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQueryReload = loQueryReload.Where(l => managedLoIds.Contains(l.LoId));
        }

        var loListReload = await loQueryReload.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.Chuong!.TenChuong} (Sức chứa: {l.Chuong.SucChua})"
        }).ToListAsync();

        ViewBag.LoList = new SelectList(loListReload, "LoId", "TenHienThi", model.LoId);
        ViewBag.IsChuTrai = isChuTrai;
        return View(model);
    }

    // GET: PhieuNghiepVu/CreateChamSoc
    public async Task<IActionResult> CreateChamSoc(long? loId)
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        // Chỉ cho phép ghi nhật ký cho lô ĐÃ MỞ ĐÀN chính thức
        var openedLoIds = await _context.PhieuNghiepVus
            .Where(p => p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .Select(p => p.LoId)
            .ToListAsync();

        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuong).Where(l => l.DangHoatDong && openedLoIds.Contains(l.LoId));

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.Chuong!.TenChuong}"
        }).ToListAsync();

        ViewBag.LoList = new SelectList(loList, "LoId", "TenHienThi", loId);
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsNhanVien = isNhanVien;

        var model = new ChamSocCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"CS-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = DateTime.Now,
            RequestKey = Guid.NewGuid()
        };

        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.Chuong?.TenChuong;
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

        var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            var canManage = await _authService.CanManageLoAsync(User, lo.LoId);
            if (!canManage) return Forbid();

            if (!lo.DangHoatDong || !await _context.PhieuNghiepVus.AnyAsync(p => p.LoId == lo.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc))
                ModelState.AddModelError("LoId", "Chỉ được ghi chăm sóc cho lô đang hoạt động và đã mở đàn chính thức.");
            if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == lo.LoId && n.Ngay == model.PhatSinhLuc.Date && n.ChotLuc != null))
                ModelState.AddModelError("PhatSinhLuc", "Ngày này đã chốt. Cần bỏ chốt trước khi bổ sung phiếu.");
            if (model.PhatSinhLuc > DateTime.Now)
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
                if (string.IsNullOrWhiteSpace(model.NguyenNhanChet))
                {
                    ModelState.AddModelError("NguyenNhanChet", "Vui lòng nhập nguyên nhân hoặc biểu hiện khi có heo chết.");
                }
            }

            // Phải có ít nhất 1 nội dung ghi nhận thực tế hoặc xác nhận kiểm tra
            bool hasValidInput = (model.SoKgCam.HasValue && model.SoKgCam.Value > 0) ||
                                 (model.SoConChet.HasValue && model.SoConChet.Value > 0) ||
                                 !string.IsNullOrWhiteSpace(model.BieuHienQuanSat) ||
                                 model.DaKiemTraKhongChet ||
                                 model.DaKiemTraKhongQuanSat;

            if (!hasValidInput)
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
            bool isDraft = submitAction == "draft" || model.LuuNhap;
            // Nhân viên KHÔNG BAO GIỜ được tự xác nhận
            bool directConfirm = !isDraft && (isChuTrai || isQuanLy) && model.XacNhanNgay;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Khóa hàng Lô nuôi ở mức SQL Server
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT LoId FROM LoNuois WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", lo.LoId);

                var phieu = new PhieuNghiepVu
                {
                    MaPhieu = model.MaPhieu.Trim().ToUpper(),
                    LoId = model.LoId,
                    NguoiLapId = user.Id,
                    LoaiPhieu = LoaiPhieuConstants.ChamSoc,
                    TaoLuc = DateTime.Now,
                    TrangThai = isDraft ? TrangThaiPhieuConstants.Nhap : (directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan),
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
                        : $"Đã gửi phiếu chăm sóc {phieu.MaPhieu} thành công. Phiếu đang ở trạng thái 'Chờ xác nhận' từ Quản lý.");

                return RedirectToAction(nameof(Details), new { id = phieu.PhieuId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi trong quá trình tạo phiếu chăm sóc: " + ex.Message);
            }
        }

        // Reload dropdown
        var openedLoIdsReload = await _context.PhieuNghiepVus
            .Where(p => p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .Select(p => p.LoId)
            .ToListAsync();

        IQueryable<LoNuoi> loQueryReload = _context.LoNuois.Include(l => l.Chuong).Where(l => l.DangHoatDong && openedLoIdsReload.Contains(l.LoId));
        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQueryReload = loQueryReload.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loListReload = await loQueryReload.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.Chuong!.TenChuong}"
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
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isChuTrai = await _userManager.IsInRoleAsync(user, AppRoles.ChuTrai);
        var isQuanLy = await _userManager.IsInRoleAsync(user, AppRoles.QuanLy);
        var isNhanVien = await _userManager.IsInRoleAsync(user, AppRoles.NhanVien);

        ViewBag.LoList = await BuildOpenedBatchSelectListAsync(isChuTrai, loId);
        ViewBag.IsChuTrai = isChuTrai;
        ViewBag.IsQuanLy = isQuanLy;
        ViewBag.IsNhanVien = isNhanVien;

        var model = new CanMauCreateViewModel
        {
            LoId = loId ?? 0,
            MaPhieu = $"CM-{DateTime.Now:yyyyMMddHHmmss}",
            PhatSinhLuc = DateTime.Now,
            SoConCanMau = 10,
            PhuongPhap = "Cân ngẫu nhiên ô đại diện",
            RequestKey = Guid.NewGuid()
        };

        if (loId.HasValue)
        {
            var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.Chuong?.TenChuong;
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

        var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            var canManage = await _authService.CanManageLoAsync(User, lo.LoId);
            if (!canManage) return Forbid();

            var isOpened = await _context.PhieuNghiepVus.AnyAsync(p =>
                p.LoId == lo.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);
            if (!lo.DangHoatDong || !isOpened)
                ModelState.AddModelError("LoId", "Chỉ được cân mẫu cho lô đang hoạt động và đã mở đàn chính thức.");

            if (model.PhatSinhLuc > DateTime.Now)
                ModelState.AddModelError("PhatSinhLuc", "Thời điểm cân mẫu không được ở tương lai.");

            model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(lo.LoId);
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

        var maPhieuNormalized = model.MaPhieu.Trim().ToUpper();
        if (await _context.PhieuNghiepVus.AnyAsync(p => p.MaPhieu == maPhieuNormalized))
            ModelState.AddModelError("MaPhieu", "Mã phiếu đã tồn tại trong hệ thống.");

        if (ModelState.IsValid && lo != null)
        {
            bool isDraft = submitAction == "draft" || model.LuuNhap;
            bool directConfirm = !isDraft && (isChuTrai || isQuanLy) && model.XacNhanNgay;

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
                    LoaiPhieu = LoaiPhieuConstants.CanMau,
                    TaoLuc = DateTime.Now,
                    TrangThai = isDraft ? TrangThaiPhieuConstants.Nhap : (directConfirm ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan),
                    PhuongPhap = model.PhuongPhap?.Trim(),
                    GhiChu = model.GhiChu?.Trim(),
                    RequestKey = model.RequestKey
                };

                if (directConfirm)
                {
                    phieu.NguoiXacNhanId = user.Id;
                    phieu.XacNhanLuc = DateTime.Now;
                }

                decimal avgWeight = model.TrongLuongBinhQuan;
                phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                {
                    STT = 1,
                    LoaiGhiNhan = LoaiGhiNhanConstants.CanMau,
                    PhatSinhLuc = model.PhatSinhLuc,
                    SoCon = model.SoConCanMau,
                    SoKg = model.TongKhoiLuongMauKg,
                    NoiDung = $"Cân mẫu {model.SoConCanMau} con, tổng {model.TongKhoiLuongMauKg:N1} kg (Bình quân {avgWeight:N2} kg/con). Phương pháp: {model.PhuongPhap}. {model.GhiChu}".Trim()
                });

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
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        // Idempotency: Nếu phiếu đã chính thức rồi thì trả về thành công không ghi trùng
        if (phieu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
        {
            TempData["SuccessMessage"] = $"Phiếu {phieu.MaPhieu} đã ở trạng thái Chính thức trước đó. Không ghi trùng sổ.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (phieu.TrangThai != TrangThaiPhieuConstants.ChoXacNhan && phieu.TrangThai != TrangThaiPhieuConstants.Nhap)
        {
            TempData["ErrorMessage"] = "Phiếu này không ở trạng thái có thể phê duyệt.";
            return RedirectToAction(nameof(Details), new { id });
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
        else if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc || phieu.LoaiPhieu == LoaiPhieuConstants.CanMau)
        {
            if (!isChuTrai && !isQuanLy)
            {
                TempData["ErrorMessage"] = "Chỉ Quản lý hoặc Chủ trang trại mới có thẩm quyền phê duyệt phiếu Chăm sóc / Cân mẫu.";
                return RedirectToAction(nameof(Details), new { id });
            }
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

            var dates = phieu.ChiTietGhiNhans.Select(c => c.PhatSinhLuc.Date).Distinct().ToList();
            if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == phieu.LoId && dates.Contains(n.Ngay) && n.ChotLuc != null))
                throw new InvalidOperationException("Phiếu thuộc ngày đã chốt. Cần bỏ chốt trước khi phê duyệt.");
            phieu.TrangThai = TrangThaiPhieuConstants.ChinhThuc;
            phieu.NguoiXacNhanId = user.Id;
            phieu.XacNhanLuc = DateTime.Now;

            await _context.SaveChangesAsync();

            // Ghi sổ phát sinh số đàn
            var (postOk, postErr) = await _soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, user.Id);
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
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        // Kiểm tra thẩm quyền trả lại theo loại phiếu (đồng bộ với Approve)
        if (phieu.LoaiPhieu == LoaiPhieuConstants.MoLo || phieu.LoaiPhieu == LoaiPhieuConstants.XuatBan)
        {
            if (!isChuTrai)
            {
                TempData["ErrorMessage"] = "Chỉ Chủ trang trại mới có quyền trả lại phiếu Mở đàn / Xuất bán.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        else if (phieu.LoaiPhieu == LoaiPhieuConstants.ChamSoc || phieu.LoaiPhieu == LoaiPhieuConstants.CanMau)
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

        var phieu = await _context.PhieuNghiepVus.FindAsync(id);
        if (phieu == null) return NotFound();
        if (!await _authService.CanManageLoAsync(User, phieu.LoId)) return Forbid();

        if (phieu.TrangThai != TrangThaiPhieuConstants.Nhap && phieu.TrangThai != TrangThaiPhieuConstants.TraLai)
        {
            TempData["ErrorMessage"] = "Phiếu không ở trạng thái cần gửi duyệt.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (phieu.NguoiLapId != user.Id) return Forbid();
        phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;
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
            var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == loId.Value);
            if (lo != null)
            {
                model.MaLo = lo.MaLo;
                model.TenChuong = lo.Chuong?.TenChuong;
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

        var lo = await _context.LoNuois.Include(l => l.Chuong).FirstOrDefaultAsync(l => l.LoId == model.LoId);
        if (lo == null)
        {
            ModelState.AddModelError("LoId", "Lô nuôi không tồn tại.");
        }
        else
        {
            if (!await _authService.CanManageLoAsync(User, lo.LoId)) return Forbid();

            var isOpened = await _context.PhieuNghiepVus.AnyAsync(p =>
                p.LoId == lo.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc);
            if (!lo.DangHoatDong || !isOpened)
                ModelState.AddModelError("LoId", "Chỉ được xuất bán cho lô đang hoạt động và đã mở đàn chính thức.");

            if (model.PhatSinhLuc > DateTime.Now)
                ModelState.AddModelError("PhatSinhLuc", "Thời điểm xuất bán không được ở tương lai.");

            if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == lo.LoId && n.Ngay == model.PhatSinhLuc.Date && n.ChotLuc != null))
                ModelState.AddModelError("PhatSinhLuc", "Ngày này đã chốt. Cần bỏ chốt trước khi lập phiếu xuất bán.");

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
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuong)
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == id);

        if (phieu == null) return NotFound();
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
                TenChuong = phieu.LoNuoi?.Chuong?.TenChuong,
                SucChuaChuong = phieu.LoNuoi?.Chuong?.SucChua ?? 0,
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
                TenChuong = phieu.LoNuoi?.Chuong?.TenChuong,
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
                TenChuong = phieu.LoNuoi?.Chuong?.TenChuong,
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
                TenChuong = phieu.LoNuoi?.Chuong?.TenChuong,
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
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuong)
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
        model.TenChuong = phieu.LoNuoi?.Chuong?.TenChuong;
        model.SucChuaChuong = phieu.LoNuoi?.Chuong?.SucChua ?? 0;

        if (model.PhatSinhLuc > DateTime.Now)
            ModelState.AddModelError("PhatSinhLuc", "Thời điểm mở đàn không được ở tương lai.");
        if (model.SoLuongHeo <= 0)
            ModelState.AddModelError("SoLuongHeo", "Số lượng heo mở đàn phải lớn hơn 0.");
        else if (phieu.LoNuoi?.Chuong != null && model.SoLuongHeo > phieu.LoNuoi.Chuong.SucChua)
            ModelState.AddModelError("SoLuongHeo", $"Số lượng nhập đàn ({model.SoLuongHeo} con) vượt quá sức chứa của chuồng ({phieu.LoNuoi.Chuong.SucChua} con).");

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
                phieu.SucChuaTaiMo = phieu.LoNuoi?.Chuong?.SucChua;
                if (sendNow) phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;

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
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuong)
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
        model.TenChuong = phieu.LoNuoi?.Chuong?.TenChuong;
        model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);

        if (model.PhatSinhLuc > DateTime.Now)
            ModelState.AddModelError("PhatSinhLuc", "Không được ghi nhận nghiệp vụ trong tương lai.");

        if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == phieu.LoId && n.Ngay == model.PhatSinhLuc.Date && n.ChotLuc != null))
            ModelState.AddModelError("PhatSinhLuc", "Ngày này đã chốt. Cần bỏ chốt trước khi sửa phiếu.");

        if (model.SoConChet.HasValue && model.SoConChet.Value > 0)
        {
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
        if (!hasValidInput)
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

                bool sendNow = submitAction == "send";
                phieu.MaPhieu = maPhieuNormalized;
                if (sendNow) phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;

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
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuong)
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
        model.TenChuong = phieu.LoNuoi?.Chuong?.TenChuong;
        model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);

        if (model.PhatSinhLuc > DateTime.Now)
            ModelState.AddModelError("PhatSinhLuc", "Thời điểm xuất bán không được ở tương lai.");
        if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == phieu.LoId && n.Ngay == model.PhatSinhLuc.Date && n.ChotLuc != null))
            ModelState.AddModelError("PhatSinhLuc", "Ngày này đã chốt. Cần bỏ chốt trước khi sửa phiếu xuất bán.");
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
                if (sendNow) phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;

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
            .Include(p => p.LoNuoi).ThenInclude(l => l!.Chuong)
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
        model.TenChuong = phieu.LoNuoi?.Chuong?.TenChuong;
        model.SoDanHienTai = await _soPhatSinhService.GetCurrentStockAsync(phieu.LoId);

        if (model.PhatSinhLuc > DateTime.Now)
            ModelState.AddModelError("PhatSinhLuc", "Thời điểm cân mẫu không được ở tương lai.");
        if (model.SoConCanMau <= 0)
            ModelState.AddModelError("SoConCanMau", "Số con heo cân mẫu phải lớn hơn 0.");
        else if (model.SoConCanMau > model.SoDanHienTai)
            ModelState.AddModelError("SoConCanMau", $"Số con cân mẫu không được vượt quá tổng đàn hiện có ({model.SoDanHienTai} con).");
        if (model.TongKhoiLuongMauKg <= 0)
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

                bool sendNow = submitAction == "send";
                phieu.MaPhieu = maPhieuNormalized;
                phieu.PhuongPhap = model.PhuongPhap?.Trim();
                phieu.GhiChu = model.GhiChu?.Trim();
                if (sendNow) phieu.TrangThai = TrangThaiPhieuConstants.ChoXacNhan;

                _context.ChiTietGhiNhans.RemoveRange(phieu.ChiTietGhiNhans);
                decimal avgWeight = model.TrongLuongBinhQuan;
                phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                {
                    STT = 1,
                    LoaiGhiNhan = LoaiGhiNhanConstants.CanMau,
                    PhatSinhLuc = model.PhatSinhLuc,
                    SoCon = model.SoConCanMau,
                    SoKg = model.TongKhoiLuongMauKg,
                    NoiDung = $"Cân mẫu {model.SoConCanMau} con, tổng {model.TongKhoiLuongMauKg:N1} kg (Bình quân {avgWeight:N2} kg/con). Phương pháp: {model.PhuongPhap}. {model.GhiChu}".Trim()
                });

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
        var openedLoIds = await _context.PhieuNghiepVus
            .Where(p => p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .Select(p => p.LoId)
            .ToListAsync();

        IQueryable<LoNuoi> loQuery = _context.LoNuois.Include(l => l.Chuong)
            .Where(l => l.DangHoatDong && openedLoIds.Contains(l.LoId));

        if (!isChuTrai)
        {
            var permittedLoIds = await _authService.GetPermittedLoIdsAsync(User);
            loQuery = loQuery.Where(l => permittedLoIds.Contains(l.LoId));
        }

        var loList = await loQuery.Select(l => new
        {
            l.LoId,
            TenHienThi = $"{l.MaLo} - Chuồng {l.Chuong!.TenChuong}"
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
            if (nhatKy.ChotLuc.HasValue) throw new InvalidOperationException("Ngày đã chốt, không thể bổ sung dữ liệu.");
            if (hasCam) nhatKy.DaKiemTraCam = true;
            if (hasChet) nhatKy.DaKiemTraChet = true;
            if (hasQuanSat) nhatKy.DaKiemTraQuanSat = true;
        }

        await _context.SaveChangesAsync();
    }
}
