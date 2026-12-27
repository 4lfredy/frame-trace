using FrameTrace.Domain;

namespace FrameTrace.Telemetry;

/// <summary>Collects OS-level performance telemetry without WMI polling.</summary>
public interface ISystemTelemetryCollector
{
    /// <summary>Returns one sample. Fields that cannot be measured are null.</summary>
    TelemetrySample Collect(int? processId = null);
}
