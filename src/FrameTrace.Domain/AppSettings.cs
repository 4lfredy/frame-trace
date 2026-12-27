namespace FrameTrace.Domain;

/// <summary>User settings persisted as JSON in %LOCALAPPDATA%\FrameTrace\settings.json. Secrets are never stored here.</summary>
public sealed record AppSettings
{
    public Language Language { get; init; } = Language.Persian;

    // Telemetry / capture
    public int HardwareSampleIntervalMs { get; init; } = 1000;
    public int DefaultCaptureDurationSeconds { get; init; } = 60;
    public int MinCaptureDurationSeconds { get; init; } = 5;
    public int MaxCaptureDurationSeconds { get; init; } = 1800;

    // Stutter detection thresholds
    public double StutterThresholdRatio { get; init; } = 2.0;
    public double MinSpikeMs { get; init; } = 6.0;
    public double StutterRobustZ { get; init; } = 3.5;
    public double SlowFrameRatio { get; init; } = 2.0;
    public double SlowFrameThresholdMs { get; init; } = 0.0;
    public double LongFreezeMs { get; init; } = 250.0;
    public int RepeatedSpikeCount { get; init; } = 3;

    // PresentMon
    public string PresentMonPath { get; init; } = "";
    public bool KeepRawCsv { get; init; } = false;

    // Network diagnostics
    public string NetworkEndpoint { get; init; } = "1.1.1.1";
    public int NetworkPingCount { get; init; } = 20;
    public int NetworkPingIntervalMs { get; init; } = 250;

    // AI (optional). The API key is stored separately with Windows DPAPI.
    public bool AiEnabled { get; init; } = false;
    public bool AiConsentGiven { get; init; } = false;
    public string AiBaseUrl { get; init; } = "https://api.openai.com/v1";
    public string AiModel { get; init; } = "gpt-4o-mini";

    public FrameAnalysisOptions ToAnalysisOptions() => new()
    {
        SlowFrameRatio = SlowFrameRatio,
        SlowFrameThresholdMs = SlowFrameThresholdMs,
        StutterThresholdRatio = StutterThresholdRatio,
        MinSpikeMs = MinSpikeMs,
        StutterRobustZ = StutterRobustZ,
        LongFreezeMs = LongFreezeMs,
        RepeatedSpikeCount = RepeatedSpikeCount,
    };
}
