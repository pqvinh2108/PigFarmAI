using PigFarmAI.Web.Services;
var day = new DateTime(2026, 11, 1, 8, 0, 0);
var checks = new (string Name, bool Expected, StockMovement[] Movements)[]
{
    ("Opening then daily mortality", true, [new(day, 100), new(day.AddDays(1), -2)]),
    ("Mortality before opening on the same date", false, [new(day, 100), new(day.AddMinutes(-1), -1)]),
    ("Combined reductions exceed stock", false, [new(day, 10), new(day.AddDays(1), -6), new(day.AddDays(1), -6)]),
    ("Late entry creates an intermediate negative balance", false, [new(day, 10), new(day.AddDays(1), -11), new(day.AddDays(2), 5)]),
    ("Zero mortality check does not reduce stock", true, [new(day, 100), new(day.AddDays(1), 0)]),
    ("Exact depletion is permitted", true, [new(day, 10), new(day.AddDays(1), -10)]),
    ("Input order does not affect effective timeline", true, [new(day.AddDays(1), -2), new(day, 10)])
};
foreach (var check in checks)
{
    var actual = StockTimeline.IsNonNegative(check.Movements);
    if (actual != check.Expected) throw new Exception($"FAIL: {check.Name}");
    Console.WriteLine($"PASS: {check.Name}");
}
Console.WriteLine($"All {checks.Length} stock timeline checks passed.");
await OpenAiChecks.RunAsync();

static class OpenAiChecks
{
    public static async Task RunAsync()
    {
        const string success = """{"status":"completed","output":[{"type":"reasoning","summary":[]},{"type":"message","content":[{"type":"output_text","text":"Xin chào"},{"type":"output_text","text":"Bạn cần hỗ trợ gì?"}]}]}""";
        Check(OpenAiResponseReader.Read(success) == "Xin chào\nBạn cần hỗ trợ gì?", "Parses text messages and ignores reasoning items");
        Check(OpenAiResponseReader.Read("""{"status":"incomplete","output":[]}""") == null, "Incomplete output is not presented as success");
        Check(OpenAiResponseReader.Read("""{"status":"completed","output":[{"type":"message","content":[{"type":"refusal","refusal":"Không thể hỗ trợ yêu cầu này."}]}]}""") == "Không thể hỗ trợ yêu cầu này.", "Refusal is displayed as text");
        var handler = new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, success);
        var missing = Create(handler, "");
        var unavailable = await missing.AskAsync("Xin chào", [], default);
        Check(unavailable.StatusCode == 503 && handler.Calls == 0, "Missing key does not call provider");
        var service = Create(handler, "test-key-not-real");
        var reply = await service.AskAsync("Câu hỏi kiểm tra", [new AiTurn("user", "Lượt trước")], default);
        Check(reply.Answer != null && reply.StatusCode == 200, "Successful provider response reaches caller");
        using (var body = System.Text.Json.JsonDocument.Parse(handler.Body!))
        {
            Check(handler.Endpoint == "https://api.openai.com/v1/responses" && handler.Authorization == "Bearer test-key-not-real" &&
                body.RootElement.GetProperty("store").GetBoolean() == false && body.RootElement.GetProperty("input").GetArrayLength() == 2,
                "Uses Responses endpoint, backend bearer key, stateless storage and supplied turns");
        }
        foreach (var status in new[] { System.Net.HttpStatusCode.Unauthorized, System.Net.HttpStatusCode.TooManyRequests, System.Net.HttpStatusCode.InternalServerError })
        {
            var failure = await Create(new FakeOpenAiHandler(status, "upstream-private-error"), "test-key-not-real").AskAsync("test", [], default);
            Check(failure.Answer == null && failure.Error != null && !failure.Error.Contains("upstream-private-error"), $"Provider HTTP {(int)status} maps to a safe error");
        }
        var invalid = await Create(new FakeOpenAiHandler(System.Net.HttpStatusCode.OK, "not-json"), "test-key-not-real").AskAsync("test", [], default);
        Check(invalid.StatusCode == 502 && invalid.Answer == null, "Malformed response is handled");
        Console.WriteLine("All OpenAI adapter checks passed (fake HTTP transport; no external API calls).");
    }
    private static OpenAiChatService Create(FakeOpenAiHandler handler, string key) => new(new HttpClient(handler),
        Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = key }),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatService>.Instance);
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        Console.WriteLine("PASS: " + name);
    }
}

sealed class FakeOpenAiHandler(System.Net.HttpStatusCode status, string json) : HttpMessageHandler
{
    public int Calls { get; private set; }
    public string? Endpoint { get; private set; }
    public string? Authorization { get; private set; }
    public string? Body { get; private set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        Endpoint = request.RequestUri?.ToString();
        Authorization = request.Headers.Authorization?.ToString();
        Body = await request.Content!.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(status) { Content = new StringContent(json) };
    }
}