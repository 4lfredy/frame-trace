using FrameTrace.Domain;

namespace FrameTrace.Core.Tests;

public class StutterDetectorTests
{
    [Fact]
    public void ConstantFrames_ProduceNoEvents()
    {
        var frames = TestData.Constant(1200, 10.0);
        var events = StutterDetector.Detect(frames);
        Assert.Empty(events);
    }

    [Fact]
    public void FewerThanTenFrames_ProduceNoEvents()
    {
        var frames = TestData.Constant(9, 10.0);
        Assert.Empty(StutterDetector.Detect(frames));
    }

    [Fact]
    public void SingleSpike_IsDetectedAsIsolatedSpike()
    {
        var frames = TestData.WithSpikes(1200, 10.0, (600, 80.0));
        var events = StutterDetector.Detect(frames);

        var ev = Assert.Single(events);
        Assert.Equal(StutterKind.IsolatedSpike, ev.Kind);
        Assert.Equal(80.0, ev.PeakFrameTimeMs, 1);
        Assert.InRange(ev.DurationSeconds, 0.05, 0.2);
        Assert.Equal(1, ev.SpikeFrameCount);
        Assert.True(ev.SeverityRatio > 5.0);
        Assert.True(ev.StartTimeSeconds > 5.0 && ev.StartTimeSeconds < 7.0);
    }

    [Fact]
    public void ThreeConsecutiveSpikes_AreGroupedAsRepeatedSpikes()
    {
        var frames = TestData.WithSpikes(1200, 10.0, (600, 70.0), (601, 75.0), (602, 90.0));
        var events = StutterDetector.Detect(frames);

        var ev = Assert.Single(events);
        Assert.Equal(StutterKind.RepeatedSpikes, ev.Kind);
        Assert.Equal(3, ev.SpikeFrameCount);
        Assert.Equal(90.0, ev.PeakFrameTimeMs, 1);
    }

    [Fact]
    public void LongFreeze_IsClassifiedAsLongFreeze()
    {
        var frames = TestData.WithSpikes(1200, 10.0, (600, 420.0));
        var events = StutterDetector.Detect(frames);

        var ev = Assert.Single(events);
        Assert.Equal(StutterKind.LongFreeze, ev.Kind);
        Assert.Equal(420.0, ev.PeakFrameTimeMs, 1);
    }

    [Fact]
    public void SustainedSlowdown_IsFlaggedAsDegradationOrPacingInstability()
    {
        var frames = TestData.Constant(1800, 10.0);
        for (int i = 900; i < frames.Count; i++)
            frames[i] = frames[i] with { FrameTimeMs = 16.0 };

        var events = StutterDetector.Detect(frames);

        Assert.Contains(events, e => e.Kind is StutterKind.PerformanceDegradation or StutterKind.PacingInstability);
    }

    [Fact]
    public void TelemetryContext_IsAttachedToEvents()
    {
        var start = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var frames = TestData.WithSpikes(1200, 10.0, (600, 90.0));
        var telemetry = TestData.Telemetry(30, start, 1.0, i => new TelemetrySample
        {
            CpuTotalPercent = 95,
            GpuUtilizationPercent = 40,
            CpuTemperatureC = 88,
            GpuTemperatureC = 65,
            RamUsedMb = 7000, RamTotalMb = 10000,
        });

        var events = StutterDetector.Detect(frames, telemetry: telemetry, captureStart: start);

        var ev = Assert.Single(events);
        Assert.NotNull(ev.CpuPercentAtEvent);
        Assert.InRange(ev.CpuPercentAtEvent!.Value, 90, 100);
        Assert.NotNull(ev.GpuPercentAtEvent);
        Assert.NotNull(ev.CpuTempAtEvent);
        Assert.NotNull(ev.RamUsedPercentAtEvent);
    }

    [Fact]
    public void Thresholds_AreRespected()
    {
        var frames = TestData.WithSpikes(1200, 10.0, (600, 80.0));
        var strict = new FrameAnalysisOptions { StutterThresholdRatio = 20.0 };
        Assert.Empty(StutterDetector.Detect(frames, strict));
    }

    [Fact]
    public void MedianAndMad_AreRobust()
    {
        var values = new List<double> { 1, 2, 3, 4, 100 };
        double median = StutterDetector.Median(values);
        Assert.Equal(3.0, median, 6);
        double mad = StutterDetector.Mad(values, median);
        Assert.Equal(1.0, mad, 6);
    }

    [Fact]
    public void Events_AreOrderedByTime()
    {
        var frames = TestData.WithSpikes(2400, 10.0, (300, 80.0), (900, 90.0), (1500, 500.0));
        var events = StutterDetector.Detect(frames);

        Assert.True(events.Count >= 3);
        for (int i = 1; i < events.Count; i++)
            Assert.True(events[i].StartTimeSeconds >= events[i - 1].StartTimeSeconds);
        Assert.Equal(0, events[0].Index);
    }
}
