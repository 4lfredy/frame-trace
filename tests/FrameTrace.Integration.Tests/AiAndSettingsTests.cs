using System.Net;
using System.Text;
using System.Text.Json;
using FrameTrace.AI;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Persistence;

namespace FrameTrace.Integration.Tests;

public class AiAndSettingsTests : IDisposable
{
    private readonly string _dir;

    public AiAndSettingsTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "frametrace-ai-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* ignore */ }
    }

    private static CaptureSession Session()
    {
        var capture = SyntheticCaptureGenerator.Generate(SyntheticScenario.CpuBoundStutter, 30, seed: 1234);
        return SessionBuilder.Build(new SessionBuildRequest
        {
            Name = "AI test session",
            GameName = capture.GameName,
            ProcessName = capture.ProcessName,
            StartedAt = capture.StartedAt,
            EndedAt = capture.StartedAt.AddSeconds(30),
            Mode = CaptureMode.Synthetic,
            IsSynthetic = true,
            Frames = capture.Frames,
            Telemetry = capture.Telemetry,
            Hardware = new HardwareInfo { CpuName = "Test CPU", GpuName = "Test GPU" },
        });
    }

    [Fact]
    public async Task Disabled_ReturnsLocalExplanationWithoutNetwork()
    {
        var handler = new RecordingHandler("should not be called");
        var orchestrator = new AiOrchestrator(
            () => new AppSettings { Language = Language.English, AiEnabled = false },
            () => "sk-test-key",
            new HttpClient(handler));

        var result = await orchestrator.ExplainAsync(Session());

        Assert.False(result.IsRemote);
        Assert.True(result.FallbackUsed);
        Assert.Equal(TextKeys.AiReasonDisabled, result.FallbackReasonKey);
        Assert.Equal("local-deterministic", result.Provider);
        Assert.False(string.IsNullOrWhiteSpace(result.Text));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task EnabledWithoutConsent_ReturnsLocalExplanation()
    {
        var handler = new RecordingHandler("nope");
        var orchestrator = new AiOrchestrator(
            () => new AppSettings { Language = Language.Persian, AiEnabled = true, AiConsentGiven = false },
            () => "sk-test-key",
            new HttpClient(handler));

        var result = await orchestrator.ExplainAsync(Session());

        Assert.False(result.IsRemote);
        Assert.Equal(TextKeys.AiReasonNoConsent, result.FallbackReasonKey);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task EnabledWithoutKey_ReturnsLocalExplanation()
    {
        var handler = new RecordingHandler("nope");
        var orchestrator = new AiOrchestrator(
            () => new AppSettings { Language = Language.English, AiEnabled = true, AiConsentGiven = true },
            () => null,
            new HttpClient(handler));

        var result = await orchestrator.ExplainAsync(Session());

        Assert.False(result.IsRemote);
        Assert.Equal(TextKeys.AiReasonNoKey, result.FallbackReasonKey);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task EnabledWithConsentAndKey_CallsProviderAndReturnsRemoteText()
    {
        var handler = new RecordingHandler("Remote explanation from the model.");
        var orchestrator = new AiOrchestrator(
            () => new AppSettings { Language = Language.English, AiEnabled = true, AiConsentGiven = true, AiBaseUrl = "https://example.invalid/v1", AiModel = "test-model" },
            () => "sk-test-key",
            new HttpClient(handler));

        var result = await orchestrator.ExplainAsync(Session());

        Assert.True(result.IsRemote);
        Assert.False(result.FallbackUsed);
        Assert.Equal("Remote explanation from the model.", result.Text);
        Assert.Equal("test-model", result.Model);
        Assert.Equal(1, handler.Calls);
        Assert.Equal("https://example.invalid/v1/chat/completions", handler.LastUri);
        Assert.Equal("Bearer sk-test-key", handler.LastAuthorization);
    }

    [Fact]
    public async Task ProviderError_FallsBackToLocalExplanation()
    {
        var handler = new RecordingHandler("", HttpStatusCode.InternalServerError);
        var orchestrator = new AiOrchestrator(
            () => new AppSettings { Language = Language.English, AiEnabled = true, AiConsentGiven = true },
            () => "sk-test-key",
            new HttpClient(handler));

        var result = await orchestrator.ExplainAsync(Session());

        Assert.False(result.IsRemote);
        Assert.True(result.FallbackUsed);
        Assert.Equal(TextKeys.AiReasonError, result.FallbackReasonKey);
        Assert.False(string.IsNullOrWhiteSpace(result.Text));
    }

    [Fact]
    public void LocalExplanation_ContainsFindingTitlesInBothLanguages()
    {
        var session = Session();
        foreach (var lang in new[] { Language.Persian, Language.English })
        {
            string text = LocalExplanationProvider.Explain(session, lang);
            Assert.False(string.IsNullOrWhiteSpace(text));
            foreach (var finding in session.Report.Findings)
            {
                string title = Localizer.T(finding.TitleKey, lang);
                Assert.Contains(title, text);
            }
        }
    }

    [Fact]
    public void Prompt_ContainsNoPersonalPathsOrUserName()
    {
        var session = Session() with { RawCsvPath = @"C:\Users\someone\AppData\Local\FrameTrace\captures\raw.csv" };
        foreach (var lang in new[] { Language.Persian, Language.English })
        {
            string system = AiPromptBuilder.SystemPrompt(lang);
            string user = AiPromptBuilder.UserPrompt(session, lang);
            string all = system + "\n" + user;

            Assert.DoesNotContain("C:\\Users", all);
            Assert.DoesNotContain("AppData", all);
            Assert.DoesNotContain("raw.csv", all);
            Assert.DoesNotContain(Environment.UserName, all, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("FRAME TRACE", system);
        }
    }

    [Fact]
    public void Prompt_IsStructuredJsonForTheModel()
    {
        string user = AiPromptBuilder.UserPrompt(Session(), Language.English);
        int start = user.IndexOf('{');
        Assert.True(start >= 0);
        using var doc = JsonDocument.Parse(user[start..]);
        Assert.True(doc.RootElement.TryGetProperty("session", out _) || doc.RootElement.TryGetProperty("name", out _) || doc.RootElement.TryGetProperty("findings", out _));
    }

    [Fact]
    public void SettingsStore_RoundtripsAndSanitizes()
    {
        var store = new JsonSettingsStore(_dir);
        var settings = new AppSettings
        {
            Language = Language.English,
            HardwareSampleIntervalMs = 500,
            DefaultCaptureDurationSeconds = 90,
            StutterThresholdRatio = 2.5,
            MinSpikeMs = 8,
            NetworkEndpoint = "8.8.8.8",
            NetworkPingCount = 10,
            AiEnabled = true,
            AiConsentGiven = true,
            AiBaseUrl = "https://api.example.com/v1",
            AiModel = "model-x",
            KeepRawCsv = true,
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(Language.English, loaded.Language);
        Assert.Equal(500, loaded.HardwareSampleIntervalMs);
        Assert.Equal(90, loaded.DefaultCaptureDurationSeconds);
        Assert.Equal(2.5, loaded.StutterThresholdRatio);
        Assert.Equal("8.8.8.8", loaded.NetworkEndpoint);
        Assert.True(loaded.AiEnabled);
        Assert.True(loaded.AiConsentGiven);
        Assert.Equal("https://api.example.com/v1", loaded.AiBaseUrl);
        Assert.Equal("model-x", loaded.AiModel);
        Assert.True(loaded.KeepRawCsv);
    }

    [Fact]
    public void SettingsStore_ClampsOutOfRangeValues()
    {
        var store = new JsonSettingsStore(_dir);
        store.Save(new AppSettings
        {
            HardwareSampleIntervalMs = 1,
            DefaultCaptureDurationSeconds = 999999,
            StutterThresholdRatio = 0.1,
            MinSpikeMs = 0,
            NetworkPingCount = 500,
            NetworkEndpoint = "  ",
            AiBaseUrl = "",
            AiModel = "",
        });

        var loaded = store.Load();

        Assert.Equal(250, loaded.HardwareSampleIntervalMs);
        Assert.Equal(1800, loaded.DefaultCaptureDurationSeconds);
        Assert.Equal(1.2, loaded.StutterThresholdRatio);
        Assert.Equal(1.0, loaded.MinSpikeMs);
        Assert.Equal(100, loaded.NetworkPingCount);
        Assert.Equal("1.1.1.1", loaded.NetworkEndpoint);
        Assert.Equal("https://api.openai.com/v1", loaded.AiBaseUrl);
        Assert.Equal("gpt-4o-mini", loaded.AiModel);
    }

    [Fact]
    public void SettingsStore_CorruptFileFallsBackToDefaults()
    {
        var store = new JsonSettingsStore(_dir);
        File.WriteAllText(store.FilePath, "{ not valid json");
        var loaded = store.Load();
        Assert.Equal(Language.Persian, loaded.Language);
        Assert.False(loaded.AiEnabled);
    }

    [Fact]
    public void SettingsStore_ResetDeletesFile()
    {
        var store = new JsonSettingsStore(_dir);
        store.Save(new AppSettings { Language = Language.English });
        Assert.True(File.Exists(store.FilePath));
        store.Reset();
        Assert.False(File.Exists(store.FilePath));
        Assert.Equal(Language.Persian, store.Load().Language);
    }

    [Fact]
    public void SecretStore_EncryptsAndRoundtrips()
    {
        var store = new DpapiSecretStore(_dir);
        Assert.False(store.HasSecret);
        Assert.Null(store.GetSecret());

        store.SetSecret("sk-super-secret-value-123");
        Assert.True(store.HasSecret);
        Assert.Equal("sk-super-secret-value-123", store.GetSecret());

        string raw = File.ReadAllText(Path.Combine(_dir, "secret.dat"));
        Assert.DoesNotContain("sk-super-secret-value-123", raw);

        store.Clear();
        Assert.False(store.HasSecret);
        Assert.Null(store.GetSecret());
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly string _content;
        private readonly HttpStatusCode _status;

        public RecordingHandler(string content, HttpStatusCode status = HttpStatusCode.OK)
        {
            _content = content;
            _status = status;
        }

        public int Calls { get; private set; }
        public string? LastUri { get; private set; }
        public string? LastAuthorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri?.ToString();
            LastAuthorization = request.Headers.Authorization?.ToString();
            string body = JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content = _content } } },
            });
            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
