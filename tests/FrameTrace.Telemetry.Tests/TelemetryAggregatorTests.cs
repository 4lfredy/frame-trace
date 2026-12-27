using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.Telemetry.Tests;

public class TelemetryAggregatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static List<TelemetrySample> Samples() => new()
    {
        new TelemetrySample { Timestamp = Start, CpuTotalPercent = 20, CpuMaxCorePercent = 40, CpuFrequencyMhz = 3000, CpuTemperatureC = 60, GpuUtilizationPercent = 50, GpuTemperatureC = 55, RamUsedMb = 4000, RamTotalMb = 10000, RamAvailableMb = 8000, GpuMemoryUsedMb = 1000, GpuMemoryTotalMb = 4096, ProcessCpuPercent = 10, ProcessWorkingSetMb = 500 },
        new TelemetrySample { Timestamp = Start.AddSeconds(1), CpuTotalPercent = 40, CpuMaxCorePercent = 80, CpuFrequencyMhz = 3200, CpuTemperatureC = 70, GpuUtilizationPercent = 70, GpuTemperatureC = 65, RamUsedMb = 5000, RamTotalMb = 10000, RamAvailableMb = 6000, GpuMemoryUsedMb = 1500, GpuMemoryTotalMb = 4096, ProcessCpuPercent = 20, ProcessWorkingSetMb = 700 },
        new TelemetrySample { Timestamp = Start.AddSeconds(2), CpuTotalPercent = 60, CpuMaxCorePercent = 100, CpuFrequencyMhz = 3400, CpuTemperatureC = null, GpuUtilizationPercent = 90, GpuTemperatureC = 75, RamUsedMb = 6000, RamTotalMb = 10000, RamAvailableMb = 4000, GpuMemoryUsedMb = 2000, GpuMemoryTotalMb = 4096, ProcessCpuPercent = 30, ProcessWorkingSetMb = 900 },
    };

    [Fact]
    public void Summarize_ComputesAveragesAndMaxima()
    {
        var sum = TelemetryAggregator.Summarize(Samples());

        Assert.Equal(3, sum.SampleCount);
        Assert.Equal(2.0, sum.DurationSeconds, 2);
        Assert.Equal(40.0, sum.CpuAvgPercent!.Value, 2);
        Assert.Equal(60.0, sum.CpuMaxPercent!.Value, 2);
        Assert.Equal(100.0, sum.CpuMaxCorePercent!.Value, 2);
        Assert.Equal(3200.0, sum.CpuAvgFrequencyMhz!.Value, 2);
        Assert.Equal(3000.0, sum.CpuMinFrequencyMhz!.Value, 2);
        Assert.Equal(70.0, sum.CpuMaxTemperatureC!.Value, 2);
        Assert.Equal(65.0, sum.CpuAvgTemperatureC!.Value, 2);
        Assert.Equal(70.0, sum.GpuAvgPercent!.Value, 2);
        Assert.Equal(90.0, sum.GpuMaxPercent!.Value, 2);
        Assert.Equal(75.0, sum.GpuMaxTemperatureC!.Value, 2);
        Assert.Equal(50.0, sum.RamAvgUsedPercent!.Value, 2);
        Assert.Equal(60.0, sum.RamMaxUsedPercent!.Value, 2);
        Assert.Equal(4000.0, sum.RamMinAvailableMb!.Value, 2);
        Assert.Equal(2000.0, sum.GpuMemoryUsedMaxMb!.Value, 2);
        Assert.Equal(4096.0, sum.GpuMemoryTotalMb!.Value, 2);
        Assert.Equal(20.0, sum.ProcessAvgCpuPercent!.Value, 2);
        Assert.Equal(900.0, sum.ProcessMaxWorkingSetMb!.Value, 2);
    }

    [Fact]
    public void Summarize_KeepsMissingSensorsNull()
    {
        var sum = TelemetryAggregator.Summarize(Samples());

        Assert.Null(sum.DiskMaxActivePercent);
        Assert.Null(sum.DiskAvgReadMBps);
        Assert.Null(sum.NetworkAvgRxKbps);
        Assert.Null(sum.CommitMaxUsedPercent);
        Assert.Null(sum.GpuMaxPowerW);
    }

    [Fact]
    public void Summarize_AllNullTemperatureStaysNull()
    {
        var samples = new List<TelemetrySample>
        {
            new() { Timestamp = Start, CpuTotalPercent = 10 },
            new() { Timestamp = Start.AddSeconds(1), CpuTotalPercent = 20 },
        };
        var sum = TelemetryAggregator.Summarize(samples);
        Assert.Null(sum.CpuMaxTemperatureC);
        Assert.Null(sum.CpuAvgTemperatureC);
        Assert.Equal(15.0, sum.CpuAvgPercent!.Value, 2);
    }

    [Fact]
    public void Summarize_EmptyListReturnsEmptySummary()
    {
        var sum = TelemetryAggregator.Summarize(Array.Empty<TelemetrySample>());
        Assert.Equal(0, sum.SampleCount);
        Assert.Null(sum.CpuAvgPercent);
        Assert.Equal(0, sum.DurationSeconds);
    }

    [Fact]
    public void Summarize_IgnoresNonFiniteValues()
    {
        var samples = new List<TelemetrySample>
        {
            new() { Timestamp = Start, CpuTotalPercent = double.NaN },
            new() { Timestamp = Start.AddSeconds(1), CpuTotalPercent = 30 },
            new() { Timestamp = Start.AddSeconds(2), CpuTotalPercent = double.PositiveInfinity },
        };
        var sum = TelemetryAggregator.Summarize(samples);
        Assert.Equal(30.0, sum.CpuAvgPercent!.Value, 2);
        Assert.Equal(30.0, sum.CpuMaxPercent!.Value, 2);
    }

    [Fact]
    public void AverageInWindow_OnlyUsesSamplesInsideWindow()
    {
        var samples = Samples();
        double? avg = TelemetryAggregator.AverageInWindow(samples, Start, 0.5, 1.5, s => s.CpuTotalPercent);
        Assert.Equal(40.0, avg!.Value, 2);

        double? none = TelemetryAggregator.AverageInWindow(samples, Start, 10, 20, s => s.CpuTotalPercent);
        Assert.Null(none);
    }

    [Fact]
    public void AverageInWindow_SkipsNullValues()
    {
        var samples = Samples();
        double? avg = TelemetryAggregator.AverageInWindow(samples, Start, 0, 5, s => s.CpuTemperatureC);
        Assert.Equal(65.0, avg!.Value, 2);
    }
}
