namespace FrameTrace.Domain;

/// <summary>A single piece of evidence. <see cref="Key"/> is a localization key; <see cref="Args"/> are its parameters.</summary>
public sealed record EvidenceItem
{
    public string Key { get; init; } = "";
    public Dictionary<string, object?> Args { get; init; } = new();

    public static EvidenceItem Of(string key, params (string Name, object? Value)[] args)
    {
        var d = new Dictionary<string, object?>();
        foreach (var (name, value) in args) d[name] = value;
        return new EvidenceItem { Key = key, Args = d };
    }
}

/// <summary>
/// One diagnostic conclusion. Every finding states what was observed, what is suspected, what supports it,
/// what contradicts it, what is missing, and how the user can verify or reject the hypothesis.
/// </summary>
public sealed record DiagnosticFinding
{
    public string Id { get; init; } = "";
    public FindingCategory Category { get; init; }
    public Severity Severity { get; init; }
    public ConfidenceLevel Confidence { get; init; }

    public string TitleKey { get; init; } = "";
    public string DescriptionKey { get; init; } = "";
    public string SuspectedCauseKey { get; init; } = "";
    public string? RecommendedActionKey { get; init; }
    public string? NextTestKey { get; init; }
    public string? VerificationKey { get; init; }

    public Dictionary<string, object?> Args { get; init; } = new();
    public List<EvidenceItem> SupportingEvidence { get; init; } = new();
    public List<EvidenceItem> ContradictingEvidence { get; init; } = new();
    public List<string> MissingMeasurements { get; init; } = new();

    public double? StartTimeSeconds { get; init; }
    public double? EndTimeSeconds { get; init; }
}

/// <summary>A safe, evidence-linked recommendation. FRAME TRACE never applies system changes automatically.</summary>
public sealed record Recommendation
{
    public string Id { get; init; } = "";
    public FindingCategory Category { get; init; }
    public Severity Priority { get; init; }
    public string TitleKey { get; init; } = "";
    public string WhyKey { get; init; } = "";
    public string CheckKey { get; init; } = "";
    public string ConfirmationKey { get; init; } = "";
    public List<string> EvidenceKeys { get; init; } = new();
}

/// <summary>The complete deterministic diagnostic output for one capture.</summary>
public sealed record DiagnosticReport
{
    public DateTimeOffset GeneratedAt { get; init; }
    public SystemStatus Status { get; init; }
    public string StatusKey { get; init; } = "";
    public string SummaryKey { get; init; } = "";
    public Dictionary<string, object?> SummaryArgs { get; init; } = new();
    public List<DiagnosticFinding> Findings { get; init; } = new();
    public List<Recommendation> Recommendations { get; init; } = new();
    public List<string> Limitations { get; init; } = new();
    public FrameTimeStats? FrameStats { get; init; }
    public TelemetrySummary? Telemetry { get; init; }
}

/// <summary>All measured inputs the diagnostic engine is allowed to reason about.</summary>
public sealed record DiagnosticInput
{
    public FrameTimeStats FrameStats { get; init; } = new();
    public IReadOnlyList<FrameSample> Frames { get; init; } = Array.Empty<FrameSample>();
    public IReadOnlyList<StutterEvent> Stutters { get; init; } = Array.Empty<StutterEvent>();
    public IReadOnlyList<TelemetrySample> Telemetry { get; init; } = Array.Empty<TelemetrySample>();
    public TelemetrySummary TelemetrySummary { get; init; } = new();
    public HardwareInfo Hardware { get; init; } = new();
    public NetworkDiagnosticsResult? Network { get; init; }
    public FrameAnalysisOptions Options { get; init; } = new();
    public DateTimeOffset? CaptureStart { get; init; }
    public bool IsSynthetic { get; init; }
    public bool IsElevated { get; init; } = true;
}
