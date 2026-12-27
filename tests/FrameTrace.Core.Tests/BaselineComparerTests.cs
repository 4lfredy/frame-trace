namespace FrameTrace.Core.Tests;

public class BaselineComparerTests
{
    [Fact]
    public void IdenticalSessions_ReportNoChange()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 2);
        var candidate = baseline with { Id = Guid.NewGuid() };

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.True(cmp.IsComparable);
        Assert.Equal(TextKeys.VerdictNoChange, cmp.VerdictKey);
        Assert.Equal(0, cmp.AvgFpsDeltaPercent);
        Assert.Equal(0, cmp.StutterDelta);
        Assert.Empty(cmp.Warnings);
    }

    [Fact]
    public void HigherFps_IsReportedAsImproved()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 3);
        var candidate = TestData.Session("New", "game.exe", 115, 85, 1);

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.True(cmp.IsComparable);
        Assert.Equal(TextKeys.VerdictImproved, cmp.VerdictKey);
        Assert.Equal(15.0, cmp.AvgFpsDeltaPercent!.Value, 1);
        Assert.Equal(-2, cmp.StutterDelta);
    }

    [Fact]
    public void LowerFps_IsReportedAsRegressed()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 1);
        var candidate = TestData.Session("New", "game.exe", 88, 70, 4);

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.Equal(TextKeys.VerdictRegressed, cmp.VerdictKey);
        Assert.True(cmp.AvgFpsDeltaPercent < -5);
        Assert.Equal(3, cmp.StutterDelta);
    }

    [Fact]
    public void OnePercentLowDrop_AloneCanTriggerRegression()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 90, 0);
        var candidate = TestData.Session("New", "game.exe", 101, 70, 0);

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.Equal(TextKeys.VerdictRegressed, cmp.VerdictKey);
    }

    [Fact]
    public void DifferentProcess_IsNotComparable()
    {
        var baseline = TestData.Session("Base", "game-a.exe", 100, 80, 0);
        var candidate = TestData.Session("New", "game-b.exe", 120, 90, 0);

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.False(cmp.IsComparable);
        Assert.Equal(TextKeys.VerdictNotComparable, cmp.VerdictKey);
        Assert.Contains(TextKeys.WarnDifferentGame, cmp.Warnings);
    }

    [Fact]
    public void SyntheticVsReal_IsNotComparable()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 0, synthetic: false);
        var candidate = TestData.Session("Demo", "game.exe", 120, 90, 0, synthetic: true);

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.False(cmp.IsComparable);
        Assert.Contains(TextKeys.WarnDifferentMode, cmp.Warnings);
    }

    [Fact]
    public void DifferentResolutionAndRefresh_AddWarningsButStayComparable()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 0);
        var candidate = TestData.Session("New", "game.exe", 100, 80, 0, hardware: new Domain.HardwareInfo
        {
            DisplayWidth = 2560,
            DisplayHeight = 1440,
            RefreshRateHz = 60,
        });

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.True(cmp.IsComparable);
        Assert.Contains(TextKeys.WarnDifferentResolution, cmp.Warnings);
        Assert.Contains(TextKeys.WarnDifferentRefresh, cmp.Warnings);
    }

    [Fact]
    public void ShortDuration_AddsWarning()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 0, duration: 10);
        var candidate = TestData.Session("New", "game.exe", 100, 80, 0, duration: 10);

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.Contains(TextKeys.WarnShortDuration, cmp.Warnings);
    }

    [Fact]
    public void TelemetryDeltas_AreComputedWhenPresent()
    {
        var baseline = TestData.Session("Base", "game.exe", 100, 80, 0, telemetry: new Domain.TelemetrySummary
        {
            CpuAvgPercent = 50,
            GpuAvgPercent = 80,
            RamAvgUsedPercent = 40,
            CpuMaxTemperatureC = 70,
            GpuMaxTemperatureC = 60,
        });
        var candidate = TestData.Session("New", "game.exe", 100, 80, 0, telemetry: new Domain.TelemetrySummary
        {
            CpuAvgPercent = 60,
            GpuAvgPercent = 75,
            RamAvgUsedPercent = 45,
            CpuMaxTemperatureC = 78,
            GpuMaxTemperatureC = 62,
        });

        var cmp = BaselineComparer.Compare(baseline, candidate);

        Assert.Equal(10, cmp.CpuAvgDeltaPercent!.Value, 1);
        Assert.Equal(-5, cmp.GpuAvgDeltaPercent!.Value, 1);
        Assert.Equal(5, cmp.RamAvgDeltaPercent!.Value, 1);
        Assert.Equal(8, cmp.CpuTempDeltaC!.Value, 1);
        Assert.Equal(2, cmp.GpuTempDeltaC!.Value, 1);
    }
}
