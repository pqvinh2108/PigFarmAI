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
    ILivestockMetricService metricService,
    ApplicationDbContext context,
    AdminTelemetryService telemetry) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var permitted = await authService.GetPermittedLoIdsAsync(User);
        var batches = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => permitted.Contains(l.LoId) && l.DangHoatDong)
            .OrderBy(l => l.MaLo)
            .ToListAsync();

        ViewBag.Batches = batches.Select(l => new { l.LoId, l.MaLo, TenChuong = l.TenCacChuong }).ToList();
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
        if (question == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(question.Message) || question.Message.Length > 2000)
            return BadRequest(new { error = "Vui lòng nhập câu hỏi từ 1 đến 2000 ký tự." });

        var scope = string.IsNullOrWhiteSpace(question.Scope) ? "CHUNG" : question.Scope.Trim().ToUpperInvariant();
        if (scope is not ("CHUNG" or "MOT_LO" or "TOAN_TRAI"))
            return BadRequest(new { error = "Phạm vi phân tích không hợp lệ." });
        if (scope == "MOT_LO")
        {
            if (question.LoId is null or <= 0)
                return BadRequest(new { error = "Vui lòng chọn một lô để phân tích." });
            if (!await authService.CanAccessLoAsync(User, question.LoId.Value))
                return StatusCode(403, new { error = "Bạn không có quyền xem dữ liệu lô này." });
            if (!await context.LoNuois.AnyAsync(l => l.LoId == question.LoId.Value, cancellationToken))
                return NotFound(new { error = "Không tìm thấy lô nuôi." });
        }
        question.Scope = scope;
        var history = question.History ?? [];
        if (history.Count > 6 || history.Any(t => t == null || (t.Role != "user" && t.Role != "assistant") ||
            string.IsNullOrWhiteSpace(t.Content) || t.Content.Length > 6000) || history.Sum(t => t.Content.Length) > 12000)
            return BadRequest(new { error = "Lịch sử trò chuyện quá dài hoặc không hợp lệ. Hãy bắt đầu cuộc trò chuyện mới." });

        // Xây dựng ngữ cảnh dữ liệu thực tế từ Database theo phân quyền (Mục 21)
        string? systemContext = await BuildSystemContextAsync(User, question.Scope, question.LoId, cancellationToken);

        var result = await chat.AskAsync(question.Message.Trim(), history, cancellationToken, systemContext);
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
            await telemetry.RecordAiAsync(userId, result);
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
                throw new InvalidOperationException("Phạm vi lô đã được kiểm tra trước khi tạo ngữ cảnh.");
            }

            var batch = await context.LoNuois.AsNoTracking()
                .Include(l => l.Chuongs)
                .FirstOrDefaultAsync(l => l.LoId == loId.Value, ct);
            if (batch == null) return null;

            var entries = await context.SoPhatSinhs.AsNoTracking()
                .Include(s => s.ChiTietNguon)
                .Include(s => s.DaoButToan).ThenInclude(d => d!.ChiTietNguon)
                .Where(s => s.PhieuCanCu != null && s.PhieuCanCu.LoId == batch.LoId)
                .ToListAsync(ct);

            var (moDan, chet, xuat, ton, kgXuat) = AggregateStockEntries(entries);

            var feed = await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                    c.PhieuNghiepVu != null && c.PhieuNghiepVu.LoId == batch.LoId &&
                    c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .Select(c => new { c.PhatSinhLuc, Kg = c.SoKg ?? 0m }).ToListAsync(ct);
            var totalCamKg = feed.Sum(f => f.Kg);

            var moLoTicket = await context.PhieuNghiepVus.AsNoTracking()
                .Include(p => p.ChiTietGhiNhans)
                .Where(p => p.LoId == batch.LoId && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc && p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan))
                .OrderBy(p => p.TaoLuc)
                .FirstOrDefaultAsync(ct);

            decimal? tongKgGiong = moLoTicket?.ChiTietGhiNhans.Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoKg);
            decimal? trongLuongGiongBinhQuan = (tongKgGiong.HasValue && moDan > 0) ? Math.Round(tongKgGiong.Value / moDan, 1) : null;
            DateTime? duKienXuat = moLoTicket?.DuKienLuc;

            var samples = await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau
                         && c.PhieuNghiepVu != null
                         && c.PhieuNghiepVu.LoId == batch.LoId
                         && c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
                .OrderByDescending(c => c.PhatSinhLuc).ThenByDescending(c => c.ChiTietId).ToListAsync(ct);
            var canMauGanNhat = samples.FirstOrDefault();

            decimal? kgCanMau = (canMauGanNhat != null && canMauGanNhat.SoKg.HasValue && canMauGanNhat.SoCon > 0)
                ? Math.Round(canMauGanNhat.SoKg.Value / canMauGanNhat.SoCon.Value, 1) : null;

            var openingAt = moLoTicket?.ChiTietGhiNhans
                .Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
                .Select(d => (DateTime?)d.PhatSinhLuc).Min();
            int soNgayNuoi = openingAt.HasValue ? metricService.CalculateAgeInDays(openingAt.Value, DateTime.Today) : 0;
            var measuredDays = openingAt.HasValue && canMauGanNhat != null
                ? metricService.CalculateAgeInDays(openingAt.Value, canMauGanNhat.PhatSinhLuc) : 0;
            decimal? adg = (kgCanMau.HasValue && trongLuongGiongBinhQuan.HasValue && measuredDays > 0)
                ? metricService.CalculateAdgGramPerDay(kgCanMau.Value, trongLuongGiongBinhQuan.Value, measuredDays)
                : null;

            var fcr = FcrPeriod.Calculate(batch.DangHoatDong, entries, feed.Select(f => (f.PhatSinhLuc, f.Kg)),
                samples.FirstOrDefault(c => c.SoCon > 0 && c.SoKg > 0));
            decimal tyLeHaoHut = (decimal)metricService.CalculateMortalityRatePercent(moDan, chet);

            var sb = new StringBuilder();
            sb.AppendLine($"[HỒ SƠ THỰC TẾ LÔ {batch.MaLo}] (Người hỏi: {role})");
            sb.AppendLine($"- Chuồng: {batch.MaCacChuong} - {batch.TenCacChuong} (Sức chứa: {batch.TongSucChua} con)");
            sb.AppendLine($"- Trạng thái: {(batch.DangHoatDong ? "Đang nuôi" : "Đã kết thúc")} | Số ngày từ lúc mở đàn: {soNgayNuoi} ngày");
            sb.AppendLine($"- Mở đàn: {moDan} con (Khối lượng giống BQ: {trongLuongGiongBinhQuan?.ToString("0.0") ?? "20.0"} kg/con, Nguồn: {moLoTicket?.BenNhan ?? "Chưa rõ"})");
            sb.AppendLine($"- Tồn đàn hiện tại: {ton} con | Đã xuất bán: {xuat} con | Heo chết: {chet} con (Hao hụt: {tyLeHaoHut}%)");
            sb.AppendLine($"- Cám tiêu thụ lũy kế: {totalCamKg:N1} kg");
            sb.AppendLine($"- Cân mẫu gần nhất: {(kgCanMau.HasValue ? $"{kgCanMau:0.0} kg/con (Ngày {canMauGanNhat?.PhatSinhLuc:dd/MM/yyyy})" : "Chưa có đợt cân mẫu")}");
            sb.AppendLine($"- Tốc độ tăng trọng bình quân ngày (ADG): {(adg.HasValue ? $"+{adg:0} g/ngày" : "Đang theo dõi")}");
            sb.AppendLine("- Cơ sở trọng lượng: " + (kgCanMau.HasValue ? "Cân mẫu ghi nhận gần nhất; không phải phép cân toàn đàn hôm nay." : "Ước tính theo tốc độ tăng trọng mặc định; chưa có số cân mẫu thực tế."));
            if (!trongLuongGiongBinhQuan.HasValue) sb.AppendLine("- Khối lượng giống thiếu dữ liệu; 20 kg/con chỉ là giá trị tham khảo.");
            sb.AppendLine(fcr == null ? "- FCR: Chưa đủ dữ liệu" :
                $"- FCR {(fcr.IsFinal ? "cuối lứa" : "đến mốc cân")} {fcr.Through:dd/MM/yyyy HH:mm}: {fcr.Value:0.00} kg cám/kg tăng trọng");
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
                .Include(l => l.Chuongs)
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
            sb.AppendLine($"[BÁO CÁO CÁC LÔ TRONG PHẠM VI ĐƯỢC PHÉP XEM] (Người hỏi: {role})");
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
