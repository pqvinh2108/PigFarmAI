using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;
using PigFarmAI.Web.Services.AiAssistant;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy + "," + AppRoles.NhanVien)]
public class TroLyAIController(
    IOpenAiChatService chat,
    ILivestockAuthorizationService authService,
    IAiScopeResolver scopeResolver,
    IAiFarmDataService farmData,
    ApplicationDbContext context,
    AdminTelemetryService telemetry,
    AiRuntimeSettings? runtime = null) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (await authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");

        var resolved = await scopeResolver.ResolveAsync(User, PhamViAIConstants.Chung, null, ct);
        if (resolved.Scope == null) return View("AccessDeniedLivestock");

        var role = resolved.Scope.Role;
        var permitted = await authService.GetPermittedLoIdsAsync(User);
        var batches = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => permitted.Contains(l.LoId))
            .OrderByDescending(l => l.DangHoatDong)
            .ThenBy(l => l.MaLo)
            .ToListAsync(ct);

        var scopes = AiScopeCatalog.ForRole(role);
        var defaultScope = AiScopeCatalog.DefaultScope(role);
        ViewBag.Batches = batches.Select(l => new
        {
            l.LoId,
            l.MaLo,
            TenChuong = l.TenCacChuong,
            l.DangHoatDong
        }).ToList();
        var enabled = runtime == null || (await runtime.GetAsync(ct)).Enabled;
        ViewBag.AiEnabled = enabled;
        ViewBag.IsConfigured = enabled && chat.IsConfigured;
        ViewBag.IsChuTrai = role == AiRole.ChuTrai;
        ViewBag.IsQuanLy = role == AiRole.QuanLy;
        ViewBag.IsNhanVien = role == AiRole.NhanVien;
        ViewBag.RoleTitle = AiScopeCatalog.RoleTitle(role);
        ViewBag.Scopes = scopes;
        ViewBag.DefaultScope = defaultScope;
        ViewBag.SuggestionsByScope = scopes.ToDictionary(
            s => s.Code,
            s => AiScopeCatalog.Suggestions(role, s.Code));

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

        var resolved = await scopeResolver.ResolveAsync(User, question.Scope, question.LoId, cancellationToken);
        if (resolved.Scope == null) return ToFailureResult(resolved);
        var scope = resolved.Scope;

        if (runtime != null && !(await runtime.GetAsync(cancellationToken)).Enabled)
            return StatusCode(503, new { error = "Trợ lý AI đang tạm tắt." });

        var recentRows = await ScopedHistory(scope)
            .Include(h => h.CacNguon)
            .OrderByDescending(h => h.Id)
            .Take(6)
            .ToListAsync(cancellationToken);

        var validRecent = new List<LichSuHoiDapAI>();
        foreach (var row in recentRows)
        {
            if (await farmData.CanViewHistoryEntryAsync(scope, row, cancellationToken))
                validRecent.Add(row);
            if (validRecent.Count == 3) break;
        }

        var history = validRecent.AsEnumerable().Reverse().SelectMany(h => new[]
        {
            new AiTurn("user", h.CauHoi),
            new AiTurn("assistant", h.TraLoi[..Math.Min(h.TraLoi.Length, 2000)])
        }).ToList();

        var message = question.Message.Trim();
        var bundle = await farmData.BuildContextAsync(scope, message, cancellationToken);
        var systemContext = bundle.SystemContext;
        var sources = bundle.Sources;

        if (systemContext != null && sources.Count > 0)
        {
            systemContext += "\nNguồn kiểm chứng do hệ thống đính kèm sau câu trả lời. Không tự tạo mã phiếu hoặc đường dẫn.";
            if (sources.Any(s => s.LoaiNguon == LoaiNguonAIConstants.Phieu &&
                                 s.TrangThaiNhatKyKhiTraLoi is not null and not "Đã chốt" and not "Không áp dụng"))
                systemContext += "\nMột số ngày trong nguồn chưa chốt nhật ký hoặc chưa có nhật ký. Nhắc người dùng số liệu có thể thay đổi.";
        }

        AiResult result;
        if (!string.IsNullOrWhiteSpace(bundle.DirectAnswer))
        {
            result = new AiResult(bundle.DirectAnswer, null);
        }
        else if (scope.ReadsFarmData && sources.Count == 0)
        {
            result = new AiResult("Chưa có nguồn số liệu chính thức trong phạm vi đã chọn.", null);
        }
        else
        {
            result = await chat.AskAsync(message, history, cancellationToken, systemContext);
            await telemetry.RecordAiAsync(scope.UserId, result);
        }

        if (result.StatusCode != 200 || string.IsNullOrWhiteSpace(result.Answer))
            return StatusCode(result.StatusCode, new { answer = result.Answer, error = result.Error });

        // Nếu AI từ chối câu hỏi ngoài phạm vi, gỡ thẻ nội bộ và không đính kèm nguồn số liệu trang trại.
        var answerText = result.Answer;
        const string offTopicMarker = "[NGOAI_PHAM_VI]";
        if (answerText.TrimStart().StartsWith(offTopicMarker, StringComparison.OrdinalIgnoreCase))
        {
            var idx = answerText.IndexOf(offTopicMarker, StringComparison.OrdinalIgnoreCase);
            answerText = answerText[(idx + offTopicMarker.Length)..].Trim();
            sources = [];
        }

        // Kiểm tra lại phạm vi trước khi lưu và trả kết quả để chống rò rỉ nếu quyền thay đổi trong lúc chờ AI.
        var recheck = await scopeResolver.ResolveAsync(User, question.Scope, question.LoId, cancellationToken);
        if (recheck.Scope == null) return ToFailureResult(recheck);
        if (recheck.Scope.AccessKey != scope.AccessKey)
            return StatusCode(403, new { error = "Phạm vi dữ liệu đã thay đổi. Vui lòng gửi lại câu hỏi." });

        var entry = new LichSuHoiDapAI
        {
            NguoiDungId = scope.UserId,
            PhamVi = scope.Mode,
            LoId = scope.LoId,
            KhoaQuyen = scope.AccessKey,
            CauHoi = message,
            TraLoi = answerText,
            CacNguon = sources,
            TaoLuc = DateTimeOffset.UtcNow
        };
        context.LichSuHoiDapAIs.Add(entry);
        await context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            answer = answerText,
            sources = sources.Select(ToSource),
            at = entry.TaoLuc,
            scope = scope.Mode
        });
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> History(string? scope, long? loId, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var resolved = await scopeResolver.ResolveAsync(User, scope, loId, ct);
        if (resolved.Scope == null) return ToFailureResult(resolved);
        var access = resolved.Scope;

        var rows = await ScopedHistory(access)
            .OrderByDescending(h => h.Id)
            .Take(30)
            .Include(h => h.CacNguon)
            .ToListAsync(ct);

        var permitted = new List<LichSuHoiDapAI>();
        foreach (var row in rows)
        {
            if (await farmData.CanViewHistoryEntryAsync(access, row, ct))
                permitted.Add(row);
        }

        return Ok(new
        {
            items = permitted.AsEnumerable().Reverse().Select(h => new
            {
                question = h.CauHoi,
                answer = h.TraLoi,
                at = h.TaoLuc,
                sources = h.CacNguon.OrderBy(s => s.ThuTu).Select(ToSource)
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearHistory(string? scope, long? loId, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var resolved = await scopeResolver.ResolveAsync(User, scope, loId, ct);
        if (resolved.Scope == null) return ToFailureResult(resolved);
        var access = resolved.Scope;

        await context.LichSuHoiDapAIs
            .Where(h => h.NguoiDungId == access.UserId &&
                        h.PhamVi == access.Mode &&
                        h.LoId == access.LoId)
            .ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private IQueryable<LichSuHoiDapAI> ScopedHistory(AiScope access) =>
        context.LichSuHoiDapAIs.AsNoTracking().Where(h =>
            h.NguoiDungId == access.UserId &&
            h.PhamVi == access.Mode &&
            h.LoId == access.LoId &&
            h.KhoaQuyen == access.AccessKey);

    private IActionResult ToFailureResult(AiScopeResolution resolved) => resolved.Failure switch
    {
        AiScopeFailure.Unauthenticated => Challenge(),
        AiScopeFailure.Forbidden => Forbid(),
        AiScopeFailure.BadRequest => BadRequest(new { error = resolved.Error }),
        AiScopeFailure.Denied => StatusCode(403, new { error = resolved.Error }),
        AiScopeFailure.NotFound => NotFound(new { error = resolved.Error }),
        _ => StatusCode(403, new { error = "Không có quyền truy cập Trợ lý AI." })
    };

    private sealed record AiSource(
        string LoaiNguon,
        long? LoId,
        string? MaLo,
        DateTime Ngay,
        string Nguon,
        long? PhieuId,
        string? MaPhieu,
        string? MaThamChieu,
        string? PhamVi,
        string TrangThaiPhieu,
        string? NhatKy);

    private static AiSource ToSource(NguonHoiDapAI source) => new(
        source.LoaiNguon,
        source.LoId,
        source.MaLoKhiTraLoi,
        source.Ngay,
        source.Nguon,
        source.PhieuId,
        source.MaPhieuKhiTraLoi,
        source.MaThamChieu,
        source.PhamViKhiTraLoi,
        source.TrangThaiPhieuKhiTraLoi,
        source.TrangThaiNhatKyKhiTraLoi);
}
