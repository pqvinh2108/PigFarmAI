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
            "Trả lời bằng tiếng Việt rõ ràng, ngắn gọn, có cấu trúc tốt.\n\n" +
            "PHẠM VI HỖ TRỢ BẮT BUỘC:\n" +
            "- CHỈ trả lời các câu hỏi thuộc 1 trong 4 nhóm sau: (1) số liệu và nghiệp vụ trong hệ thống PigFarmAI (chuồng, lô nuôi, tồn đàn, hao hụt, cám, cân mẫu, ADG, FCR, phân công, nhật ký ngày, phiếu nghiệp vụ, sổ phát sinh, kỳ khóa, kế hoạch cám, báo cáo, tài khoản/vai trò); " +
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

        var payload = new Dictionary<string, object>
        {
            ["model"] = requestedModel,
            ["store"] = false,
            ["max_output_tokens"] = 2500,
            ["instructions"] = instructions,
            ["input"] = messages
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
