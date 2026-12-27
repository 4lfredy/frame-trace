using FrameTrace.Domain;

namespace FrameTrace.Core.Tests;

internal static class TestData
{
    public static List<FrameSample> Constant(int count, double frameTimeMs, double startSeconds = 0)
    {
        var list = new List<FrameSample>(count);
        double t = startSeconds;
        for (int i = 0; i < count; i++)
        {
            list.Add(new FrameSample { TimeSeconds = Math.Round(t, 6), FrameTimeMs = frameTimeMs });
            t += frameTimeMs / 1000.0;
        }
        return list;
    }

    public static List<FrameSample> WithSpikes(int count, double baseMs, params (int Index, double FrameTimeMs)[] spikes)
    {
        var list = Constant(count, baseMs);
        foreach (var (index, ms) in spikes)
        {
            if (index < 0 || index >= list.Count) continue;
            var original = list[index];
            double delta = (ms - baseMs) / 1000.0;
            list[index] = original with { FrameTimeMs = ms };
            for (int i = index + 1; i < list.Count; i++)
                list[i] = list[i] with { TimeSeconds = Math.Round(list[i].TimeSeconds + delta, 6) };
        }
        return list;
    }

    public static List<TelemetrySample> Telemetry(int count, DateTimeOffset start, double intervalSeconds, Func<int, TelemetrySample> factory)
    {
        var list = new List<TelemetrySample>(count);
        for (int i = 0; i < count; i++)
        {
            var sample = factory(i);
            list.Add(sample with { Timestamp = start.AddSeconds(i * intervalSeconds) });
        }
        return list;
    }

    public static CaptureSession Session(
        string name,
        string process,
        double avgFps,
        double oneLow,
        int stutters,
        bool synthetic = false,
        double duration = 60,
        HardwareInfo? hardware = null,
        TelemetrySummary? telemetry = null)
    {
        return new CaptureSession
        {
            Id = Guid.NewGuid(),
            Name = name,
            GameName = name,
            ProcessName = process,
            StartedAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
            EndedAt = new DateTimeOffset(2026, 1, 1, 12, 1, 0, TimeSpan.Zero),
            DurationSeconds = duration,
            Mode = synthetic ? CaptureMode.Synthetic : CaptureMode.PresentMon,
            IsSynthetic = synthetic,
            FrameStats = new FrameTimeStats
            {
                FrameCount = (int)(avgFps * duration),
                DurationSeconds = duration,
                AverageFps = avgFps,
                OnePercentLowFps = oneLow,
                MedianFrameTimeMs = 1000.0 / avgFps,
                P95FrameTimeMs = 1000.0 / avgFps * 1.1,
                P99FrameTimeMs = 1000.0 / avgFps * 1.3,
                StutterEventCount = stutters,
            },
            Telemetry = telemetry ?? new TelemetrySummary(),
            Hardware = hardware ?? new HardwareInfo { DisplayWidth = 1920, DisplayHeight = 1080, RefreshRateHz = 144 },
        };
    }
}
