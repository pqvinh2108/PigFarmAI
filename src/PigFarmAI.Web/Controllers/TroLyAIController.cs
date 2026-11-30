using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy + "," + AppRoles.NhanVien)]
public class TroLyAIController(
    IOpenAiChatService chat,
    ILivestockAuthorizationService authService,
    ILivestockMetricService metricService,
    ApplicationDbContext context,
    AdminTelemetryService telemetry,
    AiRuntimeSettings? runtime = null) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var permitted = await authService.GetPermittedLoIdsAsync(User);
        var batches = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => permitted.Contains(l.LoId))
            .OrderBy(l => l.MaLo)
            .ToListAsync();

        ViewBag.Batches = batches.Select(l => new { l.LoId, l.MaLo, TenChuong = l.TenCacChuong }).ToList();
        var enabled = runtime == null || (await runtime.GetAsync(HttpContext.RequestAborted)).Enabled;
        ViewBag.AiEnabled = enabled;
        ViewBag.IsConfigured = enabled && chat.IsConfigured;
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
        if (question == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(question.Message) || question.Message.Length > 2000)
            return BadRequest(new { error = "Vui lòng nhập câu hỏi từ 1 đến 2000 ký tự." });

        var (scope, error) = await ResolveScopeAsync(question.Scope, question.LoId, cancellationToken);
        if (scope == null) return error!;
        if (runtime != null && !(await runtime.GetAsync(cancellationToken)).Enabled)
            return StatusCode(503, new { error = "Trợ lý AI đang tạm tắt." });

        var recent = await ScopedHistory(scope).OrderByDescending(h => h.Id).Take(3)
            .Select(h => new { h.CauHoi, h.TraLoi }).ToListAsync(cancellationToken);
        var history = recent.AsEnumerable().Reverse().SelectMany(h => new[]
        {
            new AiTurn("user", h.CauHoi),
            new AiTurn("assistant", h.TraLoi[..Math.Min(h.TraLoi.Length, 2000)])
        }).ToList();

        string? systemContext = null;
        List<NguonHoiDapAI> sources = [];
        if (scope.Mode != "CHUNG")
        {
            await using var snapshot = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            systemContext = await BuildSystemContextAsync(User, scope, cancellationToken);
            sources = await BuildSourcesAsync(scope, cancellationToken);
            await snapshot.CommitAsync(cancellationToken);
        }
        if (systemContext != null && sources.Count > 0)
        {
            systemContext += "\nNguồn kiểm chứng do hệ thống đính kèm sau câu trả lời. Không tự tạo mã phiếu hoặc đường dẫn.";
            if (sources.Any(s => s.TrangThaiNhatKyKhiTraLoi != "Đã chốt"))
                systemContext += "\nMột số ngày trong nguồn chưa chốt nhật ký hoặc chưa có nhật ký. Nhắc người dùng số liệu có thể thay đổi.";
        }

        var message = question.Message.Trim();
        AiResult result;
        if (scope.Mode != "CHUNG" && sources.Count == 0)
            result = new AiResult("Chưa có nguồn số liệu chính thức trong phạm vi đã chọn.", null);
        else
        {
            result = await chat.AskAsync(message, history, cancellationToken, systemContext);
            await telemetry.RecordAiAsync(scope.UserId, result);
        }
        if (result.StatusCode != 200 || string.IsNullOrWhiteSpace(result.Answer))
            return StatusCode(result.StatusCode, new { answer = result.Answer, error = result.Error });

        var (currentScope, scopeError) = await ResolveScopeAsync(question.Scope, question.LoId, cancellationToken);
        if (currentScope == null) return scopeError!;
        if (currentScope.AccessKey != scope.AccessKey)
            return StatusCode(403, new { error = "Phạm vi dữ liệu đã thay đổi. Vui lòng gửi lại câu hỏi." });

        var entry = new LichSuHoiDapAI
        {
            NguoiDungId = scope.UserId, PhamVi = scope.Mode, LoId = scope.LoId, KhoaQuyen = scope.AccessKey,
            CauHoi = message, TraLoi = result.Answer, CacNguon = sources, TaoLuc = DateTimeOffset.UtcNow
        };
        context.LichSuHoiDapAIs.Add(entry);
        await context.SaveChangesAsync(cancellationToken);
        return Ok(new { answer = result.Answer, sources = sources.Select(ToSource), at = entry.TaoLuc });
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> History(string? scope, long? loId, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var (access, error) = await ResolveScopeAsync(scope, loId, ct);
        if (access == null) return error!;
        var rows = await ScopedHistory(access).OrderByDescending(h => h.Id).Take(30)
            .Include(h => h.CacNguon).ToListAsync(ct);
        return Ok(new { items = rows.AsEnumerable().Reverse().Select(h => new
        {
            question = h.CauHoi, answer = h.TraLoi, at = h.TaoLuc,
            sources = h.CacNguon.OrderBy(s => s.ThuTu).Select(ToSource)
        }).ToList() });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearHistory(string? scope, long? loId, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var (access, error) = await ResolveScopeAsync(scope, loId, ct);
        if (access == null) return error!;
        await context.LichSuHoiDapAIs.Where(h => h.NguoiDungId == access.UserId &&
            h.PhamVi == access.Mode && h.LoId == access.LoId).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private IQueryable<LichSuHoiDapAI> ScopedHistory(AiScope access) =>
        context.LichSuHoiDapAIs.AsNoTracking().Where(h => h.NguoiDungId == access.UserId &&
            h.PhamVi == access.Mode && h.LoId == access.LoId && h.KhoaQuyen == access.AccessKey);

    private sealed record AiScope(string UserId, string Mode, long? LoId, string AccessKey, List<long> LoIds);
    private sealed record AiSource(long LoId, string MaLo, DateTime Ngay, string Nguon, long? PhieuId,
        string? MaPhieu, string TrangThaiPhieu, string NhatKy);

    private static AiSource ToSource(NguonHoiDapAI source) =>
        new(source.LoId, source.MaLoKhiTraLoi, source.Ngay, source.Nguon, source.PhieuId,
            source.MaPhieuKhiTraLoi, source.TrangThaiPhieuKhiTraLoi, source.TrangThaiNhatKyKhiTraLoi);

    private async Task<(AiScope? Access, IActionResult? Error)> ResolveScopeAsync(string? mode, long? loId, CancellationToken ct)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is not { } userId) return (null, Challenge());
        if (await authService.IsAdminRestrictedAsync(User)) return (null, Forbid());
        var scope = string.IsNullOrWhiteSpace(mode) ? "CHUNG" : mode.Trim().ToUpperInvariant();
        if (scope is not ("CHUNG" or "MOT_LO" or "TOAN_TRAI"))
            return (null, BadRequest(new { error = "Phạm vi phân tích không hợp lệ." }));
        List<long> loIds = [];
        if (scope == "MOT_LO")
        {
            if (loId is null or <= 0)
                return (null, BadRequest(new { error = "Vui lòng chọn một lô để phân tích." }));
            if (!await authService.CanAccessLoAsync(User, loId.Value))
                return (null, StatusCode(403, new { error = "Bạn không có quyền xem dữ liệu lô này." }));
            if (!await context.LoNuois.AnyAsync(l => l.LoId == loId.Value, ct))
                return (null, NotFound(new { error = "Không tìm thấy lô nuôi." }));
            loIds.Add(loId.Value);
        }
        else if (scope == "TOAN_TRAI")
        {
            var permitted = await authService.GetPermittedLoIdsAsync(User);
            loIds = await context.LoNuois.Where(l => permitted.Contains(l.LoId) && l.DangHoatDong)
                .Select(l => l.LoId).OrderBy(id => id).ToListAsync(ct);
        }
        var roles = string.Join(",", AppRoles.AllRoles.Where(User.IsInRole));
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{roles}:{string.Join(",", loIds)}")));
        return (new AiScope(userId, scope, scope == "MOT_LO" ? loId : null, key, loIds), null);
    }

    private async Task<List<NguonHoiDapAI>> BuildSourcesAsync(AiScope scope, CancellationToken ct)
    {
        List<NguonHoiDapAI> sources = [];
        if (scope.LoIds.Count == 0) return sources;
        var canReadRestrictedTickets = User.IsInRole(AppRoles.ChuTrai) || User.IsInRole(AppRoles.QuanLy);
        var details = context.ChiTietGhiNhans.AsNoTracking()
            .Where(d => d.PhieuNghiepVu != null && scope.LoIds.Contains(d.PhieuNghiepVu.LoId)
                && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc);

        foreach (var (kind, label, fromLedger) in new[]
        {
            (LoaiGhiNhanConstants.MoDan, "Mở đàn", true),
            (LoaiGhiNhanConstants.Chet, "Hao hụt", true),
            (LoaiGhiNhanConstants.XuatDan, "Xuất đàn", true),
            (LoaiGhiNhanConstants.Cam, "Cấp cám", false),
            (LoaiGhiNhanConstants.CanMau, "Cân mẫu", false)
        })
        {
            // The farm summary uses aggregate feed and stock, while the single-batch context also uses weighing.
            if (scope.Mode == "TOAN_TRAI" && kind == LoaiGhiNhanConstants.CanMau) continue;
            var matching = details.Where(d => d.LoaiGhiNhan == kind);
            if (fromLedger)
                matching = matching.Where(d => d.SoPhatSinh != null && !context.SoPhatSinhs.OfType<ButToanDao>()
                    .Any(s => s.ButToanGocId == d.SoPhatSinh.ButToanId));
            var selected = await matching.OrderByDescending(d => d.PhatSinhLuc).ThenByDescending(d => d.ChiTietId)
                .Take(2).Select(d => new
                {
                    d.PhieuId, d.PhatSinhLuc, d.PhieuNghiepVu!.LoId, d.PhieuNghiepVu.LoNuoi!.MaLo,
                    d.PhieuNghiepVu.MaPhieu, d.PhieuNghiepVu.LoaiPhieu,
                    Closed = context.NhatKyNgays.Where(n => n.LoId == d.PhieuNghiepVu.LoId && n.Ngay == d.PhatSinhLuc.Date)
                        .Select(n => (bool?)n.ChotLuc.HasValue).FirstOrDefault()
                }).ToListAsync(ct);
            foreach (var row in selected)
            {
                var canReadTicket = canReadRestrictedTickets || row.LoaiPhieu is LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau;
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoId = row.LoId, MaLoKhiTraLoi = row.MaLo, Ngay = row.PhatSinhLuc.Date,
                    Nguon = label, PhieuId = canReadTicket ? row.PhieuId : null,
                    MaPhieuKhiTraLoi = canReadTicket ? row.MaPhieu : null, TrangThaiPhieuKhiTraLoi = "Chính thức",
                    TrangThaiNhatKyKhiTraLoi = row.Closed == true ? "Đã chốt" : row.Closed == false ? "Chưa chốt" : "Chưa có nhật ký"
                });
            }
        }
        return sources;
    }

    private async Task<string?> BuildSystemContextAsync(ClaimsPrincipal user, AiScope scope, CancellationToken ct)
    {
        var normalizedScope = scope.Mode;
        if (normalizedScope == "CHUNG") return null;

        var permitted = scope.LoIds;
        var loId = scope.LoId;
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
                .Include(s => (s as ButToanGoc)!.ChiTiet)
                .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet)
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
            sb.AppendLine($"- Mở đàn: {moDan} con | Khối lượng giống BQ: {(trongLuongGiongBinhQuan is { } weight ? $"{weight:0.0} kg/con" : "Chưa có dữ liệu")}");
            sb.AppendLine($"- Tồn đàn hiện tại: {ton} con | Đã xuất bán: {xuat} con | Heo chết: {chet} con (Hao hụt: {tyLeHaoHut}%)");
            sb.AppendLine($"- Cám tiêu thụ lũy kế: {totalCamKg:N1} kg");
            sb.AppendLine($"- Cân mẫu gần nhất: {(kgCanMau.HasValue ? $"{kgCanMau:0.0} kg/con (Ngày {canMauGanNhat?.PhatSinhLuc:dd/MM/yyyy})" : "Chưa có đợt cân mẫu")}");
            sb.AppendLine($"- Tốc độ tăng trọng bình quân ngày (ADG): {(adg.HasValue ? $"+{adg:0} g/ngày" : "Đang theo dõi")}");
            sb.AppendLine("- Cơ sở trọng lượng: " + (kgCanMau.HasValue ? "Cân mẫu ghi nhận gần nhất; không phải phép cân toàn đàn hôm nay." : "Ước tính theo tốc độ tăng trọng mặc định; chưa có số cân mẫu thực tế."));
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
                .Include(s => s.PhieuCanCu)
                .Include(s => (s as ButToanGoc)!.ChiTiet)
                .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet)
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
