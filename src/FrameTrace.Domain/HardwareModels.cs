namespace FrameTrace.Domain;

/// <summary>Static hardware/OS inventory. Empty strings or nulls mean the value could not be determined.</summary>
public sealed record HardwareInfo
{
    public string CpuName { get; init; } = "";
    public int CpuPhysicalCores { get; init; }
    public int CpuLogicalProcessors { get; init; }
    public string GpuName { get; init; } = "";
    public double? GpuMemoryTotalMb { get; init; }
    public double RamTotalGb { get; init; }
    public string RamConfiguration { get; init; } = "";
    public List<string> StorageDevices { get; init; } = new();
    public string WindowsVersion { get; init; } = "";
    public string PowerProfile { get; init; } = "";
    public string Motherboard { get; init; } = "";
    public int DisplayWidth { get; init; }
    public int DisplayHeight { get; init; }
    public int RefreshRateHz { get; init; }
    public DateTimeOffset CapturedAt { get; init; }
}

/// <summary>A running process that can be selected as a capture target.</summary>
public sealed record GameProcess
{
    public int ProcessId { get; init; }
    public string Name { get; init; } = "";
    public string? DisplayName { get; init; }
    public string? MainWindowTitle { get; init; }
    public long WorkingSetBytes { get; init; }
    public DateTimeOffset StartTime { get; init; }
    public bool HasVisibleWindow { get; init; }
}

/// <summary>Result of the optional network diagnostics module. ICMP RTT is not game-server latency.</summary>
public sealed record NetworkDiagnosticsResult
{
    public string Endpoint { get; init; } = "";
    public string Method { get; init; } = "ICMP";
    public int Sent { get; init; }
    public int Received { get; init; }
    public double LossPercent { get; init; }
    public double MinRttMs { get; init; }
    public double AvgRttMs { get; init; }
    public double MaxRttMs { get; init; }
    public double JitterMs { get; init; }
    public double? TcpConnectMs { get; init; }
    public List<double> Samples { get; init; } = new();
    public DateTimeOffset Timestamp { get; init; }
}

/// <summary>Availability of a telemetry sensor group, shown in System Information.</summary>
public sealed record SensorAvailability
{
    public string Group { get; init; } = "";
    public bool Available { get; init; }
    public string Detail { get; init; } = "";
}

/// <summary>Hardware sensor readings from LibreHardwareMonitor. Null means the sensor is unavailable.</summary>
public sealed record HardwareSample
{
    public double? CpuTemperatureC { get; init; }
    public double? CpuPackagePowerW { get; init; }
    public double? CpuFrequencyMhz { get; init; }
    public double? CpuTotalLoadPercent { get; init; }
    public double? CpuMaxCoreLoadPercent { get; init; }

    public double? GpuUtilizationPercent { get; init; }
    public double? GpuTemperatureC { get; init; }
    public double? GpuCoreClockMhz { get; init; }
    public double? GpuMemoryClockMhz { get; init; }
    public double? GpuPowerW { get; init; }
    public double? GpuFanPercent { get; init; }
    public double? GpuMemoryUsedMb { get; init; }
    public double? GpuMemoryTotalMb { get; init; }

    public double? RamUsedPercent { get; init; }
    public double? RamUsedMb { get; init; }
    public double? RamAvailableMb { get; init; }
}

/// <summary>Hardware telemetry source (implemented by the LibreHardwareMonitor wrapper).</summary>
public interface IHardwareTelemetryCollector : IDisposable
{
    bool IsAvailable { get; }
    string? LastError { get; }
    HardwareSample Collect();
    IReadOnlyList<SensorAvailability> GetSensorAvailability();
}
