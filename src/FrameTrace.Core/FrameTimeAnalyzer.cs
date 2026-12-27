using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>
/// Frame-time statistics. Definitions (also documented in docs/ARCHITECTURE.md):
/// - Average FPS = (N - 1) / (t_last - t_first): frame count over measured elapsed time, never an average of instantaneous FPS.
/// - Percentiles (P50/P95/P99) use linear interpolation between order statistics (R-7 / Excel PERCENTILE.INC).
/// - 1% low FPS = 1000 / mean(slowest max(1, floor(0.01 * N)) frame times).
/// - Slow frame = frame time above max(SlowFrameThresholdMs, SlowFrameRatio * median).
/// - Pacing consistency = 100 * (1 - (P99 - P50) / P99), clamped to [0, 100].
/// </summary>
public static class FrameTimeAnalyzer
{
    public static double Percentile(IReadOnlyList<double> sortedAscending, double percentile)
    {
        if (sortedAscending.Count == 0) return 0;
        if (sortedAscending.Count == 1) return sortedAscending[0];
        double p = Math.Clamp(percentile, 0, 100) / 100.0;
        double index = (sortedAscending.Count - 1) * p;
        int lo = (int)Math.Floor(index);
        int hi = (int)Math.Ceiling(index);
        if (lo == hi) return sortedAscending[lo];
        double frac = index - lo;
        return sortedAscending[lo] + (sortedAscending[hi] - sortedAscending[lo]) * frac;
    }

    public static FrameTimeStats Analyze(IReadOnlyList<FrameSample> frames, FrameAnalysisOptions? options = null, int stutterEventCount = 0)
    {
        options ??= new FrameAnalysisOptions();
        if (frames.Count == 0)
        {
            return new FrameTimeStats { StutterEventCount = stutterEventCount };
        }

        var ordered = frames.OrderBy(f => f.TimeSeconds).ToList();
        var times = ordered.Select(f => f.FrameTimeMs).Where(t => t > 0 && double.IsFinite(t)).ToList();
        if (times.Count == 0)
        {
            return new FrameTimeStats { FrameCount = ordered.Count, StutterEventCount = stutterEventCount };
        }

        var sorted = times.OrderBy(t => t).ToList();
        double duration = ordered[^1].TimeSeconds - ordered[0].TimeSeconds;
        double sumMs = times.Sum();
        if (duration <= 0) duration = sumMs / 1000.0;

        double averageFps;
        if (ordered.Count >= 2 && ordered[^1].TimeSeconds > ordered[0].TimeSeconds)
        {
            averageFps = (ordered.Count - 1) / (ordered[^1].TimeSeconds - ordered[0].TimeSeconds);
        }
        else
        {
            averageFps = sumMs > 0 ? times.Count / (sumMs / 1000.0) : 0;
        }

        double median = Percentile(sorted, 50);
        double p95 = Percentile(sorted, 95);
        double p99 = Percentile(sorted, 99);

        int lowCount = Math.Max(1, (int)Math.Floor(times.Count * 0.01));
        double worstAvgMs = sorted.Skip(sorted.Count - lowCount).Take(lowCount).Average();
        double onePercentLowFps = worstAvgMs > 0 ? 1000.0 / worstAvgMs : 0;

        double slowThreshold = options.SlowFrameThresholdMs > 0
            ? options.SlowFrameThresholdMs
            : options.SlowFrameRatio * median;
        int slowCount = times.Count(t => t > slowThreshold);

        double pacing = p99 > 0 ? Math.Clamp(100.0 * (1.0 - (p99 - median) / p99), 0, 100) : 0;
        int dropped = ordered.Count(f => f.Dropped);
        double minutes = duration / 60.0;

        return new FrameTimeStats
        {
            FrameCount = times.Count,
            DurationSeconds = Math.Round(duration, 3),
            AverageFps = Math.Round(averageFps, 2),
            AverageFrameTimeMs = Math.Round(times.Average(), 3),
            MedianFrameTimeMs = Math.Round(median, 3),
            P95FrameTimeMs = Math.Round(p95, 3),
            P99FrameTimeMs = Math.Round(p99, 3),
            OnePercentLowFps = Math.Round(onePercentLowFps, 2),
            MinFrameTimeMs = Math.Round(sorted[0], 3),
            MaxFrameTimeMs = Math.Round(sorted[^1], 3),
            SlowFrameCount = slowCount,
            SlowFramePercent = Math.Round(100.0 * slowCount / times.Count, 2),
            SlowFrameThresholdMs = Math.Round(slowThreshold, 3),
            StutterEventCount = stutterEventCount,
            StutterFrequencyPerMinute = minutes > 0 ? Math.Round(stutterEventCount / minutes, 2) : 0,
            PacingConsistencyPercent = Math.Round(pacing, 1),
            DroppedFramePercent = Math.Round(100.0 * dropped / ordered.Count, 2),
        };
    }

    /// <summary>Down-samples frames into one-second buckets for charts, persistence and reports.</summary>
    public static List<FrameSeriesPoint> BuildSeries(IReadOnlyList<FrameSample> frames)
    {
        var result = new List<FrameSeriesPoint>();
        if (frames.Count == 0) return result;
        double start = frames.Min(f => f.TimeSeconds);
        foreach (var group in frames.GroupBy(f => (int)Math.Floor(f.TimeSeconds - start)).OrderBy(g => g.Key))
        {
            var list = group.ToList();
            double avg = list.Average(f => f.FrameTimeMs);
            double max = list.Max(f => f.FrameTimeMs);
            result.Add(new FrameSeriesPoint
            {
                TimeSeconds = Math.Round(group.Key + 1.0, 2),
                AverageFrameTimeMs = Math.Round(avg, 3),
                MaxFrameTimeMs = Math.Round(max, 3),
                Fps = avg > 0 ? Math.Round(1000.0 / avg, 2) : 0,
                FrameCount = list.Count,
            });
        }
        return result;
    }
}
