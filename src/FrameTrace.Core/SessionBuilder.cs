using FrameTrace.Domain;

namespace FrameTrace.Core;

public sealed record SessionBuildRequest
{
    public string Name { get; init; } = "";
    public string GameName { get; init; } = "";
    public string ProcessName { get; init; } = "";
    public int ProcessId { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset EndedAt { get; init; }
    public CaptureMode Mode { get; init; }
    public bool IsSynthetic { get; init; }
    public string Notes { get; init; } = "";
    public IReadOnlyList<FrameSample> Frames { get; init; } = Array.Empty<FrameSample>();
    public IReadOnlyList<TelemetrySample> Telemetry { get; init; } = Array.Empty<TelemetrySample>();
    public HardwareInfo Hardware { get; init; } = new();
    public NetworkDiagnosticsResult? Network { get; init; }
    public FrameAnalysisOptions Options { get; init; } = new();
    public bool IsElevated { get; init; } = true;
    public string? RawCsvPath { get; init; }
}

/// <summary>Runs the full analysis pipeline (frames → stutters → stats → telemetry summary → diagnosis) for one capture.</summary>
public static class SessionBuilder
{
    public static CaptureSession Build(SessionBuildRequest request)
    {
        var frames = request.Frames.OrderBy(f => f.TimeSeconds).ToList();
        var telemetry = request.Telemetry.OrderBy(t => t.Timestamp).ToList();

        var stutters = StutterDetector.Detect(frames, request.Options, telemetry, request.StartedAt);
        var stats = FrameTimeAnalyzer.Analyze(frames, request.Options, stutters.Count);
        var telemetrySummary = TelemetryAggregator.Summarize(telemetry);

        var report = DiagnosticEngine.Diagnose(new DiagnosticInput
        {
            FrameStats = stats,
            Frames = frames,
            Stutters = stutters,
            Telemetry = telemetry,
            TelemetrySummary = telemetrySummary,
            Hardware = request.Hardware,
            Network = request.Network,
            Options = request.Options,
            CaptureStart = request.StartedAt,
            IsSynthetic = request.IsSynthetic,
            IsElevated = request.IsElevated,
        });

        var (bucketMs, histogram) = BuildHistogram(frames);

        return new CaptureSession
        {
            Id = Guid.NewGuid(),
            Name = string.IsNullOrWhiteSpace(request.Name) ? DefaultName(request.GameName, request.StartedAt) : request.Name.Trim(),
            GameName = request.GameName,
            ProcessName = request.ProcessName,
            ProcessId = request.ProcessId,
            StartedAt = request.StartedAt,
            EndedAt = request.EndedAt,
            DurationSeconds = stats.DurationSeconds,
            Mode = request.Mode,
            IsSynthetic = request.IsSynthetic,
            Notes = request.Notes,
            FrameStats = stats,
            Telemetry = telemetrySummary,
            StutterEvents = stutters,
            Report = report,
            Hardware = request.Hardware,
            FrameSeries = FrameTimeAnalyzer.BuildSeries(frames),
            HistogramBucketMs = bucketMs,
            HistogramCounts = histogram,
            TelemetrySeries = telemetry,
            Network = request.Network,
            RawCsvPath = request.RawCsvPath,
        };
    }

    /// <summary>Builds a 24-bucket frame-time histogram (bucket width rounded to 0.25 ms).</summary>
    public static (double bucketMs, List<double> counts) BuildHistogram(IReadOnlyList<FrameSample> frames)
    {
        var counts = new List<double>();
        if (frames.Count == 0) return (1.0, counts);
        double max = frames.Max(f => f.FrameTimeMs);
        double p995 = FrameTimeAnalyzer.Percentile(frames.Select(f => f.FrameTimeMs).OrderBy(x => x).ToList(), 99.5);
        double upper = Math.Max(1.0, Math.Min(max, p995 * 1.25));
        const int buckets = 24;
        double width = Math.Max(0.25, Math.Round(upper / buckets * 4.0) / 4.0);
        counts.AddRange(new double[buckets]);
        foreach (var f in frames)
        {
            int idx = (int)(f.FrameTimeMs / width);
            if (idx >= buckets) idx = buckets - 1;
            if (idx < 0) idx = 0;
            counts[idx]++;
        }
        return (width, counts);
    }

    private static string DefaultName(string game, DateTimeOffset startedAt)
    {
        string g = string.IsNullOrWhiteSpace(game) ? "Capture" : game;
        return $"{g} — {startedAt.LocalDateTime:yyyy-MM-dd HH:mm}";
    }
}
