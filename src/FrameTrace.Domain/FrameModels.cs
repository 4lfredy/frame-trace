namespace FrameTrace.Domain;

/// <summary>One presented frame as reported by PresentMon (or a synthetic source).</summary>
public sealed record FrameSample
{
    public double TimeSeconds { get; init; }
    public double FrameTimeMs { get; init; }
    public double? DisplayedFrameTimeMs { get; init; }
    public double? GpuBusyMs { get; init; }
    public double? GpuTimeMs { get; init; }
    public double? CpuBusyMs { get; init; }
    public bool Dropped { get; init; }
    public int ProcessId { get; init; }
    public string Application { get; init; } = "";
}

/// <summary>Down-sampled per-second frame series used for charts, persistence and reports.</summary>
public sealed record FrameSeriesPoint
{
    public double TimeSeconds { get; init; }
    public double AverageFrameTimeMs { get; init; }
    public double MaxFrameTimeMs { get; init; }
    public double Fps { get; init; }
    public int FrameCount { get; init; }
}

/// <summary>Aggregate frame-time statistics for a capture. All values are derived from measured frames only.</summary>
public sealed record FrameTimeStats
{
    public int FrameCount { get; init; }
    public double DurationSeconds { get; init; }
    public double AverageFps { get; init; }
    public double AverageFrameTimeMs { get; init; }
    public double MedianFrameTimeMs { get; init; }
    public double P95FrameTimeMs { get; init; }
    public double P99FrameTimeMs { get; init; }
    public double OnePercentLowFps { get; init; }
    public double MinFrameTimeMs { get; init; }
    public double MaxFrameTimeMs { get; init; }
    public int SlowFrameCount { get; init; }
    public double SlowFramePercent { get; init; }
    public double SlowFrameThresholdMs { get; init; }
    public int StutterEventCount { get; init; }
    public double StutterFrequencyPerMinute { get; init; }
    public double PacingConsistencyPercent { get; init; }
    public double DroppedFramePercent { get; init; }
}

/// <summary>Options that control how frame times and stutters are classified. Defaults are documented in docs/ARCHITECTURE.md.</summary>
public sealed record FrameAnalysisOptions
{
    /// <summary>A frame is "slow" when it exceeds max(SlowFrameThresholdMs, SlowFrameRatio * median).</summary>
    public double SlowFrameRatio { get; init; } = 2.0;
    public double SlowFrameThresholdMs { get; init; } = 0.0;

    /// <summary>A frame is a spike when it exceeds max(StutterThresholdRatio * rolling median, MinSpikeMs).</summary>
    public double StutterThresholdRatio { get; init; } = 2.0;
    public double MinSpikeMs { get; init; } = 6.0;

    /// <summary>Robust z-score (modified z-score using MAD) required in addition to the ratio test.</summary>
    public double StutterRobustZ { get; init; } = 3.5;

    /// <summary>Rolling window (frames) used to estimate the local baseline.</summary>
    public int RollingWindowFrames { get; init; } = 120;

    /// <summary>Consecutive spikes at or above this count are classified as repeated spikes.</summary>
    public int RepeatedSpikeCount { get; init; } = 3;

    /// <summary>An event lasting at least this long is classified as a long freeze.</summary>
    public double LongFreezeMs { get; init; } = 250.0;

    /// <summary>If more than this fraction of frames in a 5 second window are spikes, pacing is unstable.</summary>
    public double PacingInstabilitySpikeFraction { get; init; } = 0.05;

    /// <summary>A sustained shift of the rolling median above this ratio of the initial baseline is a degradation.</summary>
    public double DegradationRatio { get; init; } = 1.25;
}

/// <summary>A detected stutter event with the telemetry context at the time it occurred.</summary>
public sealed record StutterEvent
{
    public int Index { get; init; }
    public double StartTimeSeconds { get; init; }
    public double DurationSeconds { get; init; }
    public double PeakFrameTimeMs { get; init; }
    public double BaselineFrameTimeMs { get; init; }
    public double SeverityRatio { get; init; }
    public int SpikeFrameCount { get; init; }
    public StutterKind Kind { get; init; }
    public double? CpuPercentAtEvent { get; init; }
    public double? GpuPercentAtEvent { get; init; }
    public double? CpuTempAtEvent { get; init; }
    public double? GpuTempAtEvent { get; init; }
    public double? RamUsedPercentAtEvent { get; init; }
    public double? CpuClockAtEventMhz { get; init; }
    public double? GpuClockAtEventMhz { get; init; }
}
