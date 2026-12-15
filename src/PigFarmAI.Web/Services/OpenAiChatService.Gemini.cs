using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PigFarmAI.Web.Services;

public sealed partial class OpenAiChatService
{
    private Dictionary<string, object> BuildGeminiPayload(string message, IReadOnlyList<AiTurn> history, string? systemContext)
    {
        var contents = new List<object>(history.Count + 1);
        foreach (var turn in history)
        {
            var role = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                || string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase)
                ? "model"
                : "user";
            contents.Add(new
            {
                role,
                parts = new object[] { new { text = turn.Content } }
            });
        }
        contents.Add(new
        {
            role = "user",
            parts = new object[] { new { text = message } }
        });

        return new Dictionary<string, object>
        {
            ["system_instruction"] = new
            {
                parts = new object[] { new { text = BuildInstructions(systemContext) } }
            },
            ["contents"] = contents,
            ["generationConfig"] = new
            {
                maxOutputTokens = 2500
            }
        };
    }

    private async Task<AiResult> MapGeminiHttpErrorAsync(HttpResponseMessage response, string requestedModel, CancellationToken cancellationToken)
    {
        string? reason = null;
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.Object)
                {
                    var status = err.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
                    var msg = err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
                    reason = string.IsNullOrWhiteSpace(status) ? msg : $"{status}: {msg}";
                }
            }
        }
        catch
        {
            // Ignore malformed error body.
        }

        logger.LogWarning("Gemini request ({Model}) failed with HTTP {Status}. {Reason}",
            requestedModel, (int)response.StatusCode, reason ?? "No details");

        if (response.StatusCode == HttpStatusCode.BadRequest && !string.IsNullOrWhiteSpace(reason) &&
            (reason.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
             || reason.Contains("API key not valid", StringComparison.OrdinalIgnoreCase)
             || reason.Contains("API key expired", StringComparison.OrdinalIgnoreCase)))
        {
            return new(null, "Khóa Gemini API không hợp lệ hoặc đã hết hạn. Quản trị viên cần kiểm tra và cấp lại Gemini:ApiKey.", 503);
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(null, "Google Gemini từ chối thông tin xác thực. Quản trị viên cần kiểm tra khóa Gemini API.", 503),
            HttpStatusCode.TooManyRequests => new(null, "Google Gemini đang giới hạn số lượt yêu cầu hoặc hết hạn mức. Vui lòng đợi vài giây rồi thử lại.", 429),
            HttpStatusCode.NotFound => new(null, $"Mô hình Gemini '{requestedModel}' không tồn tại hoặc đã ngừng hỗ trợ. Quản trị viên hãy cập nhật mô hình trong Cài đặt AI.", 503),
            HttpStatusCode.BadRequest => new(null, $"Yêu cầu gửi tới Gemini '{requestedModel}' chưa hợp lệ. Vui lòng thử lại hoặc báo quản trị viên kiểm tra.", 503),
            _ => new(null, "Dịch vụ Gemini AI đang gặp lỗi. Vui lòng thử lại sau.", 502)
        };
    }

    private async Task<AiResult> SendGeminiAsync(string message, IReadOnlyList<AiTurn> history,
        CancellationToken cancellationToken, string? systemContext, string requestedModel)
    {
        var payload = BuildGeminiPayload(message, history, systemContext);
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(requestedModel)}:generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("x-goog-api-key", gemini.ApiKey.Trim());
        request.Content = JsonContent.Create(payload);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return await MapGeminiHttpErrorAsync(response, requestedModel, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var answer = GeminiResponseReader.Read(json, out var model, out var usage);
            AiResult result = string.IsNullOrWhiteSpace(answer)
                ? new(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502)
                : new(answer, null);
            return result with { Model = model ?? requestedModel, Usage = usage };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "Google Gemini phản hồi quá lâu. Vui lòng thử lại với câu hỏi ngắn hơn.", 504);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Gemini network connection failed");
            return new(null, "Không kết nối được Google Gemini. Vui lòng kiểm tra Internet của máy chủ rồi thử lại.", 502);
        }
        catch (JsonException)
        {
            logger.LogWarning("Gemini returned an unreadable response");
            return new(null, "Phản hồi từ Google Gemini không hợp lệ. Vui lòng thử lại sau.", 502);
        }
    }

    private async Task<AiResult> SendGeminiStreamAsync(string message, IReadOnlyList<AiTurn> history,
        Func<string, Task> onDelta, CancellationToken cancellationToken, string? systemContext, string requestedModel)
    {
        var payload = BuildGeminiPayload(message, history, systemContext);
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(requestedModel)}:streamGenerateContent?alt=sse";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("x-goog-api-key", gemini.ApiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Content = JsonContent.Create(payload);

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) return await MapGeminiHttpErrorAsync(response, requestedModel, cancellationToken);

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.Contains("event-stream", StringComparison.OrdinalIgnoreCase))
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                var single = GeminiResponseReader.Read(json, out var m, out var u);
                if (string.IsNullOrWhiteSpace(single))
                    return new AiResult(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502) { Model = m ?? requestedModel, Usage = u };
                await onDelta(single);
                return new AiResult(single, null) { Model = m ?? requestedModel, Usage = u };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            var accumulated = new StringBuilder();
            string? completedModel = null;
            AiTokenUsage? completedUsage = null;

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var data = line[5..].Trim();
                if (data.Length == 0 || data == "[DONE]") continue;

                var chunkText = GeminiResponseReader.ReadChunk(data, out var chunkModel, out var chunkUsage);
                if (!string.IsNullOrWhiteSpace(chunkModel)) completedModel = chunkModel;
                if (chunkUsage != null) completedUsage = chunkUsage;
                if (!string.IsNullOrEmpty(chunkText))
                {
                    accumulated.Append(chunkText);
                    await onDelta(chunkText);
                }
            }

            var finalAnswer = accumulated.ToString().Trim();
            if (string.IsNullOrWhiteSpace(finalAnswer))
                return new AiResult(null, "AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử hỏi ngắn hơn.", 502)
                {
                    Model = completedModel ?? requestedModel,
                    Usage = completedUsage
                };

            return new AiResult(finalAnswer, null)
            {
                Model = completedModel ?? requestedModel,
                Usage = completedUsage
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "Google Gemini phản hồi quá lâu. Vui lòng thử lại với câu hỏi ngắn hơn.", 504);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Gemini network connection failed during streaming");
            return new(null, "Không kết nối được Google Gemini. Vui lòng kiểm tra Internet của máy chủ rồi thử lại.", 502);
        }
        catch (JsonException)
        {
            logger.LogWarning("Gemini returned an unreadable stream event");
            return new(null, "Phản hồi từ Google Gemini không hợp lệ. Vui lòng thử lại sau.", 502);
        }
    }

    private async Task<AiResult> ExtractGeminiFromImageAsync(byte[] imageBytes, string mimeType, string prompt,
        CancellationToken cancellationToken, string requestedModel)
    {
        var payload = new Dictionary<string, object>
        {
            ["system_instruction"] = new
            {
                parts = new object[] { new { text = VisionInstructions } }
            },
            ["contents"] = new object[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = prompt },
                        new
                        {
                            inline_data = new
                            {
                                mime_type = mimeType,
                                data = Convert.ToBase64String(imageBytes)
                            }
                        }
                    }
                }
            },
            ["generationConfig"] = new
            {
                maxOutputTokens = 700,
                responseMimeType = "application/json"
            }
        };

        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(requestedModel)}:generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("x-goog-api-key", gemini.ApiKey.Trim());
        request.Content = JsonContent.Create(payload);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return await MapGeminiHttpErrorAsync(response, requestedModel, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var answer = GeminiResponseReader.Read(json, out var model, out var usage);
            AiResult result = string.IsNullOrWhiteSpace(answer)
                ? new(null, "AI chưa đọc được nội dung từ ảnh. Vui lòng chụp rõ hơn rồi thử lại.", 502)
                : new(answer, null);
            return result with { Model = model ?? requestedModel, Usage = usage };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "Google Gemini phản hồi quá lâu khi đọc ảnh. Vui lòng thử lại.", 504);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Gemini network connection failed during image extraction");
            return new(null, "Không kết nối được Google Gemini. Vui lòng kiểm tra Internet của máy chủ rồi thử lại.", 502);
        }
        catch (JsonException)
        {
            logger.LogWarning("Gemini returned an unreadable response during image extraction");
            return new(null, "Phản hồi từ Google Gemini không hợp lệ. Vui lòng thử lại sau.", 502);
        }
    }
}

public static class GeminiResponseReader
{
    public static string? Read(string json) => Read(json, out _, out _);

    public static string? Read(string json, out string? model, out AiTokenUsage? usage)
    {
        var text = ReadChunk(json, out model, out usage);
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    public static string? ReadChunk(string json, out string? model, out AiTokenUsage? usage)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        model = null;
        usage = null;
        if (root.ValueKind != JsonValueKind.Object) return null;

        if (root.TryGetProperty("modelVersion", out var mv) && mv.ValueKind == JsonValueKind.String)
            model = mv.GetString();

        if (root.TryGetProperty("usageMetadata", out var um) && um.ValueKind == JsonValueKind.Object)
        {
            var promptTokens = ReadTokenCount(um, "promptTokenCount");
            var outputTokens = ReadTokenCount(um, "candidatesTokenCount");
            var totalTokens = ReadTokenCount(um, "totalTokenCount");
            if (promptTokens.HasValue || outputTokens.HasValue || totalTokens.HasValue)
                usage = new(promptTokens, outputTokens, totalTokens);
        }

        if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array)
            return null;

        var parts = new List<string>();
        foreach (var candidate in candidates.EnumerateArray())
        {
            if (!candidate.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Object) continue;
            if (!content.TryGetProperty("parts", out var partList) || partList.ValueKind != JsonValueKind.Array) continue;
            foreach (var part in partList.EnumerateArray())
            {
                if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True)
                    continue;
                if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    parts.Add(text.GetString() ?? "");
            }
            if (parts.Count > 0) break;
        }

        return parts.Count == 0 ? null : string.Concat(parts);
    }

    private static int? ReadTokenCount(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var count) && count >= 0 ? count : null;
}
