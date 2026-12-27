using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FrameTrace.Domain;

namespace FrameTrace.AI;

/// <summary>
/// Minimal OpenAI-compatible chat-completions client. The API key is supplied per call from the DPAPI store
/// and is never logged or persisted by this class. Only the structured diagnostic summary is transmitted.
/// </summary>
public sealed class OpenAiCompatibleProvider : IAiProvider
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _model;
    private readonly Func<string?> _apiKeyProvider;

    public string Name => "openai-compatible";

    public OpenAiCompatibleProvider(HttpClient http, string baseUrl, string model, Func<string?> apiKeyProvider)
    {
        _http = http;
        _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://api.openai.com/v1" : baseUrl.Trim();
        _model = string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model.Trim();
        _apiKeyProvider = apiKeyProvider;
    }

    public async Task<AiExplanationResult> ExplainAsync(AiExplanationRequest request, CancellationToken ct = default)
    {
        string? key = _apiKeyProvider();
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("No API key is configured.");

        string url = _baseUrl.TrimEnd('/') + "/chat/completions";
        var payload = new
        {
            model = _model,
            temperature = 0.2,
            max_tokens = 1400,
            messages = new object[]
            {
                new { role = "system", content = request.SystemPrompt },
                new { role = "user", content = request.UserPrompt },
            },
        };
        using var msg = new HttpRequestMessage(HttpMethod.Post, url);
        msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        msg.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var resp = await _http.SendAsync(msg, ct).ConfigureAwait(false);
        string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"AI service returned HTTP {(int)resp.StatusCode}.");

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        string text = "";
        if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
        {
            var first = choices[0];
            if (first.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
                text = content.GetString() ?? "";
        }
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("AI service returned an empty response.");

        return new AiExplanationResult
        {
            Text = text.Trim(),
            Provider = Name,
            Model = _model,
            IsRemote = true,
            FallbackUsed = false,
        };
    }
}
