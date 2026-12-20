using System.Net.Http.Json;
using System.Text.Json;
using Library.Modules.AI.Features.Chat;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Library.Modules.AI.Services;

public interface IGeminiChatService
{
    Task<ChatResponse> GenerateReplyAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<ChatMessageDto> history,
        int? accountId,
        CancellationToken ct);
}

/// <summary>
/// Gọi Google Gemini AI Studio REST API (generateContent) hỗ trợ Function Calling (Tool Calling)
/// mà không cần thêm dependency nặng, tối ưu cho VPS RAM thấp.
/// </summary>
public sealed class GeminiChatService : IGeminiChatService
{
    private const int MaxToolRounds = 4;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly LibraryAssistantTools _tools;
    private readonly ILogger<GeminiChatService> _logger;

    public GeminiChatService(
        HttpClient http,
        IConfiguration config,
        LibraryAssistantTools tools,
        ILogger<GeminiChatService> logger)
    {
        _http = http;
        _config = config;
        _tools = tools;
        _logger = logger;
    }

    public async Task<ChatResponse> GenerateReplyAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<ChatMessageDto> history,
        int? accountId,
        CancellationToken ct)
    {
        var apiKey = _config["Gemini:ApiKey"]
            ?? _config["GEMINI_API_KEY"]
            ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Chưa cấu hình GEMINI_API_KEY trên máy chủ.");
        }

        var model = _config["Gemini:Model"]
            ?? _config["GEMINI_MODEL"]
            ?? Environment.GetEnvironmentVariable("GEMINI_MODEL")
            ?? "gemini-2.5-flash";

        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model.Trim())}:generateContent";

        var contents = new List<object>();
        foreach (var item in history)
        {
            var role = string.Equals(item.Role, "model", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(item.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                ? "model"
                : "user";

            contents.Add(new
            {
                role,
                parts = new object[] { new { text = item.Text } }
            });
        }

        contents.Add(new
        {
            role = "user",
            parts = new object[] { new { text = userMessage } }
        });

        var toolDeclarations = LibraryAssistantTools.GetToolDeclarations(accountId.HasValue);
        var toolsUsed = new List<string>();

        for (var round = 0; round < MaxToolRounds; round++)
        {
            var payload = new
            {
                systemInstruction = new
                {
                    parts = new object[] { new { text = systemPrompt } }
                },
                contents,
                tools = new object[]
                {
                    new { functionDeclarations = toolDeclarations }
                },
                generationConfig = new
                {
                    temperature = 0.3,
                    maxOutputTokens = 1024
                }
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
            req.Headers.Add("x-goog-api-key", apiKey.Trim());
            req.Content = JsonContent.Create(payload, options: JsonOptions);

            using var resp = await _http.SendAsync(req, ct);
            var rawJson = await resp.Content.ReadAsStringAsync(ct);

            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Gemini API trả về mã lỗi {StatusCode}: {Body}", (int)resp.StatusCode, rawJson);
                throw new InvalidOperationException("Dịch vụ AI tạm thời không phản hồi. Vui lòng thử lại sau.");
            }

            using var doc = JsonDocument.Parse(rawJson);
            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
            {
                return new ChatResponse("Xin lỗi, mình chưa thể tạo câu trả lời cho yêu cầu này.", toolsUsed);
            }

            var candidate = candidates[0];
            if (!candidate.TryGetProperty("content", out var contentEl) ||
                !contentEl.TryGetProperty("parts", out var partsEl))
            {
                return new ChatResponse("Xin lỗi, mình chưa nhận được nội dung phản hồi phù hợp.", toolsUsed);
            }

            var functionCalls = new List<(string Name, JsonElement Args, JsonElement RawPart)>();
            var textParts = new List<string>();

            foreach (var part in partsEl.EnumerateArray())
            {
                if (part.TryGetProperty("functionCall", out var fc))
                {
                    var name = fc.GetProperty("name").GetString() ?? "";
                    var args = fc.TryGetProperty("args", out var a) ? a.Clone() : JsonDocument.Parse("{}").RootElement;
                    functionCalls.Add((name, args, part.Clone()));
                }
                else if (part.TryGetProperty("text", out var txt))
                {
                    var s = txt.GetString();
                    if (!string.IsNullOrWhiteSpace(s))
                        textParts.Add(s);
                }
            }

            if (functionCalls.Count == 0)
            {
                var reply = textParts.Count > 0
                    ? string.Join("\n", textParts).Trim()
                    : "Xin lỗi, mình chưa có thông tin để trả lời câu hỏi này.";
                return new ChatResponse(reply, toolsUsed.Distinct().ToList());
            }

            // Đưa lượt gọi hàm của model vào contents
            contents.Add(JsonSerializer.Deserialize<JsonElement>(contentEl.GetRawText()));

            // Thực thi từng tool qua MediatR và trả functionResponse về cho Gemini
            var responseParts = new List<object>();
            foreach (var (name, args, _) in functionCalls)
            {
                toolsUsed.Add(name);
                object toolResult;
                try
                {
                    toolResult = await _tools.ExecuteAsync(name, args, accountId, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi khi thực thi AI tool {ToolName}", name);
                    toolResult = new { error = "Không thể truy xuất dữ liệu lúc này." };
                }

                responseParts.Add(new
                {
                    functionResponse = new
                    {
                        name,
                        response = new { result = toolResult }
                    }
                });
            }

            contents.Add(new
            {
                role = "user",
                parts = responseParts
            });
        }

        return new ChatResponse("Yêu cầu cần quá nhiều bước tra cứu. Bạn vui lòng hỏi cụ thể hơn nhé.", toolsUsed.Distinct().ToList());
    }
}

