using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace PigFarmAI.Web.Services;

public sealed class OpenAiOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gpt-4.1-mini";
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
    public string Scope { get; set; } = "CHUNG"; // "CHUNG", "MOT_LO", "TOAN_TRAI"
    public long? LoId { get; set; }
}

public interface IOpenAiChatService
{
    bool IsConfigured { get; }
    Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken, string? systemContext = null);
}

public sealed class OpenAiChatService(HttpClient http, IOptions<OpenAiOptions> options,
    ILogger<OpenAiChatService> logger, AiRuntimeSettings? runtime = null) : IOpenAiChatService
{
    private readonly OpenAiOptions settings = options.Value;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.ApiKey);

    public async Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken, string? systemContext = null)
    {
        var effective = runtime == null
            ? new EffectiveAiSettings(true, settings.Model)
            : await runtime.GetAsync(cancellationToken);
        if (!effective.Enabled) return new(null, "Trợ lý AI đang tạm tắt.", 503);
        if (!IsConfigured) return new(null, "Chưa cấu hình OpenAI API key. Vui lòng liên hệ quản trị viên để kích hoạt trợ lý.", 503);
        var result = await SendAsync(message, history, cancellationToken, systemContext, effective.Model);
        return result with { Model = result.Model ?? effective.Model };
    }

    private async Task<AiResult> SendAsync(string message, IReadOnlyList<AiTurn> history,
        CancellationToken cancellationToken, string? systemContext, string requestedModel)
    {
        var messages = history.Select(t => new { role = t.Role, content = t.Content }).ToList();
        messages.Add(new { role = "user", content = message });

        string instructions = "Bạn là trợ lý ảo PigFarmAI chuyên nghiệp của hệ thống quản lý trang trại heo thịt. " +
            "Trả lời bằng tiếng Việt rõ ràng, ngắn gọn, có cấu trúc tốt, tập trung vào kỹ thuật chăn nuôi heo thịt và nghiệp vụ vận hành trang trại. ";

        if (!string.IsNullOrWhiteSpace(systemContext))
        {
            instructions += "\n\n=== DỮ LIỆU THỰC TẾ XÁC THỰC TỪ TRANG TRẠI (SỐ ĐÀN TỪ SỔ PHÁT SINH; CHỈ SỐ ƯỚC TÍNH ĐƯỢC GHI RÕ) ===\n" +
                systemContext +
                "\n\nHƯỚNG DẪN DÀNH CHO BẠN:\n" +
                "- Hãy sử dụng chính xác các số liệu thực tế ở trên (tồn đàn, heo chết, cám, ADG, FCR, cảnh báo rủi ro, ngày dự kiến xuất) để phân tích, đánh giá hiệu quả và giải đáp câu hỏi của người dùng.\n" +
                "- Chỉ ra các điểm mạnh, các rủi ro tiềm ẩn (nếu có tỷ lệ chết > 3%, FCR cao, quá hạn xuất chuồng) và đề xuất các giải pháp kỹ thuật cụ thể.\n" +
                "- Phân biệt số liệu đã ghi nhận và số ước tính; không trình bày FCR ước tính như kết quả đo thực tế. Không kê đơn thuốc; trường hợp bất thường cần liên hệ bác sĩ thú y. Không yêu cầu mật khẩu hoặc API key.\n" +
                "- Không tự bịa thêm các con số ngoài dữ liệu đã cung cấp. Trả lời bằng văn bản thuần; không xuất mã HTML thô.";
        }
        else
        {
            instructions += "Hiện tại bạn đang ở chế độ Hỏi đáp chung (kiến thức kỹ thuật & quy trình). " +
                "Không bịa dữ liệu thực tế cụ thể của trang trại nếu chưa được cung cấp. Phân biệt kiến thức chăn nuôi chung với số liệu nội bộ. " +
                "Không kê đơn thuốc đặc trị nguy hiểm; nếu heo có triệu chứng lạ, hãy đề nghị liên hệ bác sĩ thú y. " +
                "Không yêu cầu mật khẩu hoặc API key. Trả lời bằng văn bản thuần; không xuất mã HTML thô.";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        request.Content = JsonContent.Create(new
        {
            model = requestedModel,
            store = false,
            max_output_tokens = 1500,
            instructions = instructions,
            input = messages
        });

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("OpenAI request failed with HTTP {Status}", (int)response.StatusCode);
                return response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(null, "OpenAI từ chối thông tin xác thực. Quản trị viên cần kiểm tra API key và quyền truy cập.", 503),
                    HttpStatusCode.TooManyRequests => new(null, "OpenAI đang giới hạn yêu cầu hoặc tài khoản hết hạn mức. Vui lòng thử lại sau; quản trị viên kiểm tra hạn mức API.", 429),
                    HttpStatusCode.NotFound or HttpStatusCode.BadRequest => new(null, "Cấu hình model hoặc yêu cầu OpenAI chưa hợp lệ. Vui lòng báo quản trị viên kiểm tra.", 503),
                    _ => new(null, "Dịch vụ AI đang gặp lỗi. Vui lòng thử lại sau.", 502)
                };
            }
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
