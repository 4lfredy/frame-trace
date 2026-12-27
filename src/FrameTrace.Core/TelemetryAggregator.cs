using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>Aggregates telemetry samples. Null sensors stay null in the summary (never replaced with zero).</summary>
public static class TelemetryAggregator
{
    public static TelemetrySummary Summarize(IReadOnlyList<TelemetrySample> samples)
    {
        if (samples.Count == 0) return new TelemetrySummary();
        var ordered = samples.OrderBy(s => s.Timestamp).ToList();
        double duration = (ordered[^1].Timestamp - ordered[0].Timestamp).TotalSeconds;

        return new TelemetrySummary
        {
            SampleCount = ordered.Count,
            DurationSeconds = Math.Round(Math.Max(0, duration), 2),

            CpuAvgPercent = Avg(ordered.Select(s => s.CpuTotalPercent)),
            CpuMaxPercent = Max(ordered.Select(s => s.CpuTotalPercent)),
            CpuMaxCorePercent = Max(ordered.Select(s => s.CpuMaxCorePercent)),
            CpuAvgFrequencyMhz = Avg(ordered.Select(s => s.CpuFrequencyMhz)),
            CpuMinFrequencyMhz = Min(ordered.Select(s => s.CpuFrequencyMhz)),
            CpuMaxTemperatureC = Max(ordered.Select(s => s.CpuTemperatureC)),
            CpuAvgTemperatureC = Avg(ordered.Select(s => s.CpuTemperatureC)),
            CpuMaxPackagePowerW = Max(ordered.Select(s => s.CpuPackagePowerW)),

            GpuAvgPercent = Avg(ordered.Select(s => s.GpuUtilizationPercent)),
            GpuMaxPercent = Max(ordered.Select(s => s.GpuUtilizationPercent)),
            GpuMaxTemperatureC = Max(ordered.Select(s => s.GpuTemperatureC)),
            GpuAvgTemperatureC = Avg(ordered.Select(s => s.GpuTemperatureC)),
            GpuAvgCoreClockMhz = Avg(ordered.Select(s => s.GpuCoreClockMhz)),
            GpuMinCoreClockMhz = Min(ordered.Select(s => s.GpuCoreClockMhz)),
            GpuMaxPowerW = Max(ordered.Select(s => s.GpuPowerW)),
            GpuMemoryUsedMaxMb = Max(ordered.Select(s => s.GpuMemoryUsedMb)),
            GpuMemoryTotalMb = Max(ordered.Select(s => s.GpuMemoryTotalMb)),

            RamAvgUsedPercent = Avg(ordered.Select(s => s.RamUsedPercent)),
            RamMaxUsedPercent = Max(ordered.Select(s => s.RamUsedPercent)),
            RamMinAvailableMb = Min(ordered.Select(s => s.RamAvailableMb)),
            CommitMaxUsedPercent = Max(ordered.Select(s => s.CommitUsedPercent)),

            DiskMaxActivePercent = Max(ordered.Select(s => s.DiskActivePercent)),
            DiskAvgReadMBps = Avg(ordered.Select(s => s.DiskReadMBps)),
            DiskAvgWriteMBps = Avg(ordered.Select(s => s.DiskWriteMBps)),

            NetworkAvgRxKbps = Avg(ordered.Select(s => s.NetworkRxKbps)),
            NetworkAvgTxKbps = Avg(ordered.Select(s => s.NetworkTxKbps)),

            ProcessAvgCpuPercent = Avg(ordered.Select(s => s.ProcessCpuPercent)),
            ProcessMaxWorkingSetMb = Max(ordered.Select(s => s.ProcessWorkingSetMb)),
        };
    }

    private static double? Avg(IEnumerable<double?> values)
    {
        var list = values.Where(v => v.HasValue && double.IsFinite(v.Value)).Select(v => v!.Value).ToList();
        return list.Count == 0 ? null : Math.Round(list.Average(), 2);
    }

    private static double? Max(IEnumerable<double?> values)
    {
        var list = values.Where(v => v.HasValue && double.IsFinite(v.Value)).Select(v => v!.Value).ToList();
        return list.Count == 0 ? null : Math.Round(list.Max(), 2);
    }

    private static double? Min(IEnumerable<double?> values)
    {
        var list = values.Where(v => v.HasValue && double.IsFinite(v.Value)).Select(v => v!.Value).ToList();
        return list.Count == 0 ? null : Math.Round(list.Min(), 2);
    }

    /// <summary>Average of a metric inside a time window relative to capture start, or null when no samples exist.</summary>
    public static double? AverageInWindow(IReadOnlyList<TelemetrySample> samples, DateTimeOffset captureStart, double fromSeconds, double toSeconds, Func<TelemetrySample, double?> selector)
    {
        var list = new List<double>();
        foreach (var s in samples)
        {
            double t = (s.Timestamp - captureStart).TotalSeconds;
            if (t < fromSeconds || t > toSeconds) continue;
            var v = selector(s);
            if (v.HasValue && double.IsFinite(v.Value)) list.Add(v.Value);
        }
        return list.Count == 0 ? null : list.Average();
    }
}
