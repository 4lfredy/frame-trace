using FrameTrace.Domain;
using LibreHardwareMonitor.Hardware;

namespace FrameTrace.Hardware;

/// <summary>
/// Wrapper around the official LibreHardwareMonitorLib. It reads only sensors that the hardware exposes;
/// missing sensors stay null. Some sensors require Administrator privileges (the library's kernel driver);
/// when the library cannot open, the collector reports the error and returns an empty sample.
/// </summary>
public sealed class LibreHardwareMonitorCollector : IHardwareTelemetryCollector
{
    private readonly object _lock = new();
    private readonly UpdateVisitor _visitor = new();
    private Computer? _computer;
    private bool _disposed;
    private readonly List<SensorAvailability> _availability = new();
    private string? _lastError;
    private bool _opened;

    public bool IsAvailable => _opened && _lastError == null;
    public string? LastError => _lastError;

    private void EnsureOpen()
    {
        if (_opened || _disposed) return;
        _opened = true;
        try
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true,
                IsStorageEnabled = true,
                IsControllerEnabled = false,
                IsNetworkEnabled = false,
                IsBatteryEnabled = false,
                IsPsuEnabled = false,
            };
            _computer.Open();
            _computer.Accept(_visitor);
            BuildAvailability();
        }
        catch (Exception ex)
        {
            _lastError = ex.GetType().Name + ": " + ex.Message;
            try { _computer?.Close(); } catch { /* ignore */ }
            _computer = null;
        }
    }

    public HardwareSample Collect()
    {
        lock (_lock)
        {
            EnsureOpen();
            if (_computer == null) return new HardwareSample();
            try
            {
                _computer.Accept(_visitor);
            }
            catch (Exception ex)
            {
                _lastError = ex.GetType().Name + ": " + ex.Message;
                return new HardwareSample();
            }

            double? cpuTemp = null, cpuPower = null, cpuClock = null, cpuLoad = null, cpuCoreMax = null;
            double? gpuLoad = null, gpuTemp = null, gpuCoreClock = null, gpuMemClock = null, gpuPower = null, gpuFan = null, gpuMemUsed = null, gpuMemTotal = null;
            double? ramUsedPct = null, ramUsedMb = null, ramAvailMb = null;

            var cpuClocks = new List<double>();
            var cpuCoreLoads = new List<double>();

            foreach (var hw in _computer.Hardware)
            {
                if (hw.HardwareType == HardwareType.Cpu)
                {
                    foreach (var s in hw.Sensors)
                    {
                        if (!s.Value.HasValue) continue;
                        double v = s.Value.Value;
                        switch (s.SensorType)
                        {
                            case SensorType.Temperature:
                                if (v <= 1) break;
                                if (IsCpuPackageTemp(s.Name)) cpuTemp = Max(cpuTemp, v);
                                else if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase))
                                    cpuTemp = Max(cpuTemp, v);
                                break;
                            case SensorType.Power:
                                if (s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase))
                                    cpuPower = Max(cpuPower, v);
                                break;
                            case SensorType.Clock:
                                if (v > 0 && (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase)))
                                    cpuClocks.Add(v);
                                break;
                            case SensorType.Load:
                                if (s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase)) cpuLoad = Max(cpuLoad, v);
                                else if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)) cpuCoreLoads.Add(v);
                                break;
                        }
                    }
                }
                else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                {
                    foreach (var s in hw.Sensors)
                    {
                        if (!s.Value.HasValue) continue;
                        double v = s.Value.Value;
                        switch (s.SensorType)
                        {
                            case SensorType.Load:
                                if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("D3D 3D", StringComparison.OrdinalIgnoreCase) || s.Name.Equals("GPU", StringComparison.OrdinalIgnoreCase))
                                    gpuLoad = Max(gpuLoad, v);
                                break;
                            case SensorType.Temperature:
                                if (v <= 1) break;
                                if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase))
                                    gpuTemp = Max(gpuTemp, v);
                                break;
                            case SensorType.Clock:
                                if (v <= 0) break;
                                if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)) gpuCoreClock = Max(gpuCoreClock, v);
                                else if (s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase)) gpuMemClock = Max(gpuMemClock, v);
                                break;
                            case SensorType.Power:
                                if (s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Board", StringComparison.OrdinalIgnoreCase))
                                    gpuPower = Max(gpuPower, v);
                                break;
                            case SensorType.Control:
                                if (s.Name.Contains("Fan", StringComparison.OrdinalIgnoreCase)) gpuFan = Max(gpuFan, v);
                                break;
                            case SensorType.SmallData:
                                if (s.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Dedicated Memory Used", StringComparison.OrdinalIgnoreCase))
                                    gpuMemUsed = Max(gpuMemUsed, v);
                                else if (s.Name.Contains("Memory Total", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Dedicated Memory Total", StringComparison.OrdinalIgnoreCase))
                                    gpuMemTotal = Max(gpuMemTotal, v);
                                break;
                        }
                    }
                }
                else if (hw.HardwareType == HardwareType.Memory)
                {
                    foreach (var s in hw.Sensors)
                    {
                        if (!s.Value.HasValue) continue;
                        double v = s.Value.Value;
                        if (s.SensorType == SensorType.Load && s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase) && !s.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
                            ramUsedPct = Max(ramUsedPct, v);
                        else if (s.SensorType == SensorType.Data)
                        {
                            if (s.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase) && !s.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
                                ramUsedMb = Max(ramUsedMb, v * 1024.0);
                            else if (s.Name.Contains("Memory Available", StringComparison.OrdinalIgnoreCase))
                                ramAvailMb = Max(ramAvailMb, v * 1024.0);
                        }
                    }
                }
            }

            if (cpuClocks.Count > 0) cpuClock = cpuClocks.Average();
            if (cpuCoreLoads.Count > 0) cpuCoreMax = cpuCoreLoads.Max();

            return new HardwareSample
            {
                CpuTemperatureC = Round(cpuTemp, 1),
                CpuPackagePowerW = Round(cpuPower, 1),
                CpuFrequencyMhz = Round(cpuClock, 0),
                CpuTotalLoadPercent = Round(cpuLoad, 1),
                CpuMaxCoreLoadPercent = Round(cpuCoreMax, 1),
                GpuUtilizationPercent = Round(gpuLoad, 1),
                GpuTemperatureC = Round(gpuTemp, 1),
                GpuCoreClockMhz = Round(gpuCoreClock, 0),
                GpuMemoryClockMhz = Round(gpuMemClock, 0),
                GpuPowerW = Round(gpuPower, 1),
                GpuFanPercent = Round(gpuFan, 0),
                GpuMemoryUsedMb = Round(gpuMemUsed, 0),
                GpuMemoryTotalMb = Round(gpuMemTotal, 0),
                RamUsedPercent = Round(ramUsedPct, 1),
                RamUsedMb = Round(ramUsedMb, 0),
                RamAvailableMb = Round(ramAvailMb, 0),
            };
        }
    }

    public IReadOnlyList<SensorAvailability> GetSensorAvailability()
    {
        lock (_lock)
        {
            EnsureOpen();
            return _availability.ToList();
        }
    }

    /// <summary>Returns the GPU hardware names discovered by LibreHardwareMonitor (used for inventory).</summary>
    public IReadOnlyList<string> GetGpuNames()
    {
        lock (_lock)
        {
            EnsureOpen();
            if (_computer == null) return Array.Empty<string>();
            try
            {
                return _computer.Hardware
                    .Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                    .Select(h => h.Name)
                    .ToList();
            }
            catch
            {
                return Array.Empty<string>();
            }
        }
    }

    private void BuildAvailability()
    {
        _availability.Clear();
        if (_computer == null) return;
        var groups = new Dictionary<string, (bool available, List<string> names)>
        {
            ["cpu.temp"] = (false, new()),
            ["cpu.load"] = (false, new()),
            ["cpu.clock"] = (false, new()),
            ["cpu.power"] = (false, new()),
            ["gpu.load"] = (false, new()),
            ["gpu.temp"] = (false, new()),
            ["gpu.clock"] = (false, new()),
            ["gpu.power"] = (false, new()),
            ["gpu.fan"] = (false, new()),
            ["gpu.memory"] = (false, new()),
            ["ram"] = (false, new()),
            ["storage"] = (false, new()),
        };
        try
        {
            foreach (var hw in _computer.Hardware)
            {
                foreach (var s in hw.Sensors)
                {
                    if (!s.Value.HasValue) continue;
                    string? key = null;
                    if (hw.HardwareType == HardwareType.Cpu)
                    {
                        key = s.SensorType switch
                        {
                            SensorType.Temperature => "cpu.temp",
                            SensorType.Load => "cpu.load",
                            SensorType.Clock => "cpu.clock",
                            SensorType.Power => "cpu.power",
                            _ => null,
                        };
                    }
                    else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                    {
                        key = s.SensorType switch
                        {
                            SensorType.Load => "gpu.load",
                            SensorType.Temperature => "gpu.temp",
                            SensorType.Clock => "gpu.clock",
                            SensorType.Power => "gpu.power",
                            SensorType.Control when s.Name.Contains("Fan", StringComparison.OrdinalIgnoreCase) => "gpu.fan",
                            SensorType.SmallData when s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase) => "gpu.memory",
                            _ => null,
                        };
                    }
                    else if (hw.HardwareType == HardwareType.Memory)
                    {
                        key = "ram";
                    }
                    else if (hw.HardwareType == HardwareType.Storage && s.SensorType == SensorType.Temperature)
                    {
                        key = "storage";
                    }
                    if (key != null)
                    {
                        var g = groups[key];
                        g.available = true;
                        if (g.names.Count < 3 && !g.names.Contains(s.Name)) g.names.Add(s.Name);
                        groups[key] = g;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _lastError = ex.GetType().Name + ": " + ex.Message;
        }
        foreach (var kv in groups)
        {
            _availability.Add(new SensorAvailability
            {
                Group = kv.Key,
                Available = kv.Value.available,
                Detail = string.Join(", ", kv.Value.names),
            });
        }
    }

    private static bool IsCpuPackageTemp(string name)
        => name.Contains("Package", StringComparison.OrdinalIgnoreCase)
           || name.Contains("Tctl", StringComparison.OrdinalIgnoreCase)
           || name.Contains("Tdie", StringComparison.OrdinalIgnoreCase)
           || name.Contains("CPU", StringComparison.OrdinalIgnoreCase);

    private static double? Max(double? current, double value) => !current.HasValue || value > current.Value ? value : current;
    private static double? Round(double? v, int digits) => v.HasValue ? Math.Round(v.Value, digits) : null;

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            try { _computer?.Close(); } catch { /* ignore */ }
            _computer = null;
        }
    }

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);
        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var sub in hardware.SubHardware) sub.Accept(this);
        }
        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }
}
