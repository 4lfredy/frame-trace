using FrameTrace.Domain;

namespace FrameTrace.Telemetry;

/// <summary>Merges OS telemetry with hardware sensor readings. Missing sensors remain null.</summary>
public sealed class CompositeTelemetryCollector : ISystemTelemetryCollector
{
    private readonly ISystemTelemetryCollector _system;
    private readonly IHardwareTelemetryCollector? _hardware;

    public CompositeTelemetryCollector(ISystemTelemetryCollector system, IHardwareTelemetryCollector? hardware = null)
    {
        _system = system;
        _hardware = hardware;
    }

    public TelemetrySample Collect(int? processId = null)
    {
        var s = _system.Collect(processId);
        HardwareSample h = new();
        if (_hardware != null)
        {
            try { h = _hardware.Collect(); }
            catch { h = new HardwareSample(); }
        }

        return s with
        {
            CpuTotalPercent = s.CpuTotalPercent ?? h.CpuTotalLoadPercent,
            CpuMaxCorePercent = s.CpuMaxCorePercent ?? h.CpuMaxCoreLoadPercent,
            CpuFrequencyMhz = h.CpuFrequencyMhz ?? s.CpuFrequencyMhz,
            CpuTemperatureC = h.CpuTemperatureC,
            CpuPackagePowerW = h.CpuPackagePowerW,
            GpuUtilizationPercent = h.GpuUtilizationPercent,
            GpuTemperatureC = h.GpuTemperatureC,
            GpuCoreClockMhz = h.GpuCoreClockMhz,
            GpuMemoryClockMhz = h.GpuMemoryClockMhz,
            GpuPowerW = h.GpuPowerW,
            GpuFanPercent = h.GpuFanPercent,
            GpuMemoryUsedMb = h.GpuMemoryUsedMb,
            GpuMemoryTotalMb = h.GpuMemoryTotalMb,
            RamUsedMb = s.RamUsedMb ?? h.RamUsedMb,
            RamAvailableMb = s.RamAvailableMb ?? h.RamAvailableMb,
        };
    }
}
