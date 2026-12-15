using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Services;

public sealed class OpenAiOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gpt-6-luna";
    public string ReasoningEffort { get; set; } = "low";
}

public sealed class GeminiOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public string[] FallbackModels { get; set; } = [];
}

public sealed record AiTurn(string Role, string Content);
public sealed record AiTokenUsage(int? InputTokens, int? OutputTokens, int? TotalTokens);
public sealed record AiResult(string? Answer, string? Error, int StatusCode = 200)
{
    public string? Model { get; init; }
    public AiTokenUsage? Usage { get; init; }
}

public sealed class AiQuestion
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(2000)]
    public string Message { get; set; } = "";
    public string Scope { get; set; } = PhamViAIConstants.Chung; // CHUNG, MOT_LO, LO_PHU_TRACH, VIEC_CUA_TOI, HE_THONG, TOAN_TRAI
    public long? LoId { get; set; }
}

public interface IOpenAiChatService
{
    bool IsConfigured { get; }
    Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken, string? systemContext = null);

    async Task<AiResult> AskStreamAsync(
        string message,
        IReadOnlyList<AiTurn> history,
        Func<string, Task> onDelta,
        CancellationToken cancellationToken,
        string? systemContext = null)
    {
        var result = await AskAsync(message, history, cancellationToken, systemContext);
        if (result.StatusCode == 200 && !string.IsNullOrEmpty(result.Answer))
            await onDelta(result.Answer);
        return result;
    }

    Task<AiResult> ExtractFromImageAsync(byte[] imageBytes, string mimeType, string prompt, CancellationToken cancellationToken)
        => Task.FromResult(new AiResult(null, "Dịch vụ đọc ảnh chưa được kích hoạt.", 503));
}

public sealed partial class OpenAiChatService(HttpClient http, IOptions<OpenAiOptions> options,
    ILogger<OpenAiChatService> logger, AiRuntimeSettings? runtime = null,
    IOptions<GeminiOptions>? geminiOptions = null) : IOpenAiChatService
{
    private readonly OpenAiOptions settings = options.Value;
    private readonly GeminiOptions gemini = geminiOptions?.Value ?? new GeminiOptions();

    public bool IsOpenAiConfigured => !string.IsNullOrWhiteSpace(settings.ApiKey);
    public bool IsGeminiConfigured => !string.IsNullOrWhiteSpace(gemini.ApiKey);
    public bool IsConfigured => IsOpenAiConfigured || IsGeminiConfigured;

    private static bool IsGeminiModel(string? model) =>
        !string.IsNullOrWhiteSpace(model) &&
        model.Trim().StartsWith("gemini-", StringComparison.OrdinalIgnoreCase);

    private static bool ShouldFallback(AiResult result) =>
        result.StatusCode is 429 or 502 or 504;

    private List<(bool IsGemini, string Model)> BuildProviderPlan(string requestedModel)
    {
        var plan = new List<(bool IsGemini, string Model)>(4);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var model = string.IsNullOrWhiteSpace(requestedModel) ? settings.Model : requestedModel.Trim();
        var primaryIsGemini = IsGeminiModel(model);

        void Add(bool isGemini, string? candidate)
        {
            var trimmed = candidate?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) return;
            var key = (isGemini ? "G:" : "O:") + trimmed;
            if (seen.Add(key)) plan.Add((isGemini, trimmed));
        }

        void AddGeminiModels(string? firstModel = null)
        {
            if (!IsGeminiConfigured) return;
            Add(true, firstModel);
            Add(true, string.IsNullOrWhiteSpace(gemini.Model) ? "gemini-3.5-flash-lite" : gemini.Model);
            if (gemini.FallbackModels is { Length: > 0 })
            {
                foreach (var fallback in gemini.FallbackModels)
                {
                    if (IsGeminiModel(fallback)) Add(true, fallback);
                }
            }
        }

        if (primaryIsGemini)
        {
            AddGeminiModels(model);
            if (IsOpenAiConfigured) Add(false, string.IsNullOrWhiteSpace(settings.Model) ? "gpt-6-luna" : settings.Model);
        }
        else
        {
            if (IsOpenAiConfigured) Add(false, model);
            AddGeminiModels();
        }

        return plan;
    }

    public async Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken, string? systemContext = null)
    {
        var effective = runtime == null
            ? new EffectiveAiSettings(true, settings.Model)
            : await runtime.GetAsync(cancellationToken);
        if (!effective.Enabled) return new(null, "Trợ lý AI đang tạm tắt.", 503);
        if (!IsConfigured) return new(null, "Chưa cấu hình khóa API (OpenAI hoặc Gemini). Vui lòng liên hệ quản trị viên để kích hoạt trợ lý.", 503);

        var plan = BuildProviderPlan(effective.Model);
        AiResult? lastResult = null;

        for (var i = 0; i < plan.Count; i++)
        {
            var (useGemini, model) = plan[i];
            var result = useGemini
                ? await SendGeminiAsync(message, history, cancellationToken, systemContext, model)
                : await SendAsync(message, history, cancellationToken, systemContext, model);
            result = result with { Model = result.Model ?? model };

            if (result.StatusCode == 200) return result;
            lastResult = result;

            if (i + 1 < plan.Count && ShouldFallback(result))
            {
                logger.LogWarning("AI provider {Model} failed with HTTP {Status}; falling back to {FallbackModel}.",
                    model, result.StatusCode, plan[i + 1].Model);
                continue;
            }
            break;
        }

        return lastResult ?? new(null, "Dịch vụ AI đang gặp lỗi. Vui lòng thử lại sau.", 502);
    }

    public async Task<AiResult> AskStreamAsync(
        string message,
        IReadOnlyList<AiTurn> history,
        Func<string, Task> onDelta,
        CancellationToken cancellationToken,
        string? systemContext = null)
    {
        var effective = runtime == null
            ? new EffectiveAiSettings(true, settings.Model)
            : await runtime.GetAsync(cancellationToken);
        if (!effective.Enabled) return new(null, "Trợ lý AI đang tạm tắt.", 503);
        if (!IsConfigured) return new(null, "Chưa cấu hình khóa API (OpenAI hoặc Gemini). Vui lòng liên hệ quản trị viên để kích hoạt trợ lý.", 503);

        var plan = BuildProviderPlan(effective.Model);
        AiResult? lastResult = null;

        for (var i = 0; i < plan.Count; i++)
        {
            var (useGemini, model) = plan[i];
            var streamedAny = false;
            Task TrackDelta(string chunk)
            {
                if (!string.IsNullOrEmpty(chunk)) streamedAny = true;
                return onDelta(chunk);
            }

            var result = useGemini
                ? await SendGeminiStreamAsync(message, history, TrackDelta, cancellationToken, systemContext, model)
                : await SendStreamAsync(message, history, TrackDelta, cancellationToken, systemContext, model);
            result = result with { Model = result.Model ?? model };

            if (result.StatusCode == 200) return result;
            lastResult = result;

            if (!streamedAny && i + 1 < plan.Count && ShouldFallback(result))
            {
                logger.LogWarning("AI stream provider {Model} failed with HTTP {Status}; falling back to {FallbackModel}.",
                    model, result.StatusCode, plan[i + 1].Model);
                continue;
            }
            break;
        }

        return lastResult ?? new(null, "Dịch vụ AI đang gặp lỗi. Vui lòng thử lại sau.", 502);
    }

    public async Task<AiResult> ExtractFromImageAsync(byte[] imageBytes, string mimeType, string prompt, CancellationToken cancellationToken)
    {
        var effective = runtime == null
            ? new EffectiveAiSettings(true, settings.Model)
            : await runtime.GetAsync(cancellationToken);
        if (!effective.Enabled) return new(null, "Trợ lý AI đang tạm tắt.", 503);
        if (!IsConfigured) return new(null, "Chưa cấu hình khóa API (OpenAI hoặc Gemini). Vui lòng liên hệ quản trị viên để kích hoạt trợ lý.", 503);

        var plan = BuildProviderPlan(effective.Model);
        AiResult? lastResult = null;

        for (var i = 0; i < plan.Count; i++)
        {
            var (useGemini, model) = plan[i];
            var result = useGemini
                ? await ExtractGeminiFromImageAsync(imageBytes, mimeType, prompt, cancellationToken, model)
                : await ExtractOpenAiFromImageAsync(imageBytes, mimeType, prompt, cancellationToken, model);

            if (result.StatusCode == 200) return result;
            lastResult = result;

            if (i + 1 < plan.Count && ShouldFallback(result))
            {
                logger.LogWarning("AI image provider {Model} failed with HTTP {Status}; falling back to {FallbackModel}.",
                    model, result.StatusCode, plan[i + 1].Model);
                continue;
            }
            break;
        }

        return lastResult ?? new(null, "Dịch vụ đọc ảnh AI đang gặp lỗi. Vui lòng thử lại sau.", 502);
    }

    private async Task<AiResult> ExtractOpenAiFromImageAsync(byte[] imageBytes, string mimeType, string prompt, CancellationToken cancellationToken, string requestedModel)
    {
        var dataUrl = $"data:{mimeType};base64,{Convert.ToBase64String(imageBytes)}";
        var payload = new Dictionary<string, object>
        {
            ["model"] = requestedModel,
            ["store"] = false,
            ["max_output_tokens"] = 700,
            ["instructions"] = VisionInstructions,
            ["input"] = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "input_text", text = prompt },
                        new { type = "input_image", image_url = dataUrl }
                    }
                }
            }
        };
        if (SupportsReasoningEffort(requestedModel) && !string.IsNullOrWhiteSpace(settings.ReasoningEffort))
        {
            payload["reasoning"] = new { effort = settings.ReasoningEffort.Trim().ToLowerInvariant() };
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        request.Content = JsonContent.Create(payload);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return MapHttpError(response.StatusCode);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var answer = OpenAiResponseReader.Read(json, out var model, out var usage);
            AiResult result = string.IsNullOrWhiteSpace(answer)
                ? new(null, "AI chưa đọc được nội dung từ ảnh. Vui lòng chụp rõ hơn rồi thử lại.", 502)
                : new(answer, null);
            return result with { Model = model ?? requestedModel, Usage = usage };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "OpenAI phản hồi quá lâu khi đọc ảnh. Vui lòng thử lại.", 504);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("OpenAI network connection failed during image extraction");
            return new(null, "Không kết nối được OpenAI. Vui lòng kiểm tra Internet của máy chủ rồi thử lại.", 502);
        }
        catch (JsonException)
        {
            logger.LogWarning("OpenAI returned an unreadable response during image extraction");
            return new(null, "Phản hồi từ OpenAI không hợp lệ. Vui lòng thử lại sau.", 502);
        }
    }

    private const string VisionInstructions =
        "Bạn là công cụ trích xuất số liệu từ ảnh phiếu cân hoặc phiếu cấp cám của trang trại heo thịt. " +
        "Chỉ trả về đúng một đối tượng JSON hợp lệ theo schema được yêu cầu, không kèm markdown ```json và không tự bịa số liệu không có trong ảnh. " +
        "Nếu trường nào không đọc được rõ ràng thì để null.";

    private static string BuildInstructions(string? systemContext)
    {
        string instructions = "Bạn là trợ lý ảo PigFarmAI chuyên nghiệp của hệ thống quản lý trang trại heo thịt. " +
            "Trả lời bằng tiếng Việt rõ ràng, ngắn gọn, có cấu trúc tốt.\n\n" +
            "PHẠM VI HỖ TRỢ BẮT BUỘC:\n" +
            "- CHỈ trả lời các câu hỏi thuộc 1 trong 4 nhóm sau: (1) số liệu và nghiệp vụ trong hệ thống PigFarmAI (chuồng, lô nuôi, tồn đàn, hao hụt, cám, cân mẫu, ADG, FCR, phân công, nhật ký ngày, phiếu nghiệp vụ, sổ phát sinh, kỳ khóa, kế hoạch cám, báo cáo, tài chính lô gồm doanh thu/chi phí/lời lỗ, tài khoản/vai trò); " +
            "(2) quản trị trang trại và tổ chức vận hành (cách phân chia công việc, ca trực, quản lý nhân sự trại, giám sát tiến độ); " +
            "(3) kỹ thuật chăn nuôi heo thịt, dinh dưỡng, an toàn sinh học, nhận biết dấu hiệu bệnh; " +
            "(4) chào hỏi ngắn hoặc hỏi về khả năng hỗ trợ của PigFarmAI.\n" +
            "- TỪ CHỐI MỌI CÂU HỎI NGOÀI PHẠM VI (như toán học phổ thông 1+1, giải trí, ca sĩ, phim ảnh, bóng đá, thể thao, chính trị, tin tức, lập trình, đời sống không liên quan trang trại heo). " +
            "Khi từ chối câu hỏi ngoài phạm vi, BẮT BUỘC mở đầu bằng đúng thẻ [NGOAI_PHAM_VI] (không thêm gì trước thẻ), sau đó giải thích ngắn gọn rằng PigFarmAI chỉ hỗ trợ nghiệp vụ hệ thống và quản lý chăn nuôi heo thịt, đồng thời gợi ý 1-2 câu hỏi phù hợp. Không trả lời nội dung ngoài phạm vi đó.";

        if (!string.IsNullOrWhiteSpace(systemContext))
        {
            instructions += "\n\n=== DỮ LIỆU THỰC TẾ XÁC THỰC TỪ HỆ THỐNG PIGFARMAI (CHẾ ĐỘ CHỈ ĐỌC) ===\n" +
                systemContext +
                "\n\nQUY TẮC TRÌNH BÀY VÀ PHÂN TÍCH:\n" +
                "- Đặt kết luận chính ở đầu câu trả lời, sau đó mới trình bày chi tiết.\n" +
                "- Dùng bảng Markdown khi trình bày nhiều lô, nhiều nhân sự hoặc nhiều mốc thời gian.\n" +
                "- Luôn nêu rõ phạm vi tra cứu, thời điểm hoặc kỳ tính, đơn vị đo và nguồn đối chiếu.\n" +
                "- Phân biệt rõ giữa: số liệu bằng 0, chưa ghi nhận, đang chờ duyệt/chưa chốt và đã chính thức/đã chốt.\n" +
                "- Sử dụng chính xác các số liệu do hệ thống cung cấp; không tự bịa số liệu, mã phiếu hoặc đường dẫn ngoài dữ liệu trên.\n" +
                "- Nếu thiếu dữ liệu hoặc chưa đủ căn cứ cho một phần câu hỏi, nói rõ phần còn thiếu.\n" +
                "- Chỉ ra rủi ro đáng chú ý (ví dụ hao hụt > 3%, FCR cao, quá hạn xuất chuồng, nhật ký chưa chốt, phiếu tồn đọng) và đề xuất giải pháp thực tế.\n" +
                "- Trợ lý chỉ đọc: không thực hiện hay xác nhận đã sửa/xóa/duyệt phiếu/gán vai trò. Không kê đơn thuốc đặc trị; trường hợp bất thường đề nghị liên hệ bác sĩ thú y.\n" +
                "- Không yêu cầu hoặc tiết lộ mật khẩu, mã OTP, token, API key hay thông tin liên hệ cá nhân. Không xuất mã HTML thô.";
        }
        else
        {
            instructions += "Hiện tại bạn đang ở chế độ Hỏi đáp chung (kiến thức kỹ thuật & hướng dẫn quy trình). " +
                "Không truy xuất và không bịa dữ liệu thực tế cụ thể của trang trại. Phân biệt rõ kiến thức chung với số liệu nội bộ. " +
                "Nếu người dùng hỏi số liệu thực tế của trại hoặc lô, hướng dẫn họ chọn phạm vi dữ liệu tương ứng trên thanh chọn phạm vi. " +
                "Trợ lý chỉ đọc: không thực hiện thay đổi dữ liệu hay phân quyền. Không kê đơn thuốc đặc trị nguy hiểm; nếu heo có triệu chứng lạ, đề nghị liên hệ bác sĩ thú y. " +
                "Không yêu cầu mật khẩu, mã OTP hoặc API key. Không xuất mã HTML thô.";
        }

        return instructions;
    }

    private Dictionary<string, object> BuildPayload(string message, IReadOnlyList<AiTurn> history,
        string? systemContext, string requestedModel, bool stream)
    {
        var messages = history.Select(t => new { role = t.Role, content = t.Content }).ToList();
        messages.Add(new { role = "user", content = message });

        var payload = new Dictionary<string, object>
        {
            ["model"] = requestedModel,
            ["store"] = false,
            ["max_output_tokens"] = 2500,
            ["instructions"] = BuildInstructions(systemContext),
            ["input"] = messages
        };
        if (stream) payload["stream"] = true;
        if (SupportsReasoningEffort(requestedModel) && !string.IsNullOrWhiteSpace(settings.ReasoningEffort))
        {
            payload["reasoning"] = new { effort = settings.ReasoningEffort.Trim().ToLowerInvariant() };
        }
        return payload;
    }

    private AiResult MapHttpError(HttpStatusCode statusCode)
    {
        logger.LogWarning("OpenAI request failed with HTTP {Status}", (int)statusCode);
        return statusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(null, "OpenAI từ chối thông tin xác thực. Quản trị viên cần kiểm tra API key và quyền truy cập.", 503),
            HttpStatusCode.TooManyRequests => new(null, "OpenAI đang giới hạn yêu cầu hoặc tài khoản hết hạn mức. Vui lòng thử lại sau; quản trị viên kiểm tra hạn mức API.", 429),
            HttpStatusCode.NotFound or HttpStatusCode.BadRequest => new(null, "Cấu hình model hoặc yêu cầu OpenAI chưa hợp lệ. Vui lòng báo quản trị viên kiểm tra.", 503),
            _ => new(null, "Dịch vụ AI đang gặp lỗi. Vui lòng thử lại sau.", 502)
        };
    }

    private async Task<AiResult> SendAsync(string message, IReadOnlyList<AiTurn> history,
        CancellationToken cancellationToken, string? systemContext, string requestedModel)
    {
        var payload = BuildPayload(message, history, systemContext, requestedModel, stream: false);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        request.Content = JsonContent.Create(payload);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return MapHttpError(response.StatusCode);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var answer = OpenAiResponseReader.Read(json, out var model, out var usage);
            AiResult result = string.IsNullOrWhiteSpace(answer)
                ? new(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502)
                : new(answer, null);
            return result with { Model = model, Usage = usage };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "OpenAI phản hồi quá lâu. Vui lòng thử lại với câu hỏi ngắn hơn.", 504);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("OpenAI network connection failed");
            return new(null, "Không kết nối được OpenAI. Vui lòng kiểm tra Internet của máy chủ rồi thử lại.", 502);
        }
        catch (JsonException)
        {
            logger.LogWarning("OpenAI returned an unreadable response");
            return new(null, "Phản hồi từ OpenAI không hợp lệ. Vui lòng thử lại sau.", 502);
        }
    }

    private async Task<AiResult> SendStreamAsync(string message, IReadOnlyList<AiTurn> history,
        Func<string, Task> onDelta, CancellationToken cancellationToken, string? systemContext, string requestedModel)
    {
        var payload = BuildPayload(message, history, systemContext, requestedModel, stream: true);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Content = JsonContent.Create(payload);

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) return MapHttpError(response.StatusCode);

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.Contains("event-stream", StringComparison.OrdinalIgnoreCase))
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                var single = OpenAiResponseReader.Read(json, out var m, out var u);
                if (string.IsNullOrWhiteSpace(single))
                    return new AiResult(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502) { Model = m, Usage = u };
                await onDelta(single);
                return new AiResult(single, null) { Model = m, Usage = u };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            var accumulated = new System.Text.StringBuilder();
            string? completedModel = null;
            AiTokenUsage? completedUsage = null;
            string? completedFallbackAnswer = null;

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var data = line[5..].Trim();
                if (data.Length == 0 || data == "[DONE]") continue;

                using var doc = JsonDocument.Parse(data);
                var root = doc.RootElement;
                if (!root.TryGetProperty("type", out var typeProp) || typeProp.ValueKind != JsonValueKind.String) continue;
                var eventType = typeProp.GetString();

                if (eventType == "response.output_text.delta" &&
                    root.TryGetProperty("delta", out var deltaProp) && deltaProp.ValueKind == JsonValueKind.String)
                {
                    var delta = deltaProp.GetString();
                    if (!string.IsNullOrEmpty(delta))
                    {
                        accumulated.Append(delta);
                        await onDelta(delta);
                    }
                }
                else if (eventType == "response.refusal.delta" &&
                         root.TryGetProperty("delta", out var refProp) && refProp.ValueKind == JsonValueKind.String)
                {
                    var delta = refProp.GetString();
                    if (!string.IsNullOrEmpty(delta))
                    {
                        accumulated.Append(delta);
                        await onDelta(delta);
                    }
                }
                else if (eventType == "response.completed" && root.TryGetProperty("response", out var respProp))
                {
                    completedFallbackAnswer = OpenAiResponseReader.Read(respProp.GetRawText(), out completedModel, out completedUsage);
                }
                else if (eventType == "response.failed")
                {
                    string? errCode = null;
                    if (root.TryGetProperty("response", out var failResp) &&
                        failResp.TryGetProperty("error", out var errObj) &&
                        errObj.ValueKind == JsonValueKind.Object &&
                        errObj.TryGetProperty("code", out var codeProp) &&
                        codeProp.ValueKind == JsonValueKind.String)
                    {
                        errCode = codeProp.GetString();
                    }

                    logger.LogWarning("OpenAI stream returned response.failed (code: {Code})", errCode ?? "unknown");

                    if (errCode is "rate_limit_exceeded" or "insufficient_quota")
                        return new(null, "OpenAI đang giới hạn yêu cầu hoặc tài khoản hết hạn mức. Vui lòng thử lại sau; quản trị viên kiểm tra hạn mức API.", 429);

                    // Nếu chưa stream ký tự nào và gặp lỗi tạm thời phía stream, tự động thử lại 1 lần bằng non-streaming.
                    if (accumulated.Length == 0)
                    {
                        var fallback = await SendAsync(message, history, cancellationToken, systemContext, requestedModel);
                        if (fallback.StatusCode == 200 && !string.IsNullOrEmpty(fallback.Answer))
                            await onDelta(fallback.Answer);
                        return fallback;
                    }

                    return new(null, "Dịch vụ AI gặp lỗi trong lúc tạo câu trả lời. Vui lòng thử lại.", 502);
                }
            }

            var finalAnswer = accumulated.Length > 0 ? accumulated.ToString().Trim() : completedFallbackAnswer;
            if (string.IsNullOrWhiteSpace(finalAnswer))
                return new AiResult(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502)
                {
                    Model = completedModel,
                    Usage = completedUsage
                };

            return new AiResult(finalAnswer, null) { Model = completedModel, Usage = completedUsage };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "OpenAI phản hồi quá lâu. Vui lòng thử lại với câu hỏi ngắn hơn.", 504);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("OpenAI network connection failed");
            return new(null, "Không kết nối được OpenAI. Vui lòng kiểm tra Internet của máy chủ rồi thử lại.", 502);
        }
        catch (JsonException)
        {
            logger.LogWarning("OpenAI returned an unreadable stream event");
            return new(null, "Phản hồi từ OpenAI không hợp lệ. Vui lòng thử lại sau.", 502);
        }
    }

    private static bool SupportsReasoningEffort(string model) =>
        model.StartsWith("gpt-6", StringComparison.OrdinalIgnoreCase) ||
        model.StartsWith("gpt-5", StringComparison.OrdinalIgnoreCase) ||
        model.StartsWith("o1", StringComparison.OrdinalIgnoreCase) ||
        model.StartsWith("o3", StringComparison.OrdinalIgnoreCase) ||
        model.StartsWith("o4", StringComparison.OrdinalIgnoreCase);
}

public static class OpenAiResponseReader
{
    public static string? Read(string json) => Read(json, out _, out _);

    public static string? Read(string json, out string? model, out AiTokenUsage? usage)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        model = null;
        usage = null;
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (root.TryGetProperty("model", out var modelValue) && modelValue.ValueKind == JsonValueKind.String)
            model = modelValue.GetString();
        if (root.TryGetProperty("usage", out var usageValue) && usageValue.ValueKind == JsonValueKind.Object)
            usage = new(ReadTokenCount(usageValue, "input_tokens"), ReadTokenCount(usageValue, "output_tokens"),
                ReadTokenCount(usageValue, "total_tokens"));
        if (!root.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String ||
            status.GetString() != "completed") return null;
        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array) return null;
        var parts = new List<string>();
        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("type", out var type) || type.GetString() != "message" ||
                !item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var part in content.EnumerateArray())
            {
                if (!part.TryGetProperty("type", out var partType)) continue;
                if (partType.GetString() == "output_text" && part.TryGetProperty("text", out var text)) parts.Add(text.GetString() ?? "");
                if (partType.GetString() == "refusal" && part.TryGetProperty("refusal", out var refusal)) parts.Add(refusal.GetString() ?? "");
            }
        }
        return string.Join("\n", parts).Trim();
    }

    private static int? ReadTokenCount(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var count) && count >= 0 ? count : null;
}
