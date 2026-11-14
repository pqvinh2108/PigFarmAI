using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy + "," + AppRoles.NhanVien)]
public class TroLyAIController(
    IOpenAiChatService chat,
    ILivestockAuthorizationService authService,
    ApplicationDbContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var permitted = await authService.GetPermittedLoIdsAsync(User);
        var batches = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuong)
            .Where(l => permitted.Contains(l.LoId) && l.DangHoatDong)
            .OrderBy(l => l.MaLo)
            .Select(l => new { l.LoId, l.MaLo, TenChuong = l.Chuong != null ? $"{l.Chuong.MaChuong} - {l.Chuong.TenChuong}" : "" })
            .ToListAsync();

        ViewBag.Batches = batches;
        ViewBag.IsConfigured = chat.IsConfigured;
        ViewBag.IsChuTrai = User.IsInRole(AppRoles.ChuTrai);
        ViewBag.IsQuanLy = User.IsInRole(AppRoles.QuanLy);
        ViewBag.IsNhanVien = User.IsInRole(AppRoles.NhanVien);

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("ai-chat")]
    [RequestSizeLimit(24576)]
    public async Task<IActionResult> Ask([FromBody] AiQuestion? question, CancellationToken cancellationToken)
    {
        if (await authService.IsAdminRestrictedAsync(User)) return Forbid();
        if (question == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(question.Message))
            return BadRequest(new { error = "Vui lòng nhập câu hỏi từ 1 đến 2000 ký tự." });

        var history = question.History ?? [];
        if (history.Count > 6 || history.Any(t => t == null || (t.Role != "user" && t.Role != "assistant") ||
            string.IsNullOrWhiteSpace(t.Content) || t.Content.Length > 6000) || history.Sum(t => t.Content.Length) > 12000)
            return BadRequest(new { error = "Lịch sử trò chuyện quá dài hoặc không hợp lệ. Hãy bắt đầu cuộc trò chuyện mới." });

        // Xây dựng ngữ cảnh dữ liệu thực tế từ Database theo phân quyền (Mục 21)
        string? systemContext = await BuildSystemContextAsync(User, question.Scope, question.LoId, cancellationToken);

        var result = await chat.AskAsync(question.Message.Trim(), history, cancellationToken, systemContext);
        return StatusCode(result.StatusCode, new { answer = result.Answer, error = result.Error });
    }

    private async Task<string?> BuildSystemContextAsync(ClaimsPrincipal user, string? scope, long? loId, CancellationToken ct)
    {
        var normalizedScope = string.IsNullOrWhiteSpace(scope) ? "CHUNG" : scope.Trim().ToUpperInvariant();
        if (normalizedScope == "CHUNG") return null;

        var permitted = await authService.GetPermittedLoIdsAsync(user);
        var role = user.IsInRole(AppRoles.ChuTrai) ? "Chủ Trại" : (user.IsInRole(AppRoles.QuanLy) ? "Quản Lý" : "Nhân Viên");

        // 1. Phân tích 1 lô cụ thể (MOT_LO)
        if (normalizedScope == "MOT_LO" && loId.HasValue)
        {
            if (!permitted.Contains(loId.Value))
            {
                return $"[CẢNH BÁO PHÂN QUYỀN]: Người dùng ({role}) không có quyền truy cập dữ liệu của lô ID #{loId.Value}.";
            }

            var batch = await context.LoNuois.AsNoTracking()
                .Include(l => l.Chuong)
                .FirstOrDefaultAsync(l => l.LoId == loId.Value, ct);
            if (batch == null) return null;

            var entries = await context.SoPhatSinhs.AsNoTracking()
                .Include(s => s.ChiTietNguon)
                .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)
                .Where(s => s.PhieuCanCu != null && s.PhieuCanCu.LoId == batch.LoId)
                .ToListAsync(ct);

            var (moDan, chet, xuat, ton, kgXuat) = AggregateStockEntries(entries);

            var totalCamKg = await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.LoId == batch.LoId
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .SumAsync(c => (decimal?)c.SoKg, ct) ?? 0m;

            var moLoTicket = await context.PhieuNghiepVus.AsNoTracking()
                .Include(p => p.ChiTietGhiNhans)
                .Where(p => p.LoId == batch.LoId && p.LoaiPhieu == LoaiPhieuConstants.MoLo && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .OrderBy(p => p.TaoLuc)
                .FirstOrDefaultAsync(ct);

            decimal? tongKgGiong = moLoTicket?.ChiTietGhiNhans.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoKg);
            decimal? trongLuongGiongBinhQuan = (tongKgGiong.HasValue && moDan > 0) ? Math.Round(tongKgGiong.Value / moDan, 1) : null;
            DateTime? duKienXuat = moLoTicket?.DuKienLuc;

            var canMauGanNhat = await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.LoId == batch.LoId
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .OrderByDescending(c => c.PhatSinhLuc)
                .FirstOrDefaultAsync(ct);

            decimal? kgCanMau = (canMauGanNhat != null && canMauGanNhat.SoKg.HasValue && canMauGanNhat.SoCon > 0)
                ? Math.Round(canMauGanNhat.SoKg.Value / canMauGanNhat.SoCon.Value, 1) : null;

            int soNgayNuoi = Math.Max(0, (DateTime.Today - batch.NgayTao.Date).Days);
            decimal? adg = null;
            if (kgCanMau.HasValue && trongLuongGiongBinhQuan.HasValue && soNgayNuoi > 0)
            {
                decimal delta = kgCanMau.Value - trongLuongGiongBinhQuan.Value;
                if (delta > 0) adg = Math.Round((delta / soNgayNuoi) * 1000m, 0);
            }

            decimal baseWeight = trongLuongGiongBinhQuan ?? 20m;
            decimal trongLuongHienTai = kgCanMau
                ?? Math.Round(Math.Min(115m, baseWeight + (soNgayNuoi * 0.70m)), 1);
            decimal kgTangTrong = (ton * trongLuongHienTai) + kgXuat - (moDan * baseWeight);
            decimal? fcr = (kgTangTrong > 0 && totalCamKg > 0) ? Math.Round(totalCamKg / kgTangTrong, 2) : null;
            decimal tyLeHaoHut = moDan > 0 ? Math.Round((decimal)chet / moDan * 100m, 1) : 0m;

            var sb = new StringBuilder();
            sb.AppendLine($"[HỒ SƠ THỰC TẾ LÔ {batch.MaLo}] (Người hỏi: {role})");
            sb.AppendLine($"- Chuồng: {batch.Chuong?.MaChuong} - {batch.Chuong?.TenChuong} (Sức chứa: {batch.Chuong?.SucChua} con)");
            sb.AppendLine($"- Trạng thái: {(batch.DangHoatDong ? "Đang nuôi" : "Đã kết thúc")} | Ngày tuổi: {soNgayNuoi} ngày");
            sb.AppendLine($"- Mở đàn: {moDan} con (Khối lượng giống BQ: {trongLuongGiongBinhQuan?.ToString("0.0") ?? "20.0"} kg/con, Nguồn: {moLoTicket?.BenNhan ?? "Chưa rõ"})");
            sb.AppendLine($"- Tồn đàn hiện tại: {ton} con | Đã xuất bán: {xuat} con | Heo chết: {chet} con (Hao hụt: {tyLeHaoHut}%)");
            sb.AppendLine($"- Cám tiêu thụ lũy kế: {totalCamKg:N1} kg");
            sb.AppendLine($"- Cân mẫu gần nhất: {(kgCanMau.HasValue ? $"{kgCanMau:0.0} kg/con (Ngày {canMauGanNhat?.PhatSinhLuc:dd/MM/yyyy})" : "Chưa có đợt cân mẫu")}");
            sb.AppendLine($"- Tốc độ tăng trọng bình quân ngày (ADG): {(adg.HasValue ? $"+{adg:0} g/ngày" : "Đang theo dõi")}");
            sb.AppendLine($"- Hệ số tiêu tốn thức ăn (FCR): {(fcr.HasValue ? $"{fcr:0.00}" : "Đang tích lũy")}");
            if (duKienXuat.HasValue)
            {
                int days = (int)(duKienXuat.Value.Date - DateTime.Today).TotalDays;
                sb.AppendLine($"- Dự kiến xuất chuồng: {duKienXuat:dd/MM/yyyy} ({(days < 0 ? $"ĐÃ QUÁ HẠN {Math.Abs(days)} NGÀY" : (days <= 7 ? $"SẮP ĐẾN HẠN: Còn {days} ngày" : $"Còn {days} ngày"))})");
            }
            if (tyLeHaoHut > 3.0m)
            {
                sb.AppendLine($"[CẢNH BÁO NGUY HIỂM]: Tỷ lệ chết {tyLeHaoHut}% vượt ngưỡng an toàn cho phép (3.0%). Cần lưu ý dịch tễ và an toàn sinh học.");
            }
            return sb.ToString();
        }

        // 2. Phân tích toàn trang trại (TOAN_TRAI)
        if (normalizedScope == "TOAN_TRAI")
        {
            var batches = await context.LoNuois.AsNoTracking()
                .Include(l => l.Chuong)
                .Where(l => permitted.Contains(l.LoId) && l.DangHoatDong)
                .ToListAsync(ct);

            var loIds = batches.Select(b => b.LoId).ToList();
            var entries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
                .Include(s => s.ChiTietNguon)
                .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)
                .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
                .ToListAsync(ct);

            int tongMoDan = 0, tongChet = 0, tongXuat = 0, tongTon = 0;
            var entriesByLo = entries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

            var sb = new StringBuilder();
            sb.AppendLine($"[BÁO CÁO TỔNG QUAN TOÀN TRANG TRẠI] (Người hỏi: {role})");
            sb.AppendLine($"- Số lô đang nuôi trong phạm vi quản lý: {batches.Count} lô");

            var totalCamKg = loIds.Count == 0 ? 0m : await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc
                         && loIds.Contains(c.PhieuNghiepVu.LoId))
                .SumAsync(c => (decimal?)c.SoKg, ct) ?? 0m;

            var alerts = new List<string>();

            foreach (var b in batches)
            {
                entriesByLo.TryGetValue(b.LoId, out var bEntries);
                bEntries ??= [];

                var (bMo, bChet, bXuat, bTon, _) = AggregateStockEntries(bEntries);

                tongMoDan += bMo;
                tongChet += bChet;
                tongXuat += bXuat;
                tongTon += bTon;

                if (bMo > 0)
                {
                    decimal haoHut = Math.Round((decimal)bChet / bMo * 100m, 1);
                    if (haoHut > 3.0m) alerts.Add($"Lô {b.MaLo} có tỷ lệ chết cao {haoHut}% ({bChet}/{bMo} con)");
                }
            }

            double tyLeSong = tongMoDan > 0 ? Math.Round(100d * (tongTon + tongXuat) / tongMoDan, 1) : 0;
            sb.AppendLine($"- Tổng tồn đàn heo hiện tại: {tongTon:N0} con | Đã mở đàn: {tongMoDan:N0} con");
            sb.AppendLine($"- Tỉ lệ sống toàn trại: {tyLeSong:0.0}% (Heo chết: {tongChet:N0} con | Đã xuất bán: {tongXuat:N0} con)");
            sb.AppendLine($"- Tổng lượng cám tiêu thụ: {totalCamKg:N1} kg");

            if (alerts.Any())
            {
                sb.AppendLine("- CÁC VẤN ĐỀ CẦN LƯU Ý:");
                foreach (var a in alerts) sb.AppendLine($"  * {a}");
            }
            return sb.ToString();
        }

        return null;
    }

    private static (int MoDan, int Chet, int Xuat, int Ton, decimal KgXuat) AggregateStockEntries(
        IEnumerable<Models.Entities.SoPhatSinh> entries)
    {
        int moDan = 0, chet = 0, xuat = 0, ton = 0;
        decimal kgXuat = 0m;

        foreach (var s in entries)
        {
            if (s.ChiTietNguon != null)
            {
                int c = s.ChiTietNguon.SoCon ?? 0;
                decimal kg = s.ChiTietNguon.SoKg ?? 0m;
                if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan) { moDan += c; ton += c; }
                else if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet) { chet += c; ton -= c; }
                else if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan) { xuat += c; ton -= c; kgXuat += kg; }
            }
            else if (s.DaoButToan?.ChiTietNguon != null)
            {
                int c = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                decimal kg = s.DaoButToan.ChiTietNguon.SoKg ?? 0m;
                if (s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan) { moDan -= c; ton -= c; }
                else if (s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet) { chet -= c; ton += c; }
                else if (s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan) { xuat -= c; ton += c; kgXuat -= kg; }
            }
        }

        return (moDan, chet, xuat, ton, kgXuat);
    }
}
