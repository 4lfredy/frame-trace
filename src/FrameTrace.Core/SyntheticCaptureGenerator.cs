using FrameTrace.Domain;

namespace FrameTrace.Core;

public enum SyntheticScenario
{
    Healthy = 0,
    CpuBoundStutter = 1,
    GpuBoundSmooth = 2,
    ThermalThrottling = 3,
    MemoryPressure = 4,
}

/// <summary>Synthetic capture used for the clearly-labelled demo mode and for reproducible tests.</summary>
public sealed record SyntheticCapture
{
    public SyntheticScenario Scenario { get; init; }
    public string ScenarioName { get; init; } = "";
    public string GameName { get; init; } = "Synthetic Demo";
    public string ProcessName { get; init; } = "SyntheticDemo.exe";
    public DateTimeOffset StartedAt { get; init; }
    public List<FrameSample> Frames { get; init; } = new();
    public List<TelemetrySample> Telemetry { get; init; } = new();
}

/// <summary>
/// Generates deterministic synthetic frame-time and telemetry data. Synthetic data is always flagged as
/// synthetic in the session and is never presented as a real hardware measurement.
/// </summary>
public static class SyntheticCaptureGenerator
{
    public static SyntheticCapture Generate(SyntheticScenario scenario, double durationSeconds = 60.0, int seed = 20260101, DateTimeOffset? startedAt = null)
    {
        var rng = new Random(seed);
        var start = startedAt ?? DateTimeOffset.Now;
        var frames = new List<FrameSample>();
        var telemetry = new List<TelemetrySample>();
        double duration = Math.Max(5.0, durationSeconds);

        double t = 0;
        double nextSpikeWindow = scenario switch
        {
            SyntheticScenario.CpuBoundStutter => 6.0,
            SyntheticScenario.ThermalThrottling => 22.0,
            SyntheticScenario.MemoryPressure => 5.0,
            _ => double.MaxValue,
        };
        double spikeEnd = -1;
        double nextSpikeAt = nextSpikeWindow;

        while (t < duration)
        {
            double baseMs;
            double noiseSigma;
            double gpuBusyFactor;
            switch (scenario)
            {
                case SyntheticScenario.Healthy:
                    baseMs = 8.333; noiseSigma = 0.35; gpuBusyFactor = 0.55; break;
                case SyntheticScenario.CpuBoundStutter:
                    baseMs = 11.11; noiseSigma = 0.6; gpuBusyFactor = 0.45; break;
                case SyntheticScenario.GpuBoundSmooth:
                    baseMs = 16.67; noiseSigma = 0.5; gpuBusyFactor = 0.94; break;
                case SyntheticScenario.ThermalThrottling:
                    baseMs = t < 20 ? 10.0 : 10.0 + Math.Min(5.0, (t - 20) * 0.12);
                    noiseSigma = t < 20 ? 0.5 : 0.9; gpuBusyFactor = 0.6; break;
                default: // MemoryPressure
                    baseMs = 13.33; noiseSigma = 0.7; gpuBusyFactor = 0.5; break;
            }

            double ft = baseMs + Gaussian(rng) * noiseSigma;
            if (ft < 1.0) ft = 1.0;

            if (scenario is SyntheticScenario.CpuBoundStutter or SyntheticScenario.ThermalThrottling or SyntheticScenario.MemoryPressure)
            {
                if (t >= nextSpikeAt && spikeEnd < 0)
                {
                    spikeEnd = t + 0.08 + rng.NextDouble() * 0.12;
                }
                if (spikeEnd > 0)
                {
                    if (t < spikeEnd)
                    {
                        ft = scenario switch
                        {
                            SyntheticScenario.CpuBoundStutter => 26 + rng.NextDouble() * 16,
                            SyntheticScenario.ThermalThrottling => 28 + rng.NextDouble() * 10,
                            _ => 30 + rng.NextDouble() * 18,
                        };
                    }
                    else
                    {
                        spikeEnd = -1;
                        nextSpikeAt = t + (scenario == SyntheticScenario.ThermalThrottling ? 3.5 + rng.NextDouble() * 1.5 : 4.5 + rng.NextDouble() * 3.0);
                    }
                }
            }

            frames.Add(new FrameSample
            {
                TimeSeconds = Math.Round(t, 5),
                FrameTimeMs = Math.Round(ft, 3),
                DisplayedFrameTimeMs = Math.Round(ft + 0.2, 3),
                GpuBusyMs = Math.Round(ft * gpuBusyFactor, 3),
                CpuBusyMs = Math.Round(ft * 0.35, 3),
                Dropped = rng.NextDouble() < 0.002,
                ProcessId = 4242,
                Application = "SyntheticDemo.exe",
            });
            t += ft / 1000.0;
        }

        int seconds = (int)Math.Ceiling(duration);
        for (int i = 0; i < seconds; i++)
        {
            double s = i;
            double cpu, cpuCore, cpuFreq, cpuTemp, cpuPower, gpu, gpuTemp, gpuClock, gpuMemUsed, ramUsedPct, commitPct, disk, procCpu, procWs;
            switch (scenario)
            {
                case SyntheticScenario.Healthy:
                    cpu = 34 + 6 * Math.Sin(s / 7.0) + Gaussian(rng) * 1.5;
                    cpuCore = cpu + 18;
                    cpuFreq = 4250 + 60 * Math.Sin(s / 9.0);
                    cpuTemp = 62 + 3 * Math.Sin(s / 10.0);
                    cpuPower = 65 + 8 * Math.Sin(s / 8.0);
                    gpu = 68 + 8 * Math.Sin(s / 5.0);
                    gpuTemp = 66 + 2 * Math.Sin(s / 11.0);
                    gpuClock = 1900 + 30 * Math.Sin(s / 6.0);
                    gpuMemUsed = 5200;
                    ramUsedPct = 46 + 2 * Math.Sin(s / 13.0);
                    commitPct = 55;
                    disk = 3 + Math.Abs(Gaussian(rng));
                    procCpu = 28;
                    procWs = 4200;
                    break;
                case SyntheticScenario.CpuBoundStutter:
                    cpu = 91 + 4 * Math.Sin(s / 6.0) + Gaussian(rng);
                    cpuCore = 97 + 1.5 * Math.Sin(s / 4.0);
                    cpuFreq = 4050 + 40 * Math.Sin(s / 8.0);
                    cpuTemp = 79 + 2 * Math.Sin(s / 9.0);
                    cpuPower = 98 + 6 * Math.Sin(s / 5.0);
                    gpu = 54 + 6 * Math.Sin(s / 5.0);
                    gpuTemp = 68 + 2 * Math.Sin(s / 10.0);
                    gpuClock = 1880 + 25 * Math.Sin(s / 7.0);
                    gpuMemUsed = 4900;
                    ramUsedPct = 58 + 2 * Math.Sin(s / 12.0);
                    commitPct = 63;
                    disk = 6 + Math.Abs(Gaussian(rng)) * 2;
                    procCpu = 82;
                    procWs = 5100;
                    break;
                case SyntheticScenario.GpuBoundSmooth:
                    cpu = 42 + 5 * Math.Sin(s / 8.0) + Gaussian(rng);
                    cpuCore = 60 + 4 * Math.Sin(s / 6.0);
                    cpuFreq = 4300 + 50 * Math.Sin(s / 9.0);
                    cpuTemp = 64 + 2 * Math.Sin(s / 10.0);
                    cpuPower = 72 + 6 * Math.Sin(s / 7.0);
                    gpu = 97 + 1.5 * Math.Sin(s / 4.0);
                    gpuTemp = 76 + 1.5 * Math.Sin(s / 9.0);
                    gpuClock = 1950 + 20 * Math.Sin(s / 6.0);
                    gpuMemUsed = 6800;
                    ramUsedPct = 52 + 2 * Math.Sin(s / 14.0);
                    commitPct = 60;
                    disk = 2 + Math.Abs(Gaussian(rng)) * 0.6;
                    procCpu = 38;
                    procWs = 6200;
                    break;
                case SyntheticScenario.ThermalThrottling:
                    cpuFreq = s < 20 ? 4500 : 4500 - Math.Min(900, (s - 20) * 45);
                    cpuTemp = Math.Min(97, 70 + s * 0.45);
                    cpu = 86 + 4 * Math.Sin(s / 6.0) + Gaussian(rng);
                    cpuCore = 94 + 2 * Math.Sin(s / 5.0);
                    cpuPower = s < 20 ? 95 : 80;
                    gpu = 72 + 5 * Math.Sin(s / 5.0);
                    gpuTemp = 74 + 2 * Math.Sin(s / 10.0);
                    gpuClock = 1900 + 25 * Math.Sin(s / 7.0);
                    gpuMemUsed = 5400;
                    ramUsedPct = 55 + 2 * Math.Sin(s / 12.0);
                    commitPct = 62;
                    disk = 4 + Math.Abs(Gaussian(rng));
                    procCpu = 78;
                    procWs = 4800;
                    break;
                default: // MemoryPressure
                    double ramp = Math.Min(1.0, s / 40.0);
                    ramUsedPct = 78 + 18 * ramp + 1.5 * Math.Sin(s / 5.0);
                    commitPct = 90 + 7 * ramp;
                    cpu = 55 + 5 * Math.Sin(s / 7.0) + Gaussian(rng);
                    cpuCore = 72 + 4 * Math.Sin(s / 6.0);
                    cpuFreq = 4200 + 40 * Math.Sin(s / 8.0);
                    cpuTemp = 72 + 2 * Math.Sin(s / 9.0);
                    cpuPower = 82 + 5 * Math.Sin(s / 6.0);
                    gpu = 65 + 6 * Math.Sin(s / 5.0);
                    gpuTemp = 71 + 2 * Math.Sin(s / 10.0);
                    gpuClock = 1890 + 25 * Math.Sin(s / 7.0);
                    gpuMemUsed = 5600;
                    disk = 25 + Math.Abs(Gaussian(rng)) * 8;
                    procCpu = 48;
                    procWs = 9500;
                    break;
            }

            const double ramTotalMb = 32768;
            telemetry.Add(new TelemetrySample
            {
                Timestamp = start.AddSeconds(s),
                CpuTotalPercent = Math.Round(Math.Clamp(cpu, 0, 100), 1),
                CpuMaxCorePercent = Math.Round(Math.Clamp(cpuCore, 0, 100), 1),
                CpuFrequencyMhz = Math.Round(cpuFreq, 0),
                CpuTemperatureC = Math.Round(Math.Clamp(cpuTemp, 20, 105), 1),
                CpuPackagePowerW = Math.Round(Math.Clamp(cpuPower, 5, 300), 1),
                GpuUtilizationPercent = Math.Round(Math.Clamp(gpu, 0, 100), 1),
                GpuTemperatureC = Math.Round(Math.Clamp(gpuTemp, 20, 100), 1),
                GpuCoreClockMhz = Math.Round(gpuClock, 0),
                GpuMemoryClockMhz = 9500,
                GpuPowerW = Math.Round(60 + gpu * 1.6, 1),
                GpuFanPercent = Math.Round(Math.Clamp(30 + gpuTemp * 0.5, 0, 100), 0),
                GpuMemoryUsedMb = gpuMemUsed,
                GpuMemoryTotalMb = 8192,
                RamUsedMb = Math.Round(ramTotalMb * ramUsedPct / 100.0, 0),
                RamTotalMb = ramTotalMb,
                RamAvailableMb = Math.Round(ramTotalMb * (100 - ramUsedPct) / 100.0, 0),
                CommitUsedMb = Math.Round(ramTotalMb * commitPct / 100.0, 0),
                CommitLimitMb = ramTotalMb,
                DiskReadMBps = Math.Round(disk * 0.6, 1),
                DiskWriteMBps = Math.Round(disk * 0.4, 1),
                DiskActivePercent = Math.Round(Math.Clamp(disk, 0, 100), 1),
                NetworkRxKbps = Math.Round(40 + 15 * Math.Sin(s / 3.0), 1),
                NetworkTxKbps = Math.Round(12 + 5 * Math.Sin(s / 4.0), 1),
                ProcessCpuPercent = Math.Round(Math.Clamp(procCpu + Gaussian(rng) * 2, 0, 100), 1),
                ProcessWorkingSetMb = procWs,
            });
        }

        return new SyntheticCapture
        {
            Scenario = scenario,
            ScenarioName = scenario.ToString(),
            GameName = "Synthetic Demo — " + scenario,
            ProcessName = "SyntheticDemo.exe",
            StartedAt = start,
            Frames = frames,
            Telemetry = telemetry,
        };
    }

    private static double Gaussian(Random rng)
    {
        double u1 = 1.0 - rng.NextDouble();
        double u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }
}
