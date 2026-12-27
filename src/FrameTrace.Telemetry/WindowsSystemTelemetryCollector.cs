using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using FrameTrace.Domain;

namespace FrameTrace.Telemetry;

/// <summary>
/// Windows telemetry collector. Uses GetSystemTimes / NtQuerySystemInformation for CPU (total and per-core),
/// CallNtPowerInformation for CPU frequency, GlobalMemoryStatusEx for memory, Process counters for the captured
/// process, NetworkInterface statistics for throughput and (optionally) PerformanceCounter for disk activity.
/// No WMI queries are used. Every value is nullable and stays null when it cannot be measured.
/// </summary>
public sealed class WindowsSystemTelemetryCollector : ISystemTelemetryCollector
{
    private readonly object _lock = new();
    private readonly int _coreCount = Math.Max(1, Environment.ProcessorCount);

    private ulong _prevIdle, _prevKernel, _prevUser;
    private bool _hasCpuPrev;
    private long[]? _prevCoreIdle;
    private long[]? _prevCoreTotal;

    private long _prevNetRx = -1, _prevNetTx = -1;
    private DateTime _prevNetAt;

    private Process? _trackedProcess;
    private int _trackedPid = -1;
    private TimeSpan _prevProcCpu;
    private DateTime _prevProcAt;

    private PerformanceCounter? _diskRead, _diskWrite, _diskTime;
    private bool _diskInitTried;

    public TelemetrySample Collect(int? processId = null)
    {
        lock (_lock)
        {
            var now = DateTimeOffset.Now;
            var wall = DateTime.UtcNow;

            var (cpuTotal, cpuMaxCore) = ReadCpu();
            double? cpuFreq = ReadCpuFrequency();
            var (ramUsedMb, ramTotalMb, ramAvailMb, commitUsedMb, commitLimitMb) = ReadMemory();
            var (procCpu, procWs) = ReadProcess(processId, wall);
            var (rxKbps, txKbps) = ReadNetwork(wall);
            var (diskRead, diskWrite, diskActive) = ReadDisk();

            return new TelemetrySample
            {
                Timestamp = now,
                CpuTotalPercent = cpuTotal,
                CpuMaxCorePercent = cpuMaxCore,
                CpuFrequencyMhz = cpuFreq,
                RamUsedMb = ramUsedMb,
                RamTotalMb = ramTotalMb,
                RamAvailableMb = ramAvailMb,
                CommitUsedMb = commitUsedMb,
                CommitLimitMb = commitLimitMb,
                ProcessCpuPercent = procCpu,
                ProcessWorkingSetMb = procWs,
                NetworkRxKbps = rxKbps,
                NetworkTxKbps = txKbps,
                DiskReadMBps = diskRead,
                DiskWriteMBps = diskWrite,
                DiskActivePercent = diskActive,
            };
        }
    }

    // ------------------------------------------------------------------ CPU
    private (double? total, double? maxCore) ReadCpu()
    {
        double? total = null;
        if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            ulong idle = ToUlong(idleFt), kernel = ToUlong(kernelFt), user = ToUlong(userFt);
            if (_hasCpuPrev)
            {
                ulong dIdle = idle - _prevIdle;
                ulong dKernel = kernel - _prevKernel;
                ulong dUser = user - _prevUser;
                ulong dTotal = dKernel + dUser;
                if (dTotal > 0)
                {
                    double busy = (double)(dTotal - dIdle) / dTotal * 100.0;
                    total = Math.Round(Math.Clamp(busy, 0, 100), 1);
                }
            }
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user; _hasCpuPrev = true;
        }

        double? maxCore = null;
        try
        {
            int size = Marshal.SizeOf<SystemProcessorPerformanceInformation>();
            int needed = size * _coreCount;
            IntPtr buffer = Marshal.AllocHGlobal(needed);
            try
            {
                int status = NtQuerySystemInformation(8, buffer, needed, out _);
                if (status == 0)
                {
                    var curIdle = new long[_coreCount];
                    var curTotal = new long[_coreCount];
                    double max = 0;
                    bool any = false;
                    for (int i = 0; i < _coreCount; i++)
                    {
                        var info = Marshal.PtrToStructure<SystemProcessorPerformanceInformation>(buffer + i * size);
                        curIdle[i] = info.IdleTime;
                        curTotal[i] = info.KernelTime + info.UserTime;
                        if (_prevCoreIdle != null && _prevCoreTotal != null)
                        {
                            long dIdle = curIdle[i] - _prevCoreIdle[i];
                            long dTotal = curTotal[i] - _prevCoreTotal[i];
                            if (dTotal > 0)
                            {
                                double busy = (double)(dTotal - dIdle) / dTotal * 100.0;
                                if (busy > max) max = busy;
                                any = true;
                            }
                        }
                    }
                    _prevCoreIdle = curIdle;
                    _prevCoreTotal = curTotal;
                    if (any) maxCore = Math.Round(Math.Clamp(max, 0, 100), 1);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            // per-core data unavailable; leave null
        }

        return (total, maxCore);
    }

    private double? ReadCpuFrequency()
    {
        try
        {
            int size = Marshal.SizeOf<ProcessorPowerInformation>();
            int needed = size * _coreCount;
            IntPtr buffer = Marshal.AllocHGlobal(needed);
            try
            {
                uint status = CallNtPowerInformation(11, IntPtr.Zero, 0, buffer, (uint)needed);
                if (status != 0) return null;
                double sum = 0;
                for (int i = 0; i < _coreCount; i++)
                {
                    var info = Marshal.PtrToStructure<ProcessorPowerInformation>(buffer + i * size);
                    sum += info.CurrentMhz;
                }
                double avg = sum / _coreCount;
                return avg > 0 ? Math.Round(avg, 0) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ memory
    private static (double? usedMb, double? totalMb, double? availMb, double? commitUsedMb, double? commitLimitMb) ReadMemory()
    {
        try
        {
            var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (!GlobalMemoryStatusEx(ref mem)) return (null, null, null, null, null);
            double totalMb = mem.ullTotalPhys / 1048576.0;
            double availMb = mem.ullAvailPhys / 1048576.0;
            double usedMb = totalMb - availMb;
            double commitLimitMb = mem.ullTotalPageFile / 1048576.0;
            double commitUsedMb = (mem.ullTotalPageFile - mem.ullAvailPageFile) / 1048576.0;
            return (Math.Round(usedMb, 0), Math.Round(totalMb, 0), Math.Round(availMb, 0), Math.Round(commitUsedMb, 0), Math.Round(commitLimitMb, 0));
        }
        catch
        {
            return (null, null, null, null, null);
        }
    }

    // ------------------------------------------------------------------ process
    private (double? cpuPercent, double? workingSetMb) ReadProcess(int? processId, DateTime wall)
    {
        if (!processId.HasValue || processId <= 0) return (null, null);
        try
        {
            if (_trackedProcess == null || _trackedPid != processId.Value)
            {
                _trackedProcess?.Dispose();
                _trackedProcess = Process.GetProcessById(processId.Value);
                _trackedPid = processId.Value;
                _prevProcCpu = SafeCpuTime(_trackedProcess);
                _prevProcAt = wall;
                return (null, Math.Round(_trackedProcess.WorkingSet64 / 1048576.0, 0));
            }
            if (_trackedProcess.HasExited)
            {
                _trackedProcess.Dispose();
                _trackedProcess = null;
                _trackedPid = -1;
                return (null, null);
            }
            _trackedProcess.Refresh();
            var cpu = SafeCpuTime(_trackedProcess);
            double elapsed = (wall - _prevProcAt).TotalSeconds;
            double? pct = null;
            if (elapsed > 0.05)
            {
                double cpuSeconds = (cpu - _prevProcCpu).TotalSeconds;
                pct = Math.Round(Math.Clamp(cpuSeconds / elapsed / _coreCount * 100.0, 0, 100), 1);
            }
            _prevProcCpu = cpu;
            _prevProcAt = wall;
            return (pct, Math.Round(_trackedProcess.WorkingSet64 / 1048576.0, 0));
        }
        catch
        {
            _trackedProcess?.Dispose();
            _trackedProcess = null;
            _trackedPid = -1;
            return (null, null);
        }
    }

    private static TimeSpan SafeCpuTime(Process p)
    {
        try { return p.TotalProcessorTime; } catch { return TimeSpan.Zero; }
    }

    // ------------------------------------------------------------------ network
    private (double? rxKbps, double? txKbps) ReadNetwork(DateTime wall)
    {
        try
        {
            long rx = 0, tx = 0;
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var stats = nic.GetIPv4Statistics();
                rx += stats.BytesReceived;
                tx += stats.BytesSent;
            }
            double? rxKbps = null, txKbps = null;
            if (_prevNetRx >= 0 && _prevNetAt != default)
            {
                double dt = (wall - _prevNetAt).TotalSeconds;
                if (dt > 0.05)
                {
                    rxKbps = Math.Round(Math.Max(0, rx - _prevNetRx) / dt / 1024.0, 1);
                    txKbps = Math.Round(Math.Max(0, tx - _prevNetTx) / dt / 1024.0, 1);
                }
            }
            _prevNetRx = rx; _prevNetTx = tx; _prevNetAt = wall;
            return (rxKbps, txKbps);
        }
        catch
        {
            return (null, null);
        }
    }

    // ------------------------------------------------------------------ disk
    private (double? readMBps, double? writeMBps, double? activePercent) ReadDisk()
    {
        if (!_diskInitTried)
        {
            _diskInitTried = true;
            try
            {
                _diskRead = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total", true);
                _diskWrite = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total", true);
                _diskTime = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total", true);
                _ = _diskRead.NextValue();
                _ = _diskWrite.NextValue();
                _ = _diskTime.NextValue();
            }
            catch
            {
                _diskRead?.Dispose(); _diskWrite?.Dispose(); _diskTime?.Dispose();
                _diskRead = _diskWrite = _diskTime = null;
            }
        }
        if (_diskRead == null || _diskWrite == null || _diskTime == null) return (null, null, null);
        try
        {
            double read = _diskRead.NextValue() / 1048576.0;
            double write = _diskWrite.NextValue() / 1048576.0;
            double active = Math.Clamp(_diskTime.NextValue(), 0, 100);
            return (Math.Round(read, 2), Math.Round(write, 2), Math.Round(active, 1));
        }
        catch
        {
            return (null, null, null);
        }
    }

    private static ulong ToUlong(System.Runtime.InteropServices.ComTypes.FILETIME ft)
        => ((ulong)(uint)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;

    // ------------------------------------------------------------------ native
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemProcessorPerformanceInformation
    {
        public long IdleTime;
        public long KernelTime;
        public long UserTime;
        public long DpcTime;
        public long InterruptTime;
        public uint InterruptCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessorPowerInformation
    {
        public uint Number;
        public uint MaxMhz;
        public uint CurrentMhz;
        public uint MhzLimit;
        public uint MaxIdleState;
        public uint CurrentIdleState;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out System.Runtime.InteropServices.ComTypes.FILETIME idleTime, out System.Runtime.InteropServices.ComTypes.FILETIME kernelTime, out System.Runtime.InteropServices.ComTypes.FILETIME userTime);

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int systemInformationClass, IntPtr systemInformation, int systemInformationLength, out int returnLength);

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern uint CallNtPowerInformation(int informationLevel, IntPtr inputBuffer, uint inputBufferSize, IntPtr outputBuffer, uint outputBufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);
}
