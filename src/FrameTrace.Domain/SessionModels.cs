namespace FrameTrace.Domain;

/// <summary>A complete, persisted capture: metadata, measured series, statistics, stutters and the diagnostic report.</summary>
public sealed record CaptureSession
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string GameName { get; init; } = "";
    public string ProcessName { get; init; } = "";
    public int ProcessId { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset EndedAt { get; init; }
    public double DurationSeconds { get; init; }
    public CaptureMode Mode { get; init; }
    public bool IsSynthetic { get; init; }
    public string Notes { get; init; } = "";
    public FrameTimeStats FrameStats { get; init; } = new();
    public TelemetrySummary Telemetry { get; init; } = new();
    public List<StutterEvent> StutterEvents { get; init; } = new();
    public DiagnosticReport Report { get; init; } = new();
    public HardwareInfo Hardware { get; init; } = new();
    public List<FrameSeriesPoint> FrameSeries { get; init; } = new();
    public double HistogramBucketMs { get; init; }
    public List<double> HistogramCounts { get; init; } = new();
    public List<TelemetrySample> TelemetrySeries { get; init; } = new();
    public NetworkDiagnosticsResult? Network { get; init; }
    public string? RawCsvPath { get; init; }
}

/// <summary>Before/after comparison of two sessions. Deltas are candidate minus baseline.</summary>
public sealed record BaselineComparison
{
    public Guid BaselineId { get; init; }
    public Guid CandidateId { get; init; }
    public string BaselineName { get; init; } = "";
    public string CandidateName { get; init; } = "";
    public double? AvgFpsDeltaPercent { get; init; }
    public double? OnePercentLowDeltaPercent { get; init; }
    public double? P95DeltaMs { get; init; }
    public double? P99DeltaMs { get; init; }
    public int StutterDelta { get; init; }
    public double? CpuAvgDeltaPercent { get; init; }
    public double? GpuAvgDeltaPercent { get; init; }
    public double? RamAvgDeltaPercent { get; init; }
    public double? CpuTempDeltaC { get; init; }
    public double? GpuTempDeltaC { get; init; }
    public List<string> Warnings { get; init; } = new();
    public bool IsComparable { get; init; }
    public string VerdictKey { get; init; } = "";
}

/// <summary>One message of the optional AI explanation conversation, stored locally.</summary>
public sealed record AiMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? SessionId { get; init; }
    public AiRole Role { get; init; }
    public string Content { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public string Provider { get; init; } = "";
    public string Model { get; init; } = "";
    public bool IsRemote { get; init; }
}

/// <summary>Output of the AI explanation layer (remote provider or deterministic local fallback).</summary>
public sealed record AiExplanationResult
{
    public string Text { get; init; } = "";
    public string Provider { get; init; } = "";
    public string Model { get; init; } = "";
    public bool IsRemote { get; init; }
    public bool FallbackUsed { get; init; }
    public string? FallbackReasonKey { get; init; }
}
