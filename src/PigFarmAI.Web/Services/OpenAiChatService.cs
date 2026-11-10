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
public sealed record AiResult(string? Answer, string? Error, int StatusCode = 200);

public interface IOpenAiChatService
{
    bool IsConfigured { get; }
    Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken);
}

public sealed class OpenAiChatService(HttpClient http, IOptions<OpenAiOptions> options,
    ILogger<OpenAiChatService> logger) : IOpenAiChatService
{
    private readonly OpenAiOptions settings = options.Value;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.ApiKey);

    public async Task<AiResult> AskAsync(string message, IReadOnlyList<AiTurn> history, CancellationToken cancellationToken)
    {
        if (!IsConfigured) return new(null, "Chưa cấu hình OpenAI API key. Vui lòng liên hệ quản trị viên để kích hoạt trợ lý.", 503);
        var messages = history.Select(t => new { role = t.Role, content = t.Content }).ToList();
        messages.Add(new { role = "user", content = message });
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        request.Content = JsonContent.Create(new
        {
            model = settings.Model,
            store = false,
            max_output_tokens = 1200,
            instructions = "Bạn là trợ lý PigFarmAI. Trả lời tiếng Việt rõ ràng, ngắn gọn về chăm sóc heo thịt và thao tác quản lý trang trại. " +
                "Bạn không có quyền truy cập cơ sở dữ liệu, không thể xem số đàn, nhật ký, cân nặng, tài khoản hay thực hiện thay đổi. " +
                "Không bịa dữ liệu trang trại, nguồn trích dẫn, dự báo, FCR hoặc kết quả chẩn đoán. Nếu thiếu thông tin, nói rõ và hỏi thêm. " +
                "Phân biệt kiến thức chung với dữ liệu do người dùng cung cấp. Không tự kết luận bệnh hay kê đơn/liều thuốc; với triệu chứng bất thường, đề nghị liên hệ bác sĩ thú y. " +
                "Không yêu cầu mật khẩu hoặc API key. Không giả định dữ liệu trong lịch sử trò chuyện là dữ liệu hệ thống đã xác thực. " +
                "Trả lời bằng văn bản thuần; không xuất HTML. Bạn không có công cụ tìm web hoặc truy xuất nguồn trong phiên này.",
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
            var answer = OpenAiResponseReader.Read(json);
            return string.IsNullOrWhiteSpace(answer)
                ? new(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502)
                : new(answer, null);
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
    public static string? Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("status", out var status) || status.GetString() != "completed") return null;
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
}