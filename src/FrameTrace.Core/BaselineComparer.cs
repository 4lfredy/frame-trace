using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>
/// Before/after comparison. Deltas are candidate minus baseline. The comparer refuses to call a change an
/// improvement when the measurements do not support it, and warns when test conditions differ.
/// </summary>
public static class BaselineComparer
{
    public static BaselineComparison Compare(CaptureSession baseline, CaptureSession candidate)
    {
        var warnings = new List<string>();

        string baseProc = string.IsNullOrWhiteSpace(baseline.ProcessName) ? baseline.GameName : baseline.ProcessName;
        string candProc = string.IsNullOrWhiteSpace(candidate.ProcessName) ? candidate.GameName : candidate.ProcessName;
        if (!string.Equals(baseProc, candProc, StringComparison.OrdinalIgnoreCase))
            warnings.Add(TextKeys.WarnDifferentGame);

        if (baseline.IsSynthetic != candidate.IsSynthetic || baseline.Mode != candidate.Mode)
            warnings.Add(TextKeys.WarnDifferentMode);

        if (baseline.Hardware.DisplayWidth > 0 && candidate.Hardware.DisplayWidth > 0 &&
            (baseline.Hardware.DisplayWidth != candidate.Hardware.DisplayWidth || baseline.Hardware.DisplayHeight != candidate.Hardware.DisplayHeight))
            warnings.Add(TextKeys.WarnDifferentResolution);

        if (baseline.Hardware.RefreshRateHz > 0 && candidate.Hardware.RefreshRateHz > 0 &&
            baseline.Hardware.RefreshRateHz != candidate.Hardware.RefreshRateHz)
            warnings.Add(TextKeys.WarnDifferentRefresh);

        if (baseline.DurationSeconds < 15.0 || candidate.DurationSeconds < 15.0)
            warnings.Add(TextKeys.WarnShortDuration);

        double d1 = baseline.DurationSeconds, d2 = candidate.DurationSeconds;
        if (d1 > 0 && d2 > 0 && (Math.Max(d1, d2) / Math.Min(d1, d2)) > 2.0)
            warnings.Add(TextKeys.WarnDurationMismatch);

        bool comparable = !warnings.Contains(TextKeys.WarnDifferentGame) && !warnings.Contains(TextKeys.WarnDifferentMode);

        double? fpsDelta = PercentDelta(baseline.FrameStats.AverageFps, candidate.FrameStats.AverageFps);
        double? lowDelta = PercentDelta(baseline.FrameStats.OnePercentLowFps, candidate.FrameStats.OnePercentLowFps);

        string verdict;
        if (!comparable) verdict = TextKeys.VerdictNotComparable;
        else if (fpsDelta >= 5.0 && (lowDelta == null || lowDelta >= -5.0)) verdict = TextKeys.VerdictImproved;
        else if (fpsDelta <= -5.0 || (lowDelta != null && lowDelta <= -10.0)) verdict = TextKeys.VerdictRegressed;
        else verdict = TextKeys.VerdictNoChange;

        return new BaselineComparison
        {
            BaselineId = baseline.Id,
            CandidateId = candidate.Id,
            BaselineName = baseline.Name,
            CandidateName = candidate.Name,
            AvgFpsDeltaPercent = fpsDelta,
            OnePercentLowDeltaPercent = lowDelta,
            P95DeltaMs = Delta(baseline.FrameStats.P95FrameTimeMs, candidate.FrameStats.P95FrameTimeMs),
            P99DeltaMs = Delta(baseline.FrameStats.P99FrameTimeMs, candidate.FrameStats.P99FrameTimeMs),
            StutterDelta = candidate.FrameStats.StutterEventCount - baseline.FrameStats.StutterEventCount,
            CpuAvgDeltaPercent = Delta(baseline.Telemetry.CpuAvgPercent, candidate.Telemetry.CpuAvgPercent),
            GpuAvgDeltaPercent = Delta(baseline.Telemetry.GpuAvgPercent, candidate.Telemetry.GpuAvgPercent),
            RamAvgDeltaPercent = Delta(baseline.Telemetry.RamAvgUsedPercent, candidate.Telemetry.RamAvgUsedPercent),
            CpuTempDeltaC = Delta(baseline.Telemetry.CpuMaxTemperatureC, candidate.Telemetry.CpuMaxTemperatureC),
            GpuTempDeltaC = Delta(baseline.Telemetry.GpuMaxTemperatureC, candidate.Telemetry.GpuMaxTemperatureC),
            Warnings = warnings,
            IsComparable = comparable,
            VerdictKey = verdict,
        };
    }

    private static double? PercentDelta(double baseline, double candidate)
    {
        if (baseline <= 0 || candidate <= 0) return null;
        return Math.Round((candidate - baseline) / baseline * 100.0, 2);
    }

    private static double? Delta(double? baseline, double? candidate)
    {
        if (!baseline.HasValue || !candidate.HasValue) return null;
        return Math.Round(candidate.Value - baseline.Value, 2);
    }
}
