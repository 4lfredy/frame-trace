using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>
/// Stutter Detection Engine. A frame is a spike only when it passes three independent tests against a
/// robust rolling baseline (median + MAD): a ratio test, an absolute minimum, and a modified z-score.
/// Consecutive spikes are grouped into events and classified as isolated spike, repeated spikes, long freeze,
/// pacing instability (sliding 5 s window) or sustained performance degradation.
/// </summary>
public static class StutterDetector
{
    public static List<StutterEvent> Detect(
        IReadOnlyList<FrameSample> frames,
        FrameAnalysisOptions? options = null,
        IReadOnlyList<TelemetrySample>? telemetry = null,
        DateTimeOffset? captureStart = null)
    {
        options ??= new FrameAnalysisOptions();
        var events = new List<StutterEvent>();
        if (frames.Count < 10) return events;

        var ordered = frames.OrderBy(f => f.TimeSeconds).ToList();
        int n = ordered.Count;
        double[] ft = ordered.Select(f => f.FrameTimeMs).ToArray();
        double[] t = ordered.Select(f => f.TimeSeconds).ToArray();

        int window = Math.Max(20, options.RollingWindowFrames);
        var isSpike = new bool[n];
        var baseline = new double[n];

        for (int i = 0; i < n; i++)
        {
            int from = Math.Max(0, i - window);
            int count = i - from;
            double[] win;
            if (count >= 10)
            {
                win = new double[count];
                Array.Copy(ft, from, win, 0, count);
            }
            else
            {
                int initial = Math.Min(n, 60);
                win = new double[initial];
                Array.Copy(ft, 0, win, 0, initial);
            }
            double med = Median(win);
            baseline[i] = med;
            double mad = Mad(win, med);
            double sigma = 1.4826 * mad;
            if (sigma <= 1e-6) sigma = Math.Max(0.05 * med, 0.05);
            double z = (ft[i] - med) / sigma;
            isSpike[i] = ft[i] > med * options.StutterThresholdRatio
                         && ft[i] >= options.MinSpikeMs
                         && z >= options.StutterRobustZ;
        }

        // Group consecutive spikes into events.
        int idx = 0;
        while (idx < n)
        {
            if (!isSpike[idx]) { idx++; continue; }
            int start = idx;
            int end = idx;
            while (end + 1 < n && isSpike[end + 1]) end++;
            double durationMs = 0;
            double peak = 0;
            for (int k = start; k <= end; k++)
            {
                durationMs += ft[k];
                if (ft[k] > peak) peak = ft[k];
            }
            double baseMed = baseline[start];
            StutterKind kind;
            if (durationMs >= options.LongFreezeMs) kind = StutterKind.LongFreeze;
            else if (end - start + 1 >= options.RepeatedSpikeCount) kind = StutterKind.RepeatedSpikes;
            else kind = StutterKind.IsolatedSpike;

            events.Add(new StutterEvent
            {
                StartTimeSeconds = Math.Round(t[start], 3),
                DurationSeconds = Math.Round(durationMs / 1000.0, 3),
                PeakFrameTimeMs = Math.Round(peak, 3),
                BaselineFrameTimeMs = Math.Round(baseMed, 3),
                SeverityRatio = baseMed > 0 ? Math.Round(peak / baseMed, 2) : 0,
                SpikeFrameCount = end - start + 1,
                Kind = kind,
            });
            idx = end + 1;
        }

        // Pacing instability: sliding 5 second windows with too many spikes.
        const double winSec = 5.0;
        double total = t[n - 1] - t[0];
        if (total > winSec * 1.5)
        {
            double step = 1.0;
            bool inInstability = false;
            double instStart = 0, instEnd = 0, instPeak = 0, instBase = 0;
            int instSpikes = 0;
            for (double w0 = t[0]; w0 + winSec <= t[n - 1] + 0.001; w0 += step)
            {
                int lo = LowerBound(t, w0);
                int hi = LowerBound(t, w0 + winSec);
                int cnt = hi - lo;
                if (cnt < 10) continue;
                int spikes = 0;
                double peak = 0;
                for (int k = lo; k < hi; k++)
                {
                    if (isSpike[k]) spikes++;
                    if (ft[k] > peak) peak = ft[k];
                }
                double frac = (double)spikes / cnt;
                if (frac > options.PacingInstabilitySpikeFraction)
                {
                    if (!inInstability)
                    {
                        inInstability = true;
                        instStart = w0;
                        instPeak = peak;
                        instBase = baseline[lo];
                        instSpikes = spikes;
                    }
                    instEnd = w0 + winSec;
                    if (peak > instPeak) instPeak = peak;
                    if (spikes > instSpikes) instSpikes = spikes;
                }
                else if (inInstability)
                {
                    events.Add(new StutterEvent
                    {
                        StartTimeSeconds = Math.Round(instStart, 3),
                        DurationSeconds = Math.Round(instEnd - instStart, 3),
                        PeakFrameTimeMs = Math.Round(instPeak, 3),
                        BaselineFrameTimeMs = Math.Round(instBase, 3),
                        SeverityRatio = instBase > 0 ? Math.Round(instPeak / instBase, 2) : 0,
                        SpikeFrameCount = instSpikes,
                        Kind = StutterKind.PacingInstability,
                    });
                    inInstability = false;
                }
            }
            if (inInstability)
            {
                events.Add(new StutterEvent
                {
                    StartTimeSeconds = Math.Round(instStart, 3),
                    DurationSeconds = Math.Round(instEnd - instStart, 3),
                    PeakFrameTimeMs = Math.Round(instPeak, 3),
                    BaselineFrameTimeMs = Math.Round(instBase, 3),
                    SeverityRatio = instBase > 0 ? Math.Round(instPeak / instBase, 2) : 0,
                    SpikeFrameCount = instSpikes,
                    Kind = StutterKind.PacingInstability,
                });
            }
        }

        // Sustained degradation: rolling 5 s median compared to the initial baseline.
        if (total > 15.0)
        {
            int initialEnd = LowerBound(t, t[0] + Math.Min(10.0, total * 0.25));
            if (initialEnd >= 10)
            {
                double initialMedian = Median(ft.Take(initialEnd).ToArray());
                bool flagged = false;
                for (double w0 = t[0] + 10.0; w0 + winSec <= t[n - 1]; w0 += 1.0)
                {
                    int lo = LowerBound(t, w0);
                    int hi = LowerBound(t, w0 + winSec);
                    if (hi - lo < 10) continue;
                    double med = Median(ft[lo..hi]);
                    if (med > initialMedian * options.DegradationRatio)
                    {
                        double peak = 0;
                        for (int k = lo; k < hi; k++) if (ft[k] > peak) peak = ft[k];
                        events.Add(new StutterEvent
                        {
                            StartTimeSeconds = Math.Round(w0, 3),
                            DurationSeconds = Math.Round(winSec, 3),
                            PeakFrameTimeMs = Math.Round(peak, 3),
                            BaselineFrameTimeMs = Math.Round(initialMedian, 3),
                            SeverityRatio = initialMedian > 0 ? Math.Round(med / initialMedian, 2) : 0,
                            SpikeFrameCount = 0,
                            Kind = StutterKind.PerformanceDegradation,
                        });
                        flagged = true;
                        break;
                    }
                }
                _ = flagged;
            }
        }

        events = events.OrderBy(e => e.StartTimeSeconds).ThenBy(e => e.Kind).ToList();
        var result = new List<StutterEvent>(events.Count);
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i] with { Index = i };
            if (telemetry is { Count: > 0 } && captureStart.HasValue)
            {
                e = AttachTelemetry(e, telemetry, captureStart.Value);
            }
            result.Add(e);
        }
        return result;
    }

    private static StutterEvent AttachTelemetry(StutterEvent e, IReadOnlyList<TelemetrySample> telemetry, DateTimeOffset captureStart)
    {
        DateTimeOffset target = captureStart.AddSeconds(e.StartTimeSeconds + e.DurationSeconds / 2.0);
        TelemetrySample? best = null;
        double bestDelta = double.MaxValue;
        foreach (var s in telemetry)
        {
            double delta = Math.Abs((s.Timestamp - target).TotalSeconds);
            if (delta < bestDelta) { bestDelta = delta; best = s; }
        }
        if (best == null || bestDelta > 3.0) return e;
        return e with
        {
            CpuPercentAtEvent = best.CpuTotalPercent,
            GpuPercentAtEvent = best.GpuUtilizationPercent,
            CpuTempAtEvent = best.CpuTemperatureC,
            GpuTempAtEvent = best.GpuTemperatureC,
            RamUsedPercentAtEvent = best.RamUsedPercent,
            CpuClockAtEventMhz = best.CpuFrequencyMhz,
            GpuClockAtEventMhz = best.GpuCoreClockMhz,
        };
    }

    public static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToArray();
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }

    public static double Mad(IReadOnlyList<double> values, double median)
    {
        if (values.Count == 0) return 0;
        var dev = new double[values.Count];
        for (int i = 0; i < values.Count; i++) dev[i] = Math.Abs(values[i] - median);
        return Median(dev);
    }

    private static int LowerBound(double[] arr, double value)
    {
        int lo = 0, hi = arr.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (arr[mid] < value) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }
}
