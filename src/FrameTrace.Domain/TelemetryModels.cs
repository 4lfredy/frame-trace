namespace FrameTrace.Domain;

/// <summary>
/// One hardware/OS telemetry sample. Every field is nullable: null means "not measured / not available"
/// and must never be displayed or treated as zero.
/// </summary>
public sealed record TelemetrySample
{
    public DateTimeOffset Timestamp { get; init; }

    // CPU
    public double? CpuTotalPercent { get; init; }
    public double? CpuMaxCorePercent { get; init; }
    public double? CpuFrequencyMhz { get; init; }
    public double? CpuTemperatureC { get; init; }
    public double? CpuPackagePowerW { get; init; }

    // GPU
    public double? GpuUtilizationPercent { get; init; }
    public double? GpuTemperatureC { get; init; }
    public double? GpuCoreClockMhz { get; init; }
    public double? GpuMemoryClockMhz { get; init; }
    public double? GpuPowerW { get; init; }
    public double? GpuFanPercent { get; init; }
    public double? GpuMemoryUsedMb { get; init; }
    public double? GpuMemoryTotalMb { get; init; }

    // Memory
    public double? RamUsedMb { get; init; }
    public double? RamTotalMb { get; init; }
    public double? RamAvailableMb { get; init; }
    public double? CommitUsedMb { get; init; }
    public double? CommitLimitMb { get; init; }

    // Storage
    public double? DiskReadMBps { get; init; }
    public double? DiskWriteMBps { get; init; }
    public double? DiskActivePercent { get; init; }

    // Network
    public double? NetworkRxKbps { get; init; }
    public double? NetworkTxKbps { get; init; }

    // Captured process
    public double? ProcessCpuPercent { get; init; }
    public double? ProcessWorkingSetMb { get; init; }

    public double? RamUsedPercent => RamUsedMb.HasValue && RamTotalMb is > 0
        ? Math.Round(RamUsedMb.Value / RamTotalMb.Value * 100.0, 2)
        : null;

    public double? CommitUsedPercent => CommitUsedMb.HasValue && CommitLimitMb is > 0
        ? Math.Round(CommitUsedMb.Value / CommitLimitMb.Value * 100.0, 2)
        : null;
}

/// <summary>Aggregate telemetry over a capture. Null fields mean the sensor was unavailable for the whole capture.</summary>
public sealed record TelemetrySummary
{
    public int SampleCount { get; init; }
    public double DurationSeconds { get; init; }

    public double? CpuAvgPercent { get; init; }
    public double? CpuMaxPercent { get; init; }
    public double? CpuMaxCorePercent { get; init; }
    public double? CpuAvgFrequencyMhz { get; init; }
    public double? CpuMinFrequencyMhz { get; init; }
    public double? CpuMaxTemperatureC { get; init; }
    public double? CpuAvgTemperatureC { get; init; }
    public double? CpuMaxPackagePowerW { get; init; }

    public double? GpuAvgPercent { get; init; }
    public double? GpuMaxPercent { get; init; }
    public double? GpuMaxTemperatureC { get; init; }
    public double? GpuAvgTemperatureC { get; init; }
    public double? GpuAvgCoreClockMhz { get; init; }
    public double? GpuMinCoreClockMhz { get; init; }
    public double? GpuMaxPowerW { get; init; }
    public double? GpuMemoryUsedMaxMb { get; init; }
    public double? GpuMemoryTotalMb { get; init; }

    public double? RamAvgUsedPercent { get; init; }
    public double? RamMaxUsedPercent { get; init; }
    public double? RamMinAvailableMb { get; init; }
    public double? CommitMaxUsedPercent { get; init; }

    public double? DiskMaxActivePercent { get; init; }
    public double? DiskAvgReadMBps { get; init; }
    public double? DiskAvgWriteMBps { get; init; }

    public double? NetworkAvgRxKbps { get; init; }
    public double? NetworkAvgTxKbps { get; init; }

    public double? ProcessAvgCpuPercent { get; init; }
    public double? ProcessMaxWorkingSetMb { get; init; }
}
