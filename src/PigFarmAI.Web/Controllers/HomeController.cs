using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class HomeController(ApplicationDbContext context, ILivestockAuthorizationService authorization,
    UserManager<ApplicationUser> userManager,
    ILogger<HomeController> logger) : Controller
{
    public async Task<IActionResult> Index()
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
            var barns = context.Chuongs.AsQueryable();
            if (!isChuTrai)
                barns = barns.Where(c => c.LoNuois.Any(l => permitted.Contains(l.LoId)));

            model.TongSoChuong = await barns.CountAsync();
            model.TongSucChua = await barns.SumAsync(c => (int?)c.SucChua) ?? 0;

            var batches = await context.LoNuois.AsNoTracking()
                .Include(l => l.Chuong)
                .Include(l => l.PhanCongs).ThenInclude(p => p.NguoiDung)
                .Where(l => l.DangHoatDong && permitted.Contains(l.LoId))
                .ToListAsync();

            model.SoLoDangNuoi = batches.Count;
            model.ChuongDangDung = batches.Select(l => l.ChuongId).Distinct().Count();

            // Phiếu chờ duyệt & phiếu trả lại (phân tách đúng thẩm quyền Chủ trại vs Quản lý)
            var pendingTicketsQuery = context.PhieuNghiepVus.AsNoTracking()
                .Where(p => permitted.Contains(p.LoId) && p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

            if (isChuTrai)
            {
                var pendingTickets = await pendingTicketsQuery
                    .Select(p => new { p.LoaiPhieu })
                    .ToListAsync();
                model.PhieuChoDuyet = pendingTickets.Count;
                model.DonXuatBanChoDuyet = pendingTickets.Count(p => p.LoaiPhieu == LoaiPhieuConstants.XuatBan);
            }
            else if (isQuanLy)
            {
                var managerPending = await pendingTicketsQuery
                    .Where(p => p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || p.LoaiPhieu == LoaiPhieuConstants.CanMau)
                    .OrderByDescending(p => p.TaoLuc)
                    .ThenByDescending(p => p.PhieuId)
                    .Select(p => new PendingShiftTicketViewModel
                    {
                        PhieuId = p.PhieuId,
                        MaPhieu = p.MaPhieu,
                        LoaiPhieu = p.LoaiPhieu,
                        MaLo = p.LoNuoi != null ? p.LoNuoi.MaLo : string.Empty,
                        NguoiLap = p.NguoiLap != null ? (p.NguoiLap.HoTen ?? p.NguoiLap.UserName ?? "Nhân viên") : "Nhân viên",
                        NgayNghiepVu = p.TaoLuc,
                        GhiChu = p.GhiChu
                    })
                    .ToListAsync();
                model.PhieuChoDuyet = managerPending.Count;
                model.PendingShiftTickets = managerPending.Take(8).ToList();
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
            var ledgerEntries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
                .Include(s => s.PhieuCanCu)
                .Include(s => s.ChiTietNguon)
                .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)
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
                         && p.LoaiPhieu == LoaiPhieuConstants.MoLo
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

                int soNgayNuoi = Math.Max(0, (today - batch.NgayTao.Date).Days);
                decimal? trongLuongHienTai = kgCanMauGanNhat;
                if (!trongLuongHienTai.HasValue && initial > 0)
                {
                    decimal baseGiong = trongLuongGiongBinhQuan ?? 20m;
                    trongLuongHienTai = Math.Round(Math.Min(115m, baseGiong + (soNgayNuoi * 0.70m)), 1);
                }

                // Kiểm tra lịch cân mẫu định kỳ (Mốc 45, 60, 90, 110 ngày tuổi)
                bool coLichCanMauSapToi = (soNgayNuoi >= 42 && soNgayNuoi <= 48) ||
                                         (soNgayNuoi >= 57 && soNgayNuoi <= 63) ||
                                         (soNgayNuoi >= 87 && soNgayNuoi <= 93) ||
                                         (soNgayNuoi >= 107 && soNgayNuoi <= 113);

                var batchItem = new ActiveBatchItemViewModel
                {
                    LoId = batch.LoId,
                    MaLo = batch.MaLo,
                    TenChuong = batch.Chuong?.TenChuong ?? "",
                    MaChuong = batch.Chuong?.MaChuong ?? "",
                    NgayBatDau = batch.NgayTao,
                    SoConBanDau = initial,
                    SoConHienTai = stock,
                    DaChotHomNay = closedToday,
                    DaCapCamHomNay = fedToday,
                    QuanLyPhuTrach = managerName,
                    NhanVienPhuTrach = staffNames,
                    TrangThai = initial > 0 ? "Đang nuôi" : "Chờ mở đàn",
                    SucChuaChuong = batch.Chuong?.SucChua ?? 0,
                    TrongLuongBinhQuanKg = trongLuongHienTai,
                    DuKienXuatBan = duKienXuat,
                    CoLichCanMauSapToi = coLichCanMauSapToi
                };
                model.ActiveBatches.Add(batchItem);
                model.TongSoHeoHienTai += stock;

                // CẢNH BÁO MỤC 17:
                // 1. Cảnh báo tỷ lệ chết > 3%
                if (initial > 0)
                {
                    decimal tyLeHaoHut = Math.Round((decimal)chet / initial * 100m, 1);
                    if (tyLeHaoHut > 3.0m)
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
                            ActionText = "Xem hồ sơ lô"
                        });
                    }
                }

                // 2. Cảnh báo lô chưa cấp cám hôm nay
                if (initial > 0 && !fedToday)
                {
                    model.Alerts.Add(new DashboardAlertViewModel
                    {
                        Level = "warning",
                        Title = $"Lô {batch.MaLo} ({batch.Chuong?.MaChuong}) chưa ghi nhận cấp cám hôm nay",
                        Description = "Nhân viên chăm sóc cần lập phiếu chăm sóc cấp cám để Quản lý duyệt.",
                        Controller = "PhieuNghiepVu",
                        Action = "CreateChamSoc",
                        LoId = batch.LoId,
                        BatchCode = batch.MaLo,
                        ActionText = "+ Lập phiếu cám"
                    });
                }

                // 3. Cảnh báo đến kỳ cân mẫu định kỳ
                if (initial > 0 && coLichCanMauSapToi && (canMauGanNhat == null || (today - canMauGanNhat.PhatSinhLuc.Date).Days > 10))
                {
                    model.SoLoDenLichCanMau++;
                    if (isChuTrai || isQuanLy)
                    {
                        model.Alerts.Add(new DashboardAlertViewModel
                        {
                            Level = "info",
                            Title = $"Lô {batch.MaLo} ({soNgayNuoi} ngày tuổi) đến kỳ cân mẫu định kỳ",
                            Description = "Cân mẫu ngẫu nhiên đại diện đàn để cập nhật chỉ số tăng trọng và FCR.",
                            Controller = "PhieuNghiepVu",
                            Action = "CreateCanMau",
                            LoId = batch.LoId,
                            BatchCode = batch.MaLo,
                            ActionText = "+ Cân mẫu"
                        });
                    }
                }

                // 4. Cảnh báo sắp đến ngày xuất bán hoặc quá hạn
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
                                Description = $"Hiện còn {stock} con tại chuồng {batch.Chuong?.MaChuong}. Chuẩn bị liên hệ thương lái và lập đơn xuất.",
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
            if (initialTotal > 0) model.TyLeSongTrungBinh = Math.Round(100d * model.TongSoHeoHienTai / initialTotal, 1);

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

            // Cảnh báo phiếu chờ duyệt cho Chủ trại & Quản lý
            if (model.PhieuChoDuyet > 0 && (isChuTrai || isQuanLy))
            {
                model.Alerts.Add(new DashboardAlertViewModel
                {
                    Level = "success",
                    Title = $"{model.PhieuChoDuyet} phiếu nghiệp vụ đang chờ xét duyệt",
                    Description = model.DonXuatBanChoDuyet > 0
                        ? $"Trong đó có {model.DonXuatBanChoDuyet} đơn xuất bán cần Chủ trại phê duyệt chính thức."
                        : "Kiểm tra và phê duyệt để cập nhật số liệu vào sổ phát sinh.",
                    Controller = "PhieuNghiepVu",
                    Action = "PendingApproval",
                    ActionText = "Phê duyệt ngay"
                });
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
            model = new DashboardViewModel { HasRealData = false, TyLeSongTrungBinh = 0 };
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
        _ => ("bi-journal-text", "success")
    };

    [AllowAnonymous]
    public IActionResult Privacy() => View();

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
