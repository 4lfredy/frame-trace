using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.AI;

/// <summary>
/// Orchestrates the optional AI layer. By default (disabled, no consent, no key, or any error) it returns a
/// deterministic local explanation. Remote requests are only made when the user explicitly enabled AI, gave
/// consent and stored an API key. Only the structured diagnostic summary is sent.
/// </summary>
public sealed class AiOrchestrator
{
    private readonly Func<AppSettings> _settingsProvider;
    private readonly Func<string?> _apiKeyProvider;
    private readonly HttpClient _http;

    public AiOrchestrator(Func<AppSettings> settingsProvider, Func<string?> apiKeyProvider, HttpClient? http = null)
    {
        _settingsProvider = settingsProvider;
        _apiKeyProvider = apiKeyProvider;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
    }

    public async Task<AiExplanationResult> ExplainAsync(CaptureSession session, CancellationToken ct = default)
    {
        var settings = _settingsProvider();
        var lang = settings.Language;

        if (!settings.AiEnabled) return Local(session, lang, TextKeys.AiReasonDisabled);
        if (!settings.AiConsentGiven) return Local(session, lang, TextKeys.AiReasonNoConsent);
        string? key = _apiKeyProvider();
        if (string.IsNullOrWhiteSpace(key)) return Local(session, lang, TextKeys.AiReasonNoKey);

        try
        {
            var provider = new OpenAiCompatibleProvider(_http, settings.AiBaseUrl, settings.AiModel, () => key);
            var request = new AiExplanationRequest
            {
                SystemPrompt = AiPromptBuilder.SystemPrompt(lang),
                UserPrompt = AiPromptBuilder.UserPrompt(session, lang),
            };
            var result = await provider.ExplainAsync(request, ct).ConfigureAwait(false);
            return result with { FallbackReasonKey = TextKeys.AiReasonOk };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Local(session, lang, TextKeys.AiReasonError);
        }
    }

    public static AiExplanationResult Local(CaptureSession session, Language language, string reasonKey)
    {
        return new AiExplanationResult
        {
            Text = LocalExplanationProvider.Explain(session, language),
            Provider = "local-deterministic",
            Model = "local",
            IsRemote = false,
            FallbackUsed = true,
            FallbackReasonKey = reasonKey,
        };
    }
}
