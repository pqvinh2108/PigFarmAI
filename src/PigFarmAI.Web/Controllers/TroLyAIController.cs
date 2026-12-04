using System.Text;
using System.Text.Json;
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
    public async Task<IActionResult> Index(
        string? scope = null,
        long? loId = null,
        string? prompt = null,
        bool autoSend = false,
        CancellationToken ct = default)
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

        var initialScope = defaultScope;
        long? initialLoId = null;
        if (!string.IsNullOrWhiteSpace(scope))
        {
            var requested = AiScopeCatalog.Find(scope.Trim());
            if (requested != null && scopes.Any(s => s.Code == requested.Code))
            {
                if (requested.RequiresLot)
                {
                    if (loId.HasValue && permitted.Contains(loId.Value))
                    {
                        initialScope = requested;
                        initialLoId = loId.Value;
                    }
                }
                else
                {
                    initialScope = requested;
                }
            }
        }
        else if (loId.HasValue && permitted.Contains(loId.Value))
        {
            initialScope = AiScopeCatalog.MotLo;
            initialLoId = loId.Value;
        }

        var cleanPrompt = string.IsNullOrWhiteSpace(prompt) ? "" : prompt.Trim();
        if (cleanPrompt.Length > 400) cleanPrompt = cleanPrompt[..400];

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
        ViewBag.InitialScope = initialScope;
        ViewBag.InitialLoId = initialLoId;
        ViewBag.InitialPrompt = cleanPrompt;
        ViewBag.AutoSend = autoSend && !string.IsNullOrEmpty(cleanPrompt);
        ViewBag.QuickBriefingPrompt = AiScopeCatalog.QuickBriefingPrompt(role);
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("ai-chat")]
    [RequestSizeLimit(24576)]
    public async Task<IActionResult> AskStream([FromBody] AiQuestion? question, CancellationToken cancellationToken)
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

        Response.StatusCode = 200;
        Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        async Task WriteEventAsync(string eventName, object payload)
        {
            var data = JsonSerializer.Serialize(payload, jsonOpts);
            await Response.WriteAsync($"event: {eventName}\ndata: {data}\n\n", Encoding.UTF8, cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }

        const string offTopicMarker = "[NGOAI_PHAM_VI]";
        AiResult result;
        if (!string.IsNullOrWhiteSpace(bundle.DirectAnswer))
        {
            result = new AiResult(bundle.DirectAnswer, null);
            await WriteEventAsync("delta", new { text = bundle.DirectAnswer });
        }
        else if (scope.ReadsFarmData && sources.Count == 0)
        {
            const string emptyMsg = "Chưa có nguồn số liệu chính thức trong phạm vi đã chọn.";
            result = new AiResult(emptyMsg, null);
            await WriteEventAsync("delta", new { text = emptyMsg });
        }
        else
        {
            // Đệm 16 ký tự đầu để ẩn hoàn toàn thẻ nội bộ [NGOAI_PHAM_VI] nếu AI từ chối ngoài phạm vi.
            var prefixBuffer = new StringBuilder();
            var prefixDecided = false;

            result = await chat.AskStreamAsync(message, history, async delta =>
            {
                if (!prefixDecided)
                {
                    prefixBuffer.Append(delta);
                    var current = prefixBuffer.ToString();
                    var trimmed = current.TrimStart();
                    if (trimmed.Length < offTopicMarker.Length &&
                        offTopicMarker.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
                        return;

                    prefixDecided = true;
                    if (trimmed.StartsWith(offTopicMarker, StringComparison.OrdinalIgnoreCase))
                    {
                        var idx = current.IndexOf(offTopicMarker, StringComparison.OrdinalIgnoreCase);
                        var rest = current[(idx + offTopicMarker.Length)..].TrimStart();
                        if (rest.Length > 0) await WriteEventAsync("delta", new { text = rest });
                    }
                    else if (current.Length > 0)
                    {
                        await WriteEventAsync("delta", new { text = current });
                    }
                }
                else
                {
                    await WriteEventAsync("delta", new { text = delta });
                }
            }, cancellationToken, systemContext);

            if (!prefixDecided && prefixBuffer.Length > 0 && result.StatusCode == 200)
            {
                var leftover = prefixBuffer.ToString();
                if (!leftover.TrimStart().StartsWith(offTopicMarker, StringComparison.OrdinalIgnoreCase))
                    await WriteEventAsync("delta", new { text = leftover });
            }

            await telemetry.RecordAiAsync(scope.UserId, result);
        }

        if (result.StatusCode != 200 || string.IsNullOrWhiteSpace(result.Answer))
        {
            await WriteEventAsync("error", new { error = result.Error ?? "AI chưa trả lời được. Vui lòng thử lại." });
            return new EmptyResult();
        }

        var answerText = result.Answer;
        if (answerText.TrimStart().StartsWith(offTopicMarker, StringComparison.OrdinalIgnoreCase))
        {
            var idx = answerText.IndexOf(offTopicMarker, StringComparison.OrdinalIgnoreCase);
            answerText = answerText[(idx + offTopicMarker.Length)..].Trim();
            sources = [];
        }

        var recheck = await scopeResolver.ResolveAsync(User, question.Scope, question.LoId, cancellationToken);
        if (recheck.Scope == null || recheck.Scope.AccessKey != scope.AccessKey)
        {
            await WriteEventAsync("error", new { error = "Phạm vi dữ liệu đã thay đổi. Vui lòng gửi lại câu hỏi." });
            return new EmptyResult();
        }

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

        await WriteEventAsync("done", new
        {
            answer = answerText,
            sources = sources.Select(ToSource),
            at = entry.TaoLuc,
            scope = scope.Mode
        });
        return new EmptyResult();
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
    [EnableRateLimiting("ai-chat")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> ExtractTicketFromImage(
        [FromForm] IFormFile? image,
        [FromForm] string? ticketType,
        CancellationToken cancellationToken)
    {
        var resolved = await scopeResolver.ResolveAsync(User, PhamViAIConstants.Chung, null, cancellationToken);
        if (resolved.Scope == null) return ToFailureResult(resolved);
        var scope = resolved.Scope;

        var normalizedType = (ticketType ?? "").Trim().ToUpperInvariant();
        if (normalizedType is not (LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.XuatBan))
            return BadRequest(new { error = "Loại phiếu không hỗ trợ đọc ảnh." });
        if (normalizedType == LoaiPhieuConstants.XuatBan && scope.Role == AiRole.NhanVien)
            return StatusCode(403, new { error = "Bạn không có quyền lập phiếu xuất bán." });

        if (runtime != null && !(await runtime.GetAsync(cancellationToken)).Enabled)
            return StatusCode(503, new { error = "Trợ lý AI đang tạm tắt." });
        if (!chat.IsConfigured)
            return StatusCode(503, new { error = "Chưa cấu hình OpenAI API key trên máy chủ." });

        if (image == null || image.Length == 0)
            return BadRequest(new { error = "Vui lòng chọn ảnh phiếu cân hoặc phiếu cấp cám." });
        if (image.Length > 5 * 1024 * 1024)
            return BadRequest(new { error = "Ảnh vượt quá giới hạn 5 MB." });

        byte[] bytes;
        await using (var ms = new MemoryStream())
        {
            await image.CopyToAsync(ms, cancellationToken);
            bytes = ms.ToArray();
        }

        var mimeType = DetectSafeImageMime(bytes);
        if (mimeType == null)
            return BadRequest(new { error = "Chỉ chấp nhận tệp ảnh JPG, PNG hoặc WEBP hợp lệ." });

        var prompt = normalizedType == LoaiPhieuConstants.XuatBan
            ? "Đọc ảnh phiếu cân xuất bán heo và trả về JSON đúng định dạng: " +
              "{\"soLuongXuat\": number|null, \"tongKhoiLuongKg\": number|null, \"thuongLai\": string|null, \"soChungTu\": string|null, \"ghiChu\": string|null}. " +
              "Không tự bịa số liệu."
            : "Đọc ảnh phiếu cấp cám / ghi nhận chăm sóc hằng ngày và trả về JSON đúng định dạng: " +
              "{\"soKgCam\": number|null, \"soConChet\": number|null, \"nguyenNhanChet\": string|null, \"bieuHienQuanSat\": string|null}. " +
              "Không tự bịa số liệu.";

        var result = await chat.ExtractFromImageAsync(bytes, mimeType, prompt, cancellationToken);
        await telemetry.RecordAiAsync(scope.UserId, result);
        if (result.StatusCode != 200 || string.IsNullOrWhiteSpace(result.Answer))
            return StatusCode(result.StatusCode, new { error = result.Error ?? "Không đọc được dữ liệu từ ảnh." });

        var cleaned = StripJsonFence(result.Answer);
        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return StatusCode(502, new { error = "Dữ liệu trích xuất từ ảnh chưa đúng định dạng." });

            var root = doc.RootElement;
            object fields = normalizedType == LoaiPhieuConstants.XuatBan
                ? new
                {
                    soLuongXuat = ReadPositiveInt(root, "soLuongXuat", 100000),
                    tongKhoiLuongKg = ReadPositiveDecimal(root, "tongKhoiLuongKg", 500000m),
                    thuongLai = ReadCleanString(root, "thuongLai", 200),
                    soChungTu = ReadCleanString(root, "soChungTu", 100),
                    ghiChu = ReadCleanString(root, "ghiChu", 500)
                }
                : new
                {
                    soKgCam = ReadPositiveDecimal(root, "soKgCam", 100000m),
                    soConChet = ReadPositiveInt(root, "soConChet", 10000),
                    nguyenNhanChet = ReadCleanString(root, "nguyenNhanChet", 300),
                    bieuHienQuanSat = ReadCleanString(root, "bieuHienQuanSat", 500)
                };

            return Ok(new
            {
                fields,
                notice = "Số liệu đã được AI điền nháp từ ảnh. Vui lòng đối chiếu phiếu gốc trước khi lưu hoặc gửi duyệt."
            });
        }
        catch (JsonException)
        {
            return StatusCode(502, new { error = "AI chưa trích xuất được JSON hợp lệ từ ảnh. Vui lòng chụp rõ hơn." });
        }
    }

    private static string? DetectSafeImageMime(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return "image/jpeg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return "image/png";
        if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
            bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50) return "image/webp";
        return null;
    }

    private static string StripJsonFence(string raw)
    {
        var text = raw.Trim();
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNl = text.IndexOf('\n');
            if (firstNl >= 0) text = text[(firstNl + 1)..];
            if (text.EndsWith("```", StringComparison.Ordinal)) text = text[..^3];
        }
        return text.Trim();
    }

    private static int? ReadPositiveInt(JsonElement root, string prop, int max) =>
        root.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.Number &&
        el.TryGetInt32(out var val) && val >= 0 && val <= max ? val : null;

    private static decimal? ReadPositiveDecimal(JsonElement root, string prop, decimal max) =>
        root.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.Number &&
        el.TryGetDecimal(out var val) && val >= 0 && val <= max ? Math.Round(val, 2) : null;

    private static string? ReadCleanString(JsonElement root, string prop, int maxLen)
    {
        if (!root.TryGetProperty(prop, out var el) || el.ValueKind != JsonValueKind.String) return null;
        var s = el.GetString()?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        return s.Length <= maxLen ? s : s[..maxLen];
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
