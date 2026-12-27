using FrameTrace.Domain;

namespace FrameTrace.Core.Tests;

public class FrameTimeAnalyzerTests
{
    [Fact]
    public void ConstantFrameTimes_ProduceExactFpsAndPercentiles()
    {
        var frames = TestData.Constant(600, 10.0);
        var stats = FrameTimeAnalyzer.Analyze(frames);

        Assert.Equal(600, stats.FrameCount);
        Assert.Equal(100.0, stats.AverageFps, 1);
        Assert.Equal(10.0, stats.MedianFrameTimeMs, 3);
        Assert.Equal(10.0, stats.P95FrameTimeMs, 3);
        Assert.Equal(10.0, stats.P99FrameTimeMs, 3);
        Assert.Equal(100.0, stats.OnePercentLowFps, 1);
        Assert.Equal(0, stats.SlowFrameCount);
        Assert.Equal(100.0, stats.PacingConsistencyPercent, 1);
        Assert.Equal(10.0, stats.MinFrameTimeMs, 3);
        Assert.Equal(10.0, stats.MaxFrameTimeMs, 3);
        Assert.Equal(0, stats.DroppedFramePercent);
    }

    [Fact]
    public void AverageFps_UsesElapsedTimeBetweenFirstAndLastFrame()
    {
        var frames = TestData.Constant(101, 10.0);
        var stats = FrameTimeAnalyzer.Analyze(frames);

        Assert.Equal(100.0, stats.AverageFps, 2);
        Assert.Equal(1.0, stats.DurationSeconds, 3);
    }

    [Fact]
    public void SingleSlowFrame_RaisesMaxAndLowersOnePercentLow()
    {
        var frames = TestData.Constant(1000, 10.0);
        frames[500] = frames[500] with { FrameTimeMs = 120.0 };
        for (int i = 501; i < frames.Count; i++)
            frames[i] = frames[i] with { TimeSeconds = Math.Round(frames[i].TimeSeconds + 0.11, 6) };

        var stats = FrameTimeAnalyzer.Analyze(frames);

        Assert.Equal(120.0, stats.MaxFrameTimeMs, 3);
        Assert.True(stats.OnePercentLowFps < 100.0);
        Assert.True(stats.SlowFrameCount >= 1);
        Assert.True(stats.SlowFramePercent > 0);
        Assert.True(stats.AverageFrameTimeMs > 10.0);
    }

    [Fact]
    public void OnePercentLow_AveragesSlowestOnePercent()
    {
        var frames = TestData.Constant(100, 10.0);
        frames[0] = frames[0] with { FrameTimeMs = 50.0 };
        var stats = FrameTimeAnalyzer.Analyze(frames);

        Assert.Equal(20.0, stats.OnePercentLowFps, 2);
    }

    [Fact]
    public void Percentile_MatchesLinearInterpolation()
    {
        var sorted = new List<double> { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        Assert.Equal(5.5, FrameTimeAnalyzer.Percentile(sorted, 50), 6);
        Assert.Equal(9.55, FrameTimeAnalyzer.Percentile(sorted, 95), 6);
        Assert.Equal(1.0, FrameTimeAnalyzer.Percentile(sorted, 0), 6);
        Assert.Equal(10.0, FrameTimeAnalyzer.Percentile(sorted, 100), 6);
    }

    [Fact]
    public void Percentile_HandlesEmptyAndSingle()
    {
        Assert.Equal(0, FrameTimeAnalyzer.Percentile(Array.Empty<double>(), 50));
        Assert.Equal(7.5, FrameTimeAnalyzer.Percentile(new List<double> { 7.5 }, 99));
    }

    [Fact]
    public void EmptyFrames_ReturnZeroedStatsWithoutNaN()
    {
        var stats = FrameTimeAnalyzer.Analyze(Array.Empty<FrameSample>());
        Assert.Equal(0, stats.FrameCount);
        Assert.Equal(0, stats.AverageFps);
        Assert.False(double.IsNaN(stats.PacingConsistencyPercent));
        Assert.False(double.IsNaN(stats.OnePercentLowFps));
    }

    [Fact]
    public void NonPositiveFrameTimes_AreIgnored()
    {
        var frames = new List<FrameSample>
        {
            new() { TimeSeconds = 0, FrameTimeMs = 10 },
            new() { TimeSeconds = 0.01, FrameTimeMs = 0 },
            new() { TimeSeconds = 0.02, FrameTimeMs = -5 },
            new() { TimeSeconds = 0.03, FrameTimeMs = 10 },
        };
        var stats = FrameTimeAnalyzer.Analyze(frames);
        Assert.Equal(2, stats.FrameCount);
        Assert.Equal(10.0, stats.MedianFrameTimeMs, 3);
    }

    [Fact]
    public void DroppedFrames_AreCountedAsPercent()
    {
        var frames = TestData.Constant(100, 10.0);
        frames[10] = frames[10] with { Dropped = true };
        frames[20] = frames[20] with { Dropped = true };
        var stats = FrameTimeAnalyzer.Analyze(frames);
        Assert.Equal(2.0, stats.DroppedFramePercent, 2);
    }

    [Fact]
    public void SlowFrameThreshold_CanBeAbsolute()
    {
        var frames = TestData.Constant(100, 10.0);
        frames[50] = frames[50] with { FrameTimeMs = 25.0 };
        var options = new FrameAnalysisOptions { SlowFrameThresholdMs = 20.0 };
        var stats = FrameTimeAnalyzer.Analyze(frames, options);
        Assert.Equal(1, stats.SlowFrameCount);
        Assert.Equal(20.0, stats.SlowFrameThresholdMs, 3);
    }

    [Fact]
    public void BuildSeries_BucketsFramesPerSecond()
    {
        var frames = TestData.Constant(300, 10.0);
        var series = FrameTimeAnalyzer.BuildSeries(frames);

        Assert.Equal(3, series.Count);
        Assert.All(series, p => Assert.Equal(100, p.FrameCount));
        Assert.All(series, p => Assert.Equal(10.0, p.AverageFrameTimeMs, 3));
        Assert.All(series, p => Assert.Equal(100.0, p.Fps, 1));
        Assert.Equal(1.0, series[0].TimeSeconds, 2);
        Assert.Equal(3.0, series[2].TimeSeconds, 2);
    }

    [Fact]
    public void BuildSeries_EmptyInputReturnsEmpty()
    {
        Assert.Empty(FrameTimeAnalyzer.BuildSeries(Array.Empty<FrameSample>()));
    }
}
