using FrameTrace.Domain;
using FrameTrace.Network;
using FrameTrace.Telemetry;

namespace FrameTrace.Telemetry.Tests;

public class NetworkAndCollectorTests
{
    [Theory]
    [InlineData("1.1.1.1", "1.1.1.1")]
    [InlineData("  8.8.8.8  ", "8.8.8.8")]
    [InlineData("https://example.com/path?q=1", "example.com")]
    [InlineData("example.com:443", "example.com")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("bad host name", "")]
    public void NormalizeHost_StripsSchemePathAndPort(string? input, string expected)
    {
        Assert.Equal(expected, NetworkDiagnosticsService.NormalizeHost(input));
    }

    [Fact]
    public async Task LoopbackPing_ReportsSentAndConsistentCounts()
    {
        var service = new NetworkDiagnosticsService();
        var result = await service.RunAsync("127.0.0.1", count: 3, intervalMs: 100, timeoutMs: 1000);

        Assert.Equal("127.0.0.1", result.Endpoint);
        Assert.Equal(3, result.Sent);
        Assert.InRange(result.Received, 0, 3);
        Assert.Equal(result.Received, result.Samples.Count);
        Assert.InRange(result.LossPercent, 0, 100);
        Assert.True(result.AvgRttMs >= 0);
        Assert.True(result.JitterMs >= 0);
        Assert.True(result.MinRttMs <= result.MaxRttMs + 0.001);
    }

    [Fact]
    public async Task UnreachableHost_DoesNotThrowAndReportsLoss()
    {
        var service = new NetworkDiagnosticsService();
        var result = await service.RunAsync("192.0.2.1", count: 2, intervalMs: 50, timeoutMs: 300);

        Assert.Equal(2, result.Sent);
        Assert.InRange(result.Received, 0, 2);
        Assert.InRange(result.LossPercent, 0, 100);
    }

    [Fact]
    public void WindowsCollector_ReturnsSystemTelemetry()
    {
        var collector = new WindowsSystemTelemetryCollector();
        collector.Collect();
        Thread.Sleep(250);
        var sample = collector.Collect();

        Assert.NotEqual(default, sample.Timestamp);
        Assert.True(sample.CpuTotalPercent.HasValue);
        Assert.InRange(sample.CpuTotalPercent!.Value, 0, 100);
        Assert.True(sample.RamTotalMb.HasValue && sample.RamTotalMb.Value > 0);
        Assert.True(sample.RamUsedPercent.HasValue);
        Assert.InRange(sample.RamUsedPercent!.Value, 0, 100);
        Assert.True(sample.RamUsedMb.HasValue && sample.RamUsedMb.Value > 0);
        Assert.True(sample.RamAvailableMb.HasValue);
    }

    [Fact]
    public void WindowsCollector_ProcessCountersAreOptional()
    {
        var collector = new WindowsSystemTelemetryCollector();
        collector.Collect();
        Thread.Sleep(250);
        var sample = collector.Collect(Environment.ProcessId);

        Assert.True(sample.ProcessWorkingSetMb.HasValue);
        Assert.True(sample.ProcessWorkingSetMb!.Value > 0);
    }

    [Fact]
    public void CompositeCollector_MergesSystemAndHardwareSamples()
    {
        var system = new FakeSystemCollector();
        var hardware = new FakeHardwareCollector();
        var composite = new CompositeTelemetryCollector(system, hardware);

        var sample = composite.Collect();

        Assert.Equal(42.0, sample.CpuTotalPercent);
        Assert.Equal(1250.0, sample.RamTotalMb);
        Assert.Equal(71.5, sample.CpuTemperatureC);
        Assert.Equal(66.0, sample.GpuTemperatureC);
        Assert.Equal(88.0, sample.GpuUtilizationPercent);
    }

    [Fact]
    public void CompositeCollector_WorksWithoutHardwareCollector()
    {
        var composite = new CompositeTelemetryCollector(new FakeSystemCollector(), null);
        var sample = composite.Collect();

        Assert.Equal(42.0, sample.CpuTotalPercent);
        Assert.Null(sample.CpuTemperatureC);
    }

    private sealed class FakeSystemCollector : ISystemTelemetryCollector
    {
        public TelemetrySample Collect(int? processId = null) => new()
        {
            Timestamp = DateTimeOffset.Now,
            CpuTotalPercent = 42,
            RamTotalMb = 1250,
            RamUsedMb = 500,
        };
    }

    private sealed class FakeHardwareCollector : IHardwareTelemetryCollector
    {
        public bool IsAvailable => true;
        public string? LastError => null;

        public HardwareSample Collect() => new()
        {
            CpuTemperatureC = 71.5,
            GpuTemperatureC = 66.0,
            GpuUtilizationPercent = 88.0,
            CpuFrequencyMhz = 4000,
        };

        public IReadOnlyList<SensorAvailability> GetSensorAvailability() => Array.Empty<SensorAvailability>();
        public void Dispose() { }
    }
}
