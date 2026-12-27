using System.Runtime.InteropServices;
using System.Text;
using FrameTrace.Domain;
using Microsoft.Win32;

namespace FrameTrace.Hardware;

/// <summary>
/// One-time hardware/OS inventory. Uses the registry, SMBIOS firmware tables, display APIs and storage
/// property queries — no WMI polling. Values that cannot be determined are left empty.
/// </summary>
public static class HardwareInventoryProvider
{
    public static HardwareInfo Collect(LibreHardwareMonitorCollector? lhm = null)
    {
        var info = new HardwareInfo { CapturedAt = DateTimeOffset.Now };
        try
        {
            string cpuName = ReadCpuName();
            var (physical, logical) = ReadCoreCounts();
            string gpuName = ReadGpuName(lhm);
            var (ramTotalGb, ramConfig) = ReadRam();
            var storage = ReadStorage();
            string windows = ReadWindowsVersion();
            string power = ReadPowerProfile();
            string board = ReadMotherboard();
            var (w, h, hz) = ReadDisplay();
            double? gpuMemMb = null;
            try
            {
                if (lhm != null)
                {
                    var sample = lhm.Collect();
                    gpuMemMb = sample.GpuMemoryTotalMb;
                }
            }
            catch { /* ignore */ }

            info = info with
            {
                CpuName = cpuName,
                CpuPhysicalCores = physical,
                CpuLogicalProcessors = logical,
                GpuName = gpuName,
                GpuMemoryTotalMb = gpuMemMb,
                RamTotalGb = ramTotalGb,
                RamConfiguration = ramConfig,
                StorageDevices = storage,
                WindowsVersion = windows,
                PowerProfile = power,
                Motherboard = board,
                DisplayWidth = w,
                DisplayHeight = h,
                RefreshRateHz = hz,
            };
        }
        catch
        {
            // keep whatever was collected
        }
        return info;
    }

    private static string ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? "";
        }
        catch { return ""; }
    }

    private static (int physical, int logical) ReadCoreCounts()
    {
        int logical = Environment.ProcessorCount;
        int physical = 0;
        try
        {
            int len = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref len);
            if (len > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    if (GetLogicalProcessorInformationEx(0, buf, ref len))
                    {
                        int offset = 0;
                        while (offset < len)
                        {
                            int relationship = Marshal.ReadInt32(buf, offset);
                            int size = Marshal.ReadInt32(buf, offset + 4);
                            if (size <= 0) break;
                            if (relationship == 0) physical++;
                            offset += size;
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        catch { /* ignore */ }
        if (physical == 0) physical = logical;
        return (physical, logical);
    }

    private static string ReadGpuName(LibreHardwareMonitorCollector? lhm)
    {
        try
        {
            if (lhm != null)
            {
                var names = lhm.GetGpuNames();
                if (names.Count > 0) return string.Join(" / ", names.Distinct());
            }
        }
        catch { /* ignore */ }
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000");
            return (key?.GetValue("DriverDesc") as string)?.Trim() ?? "";
        }
        catch { return ""; }
    }

    private static (double totalGb, string config) ReadRam()
    {
        double totalGb = 0;
        try
        {
            var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (GlobalMemoryStatusEx(ref mem)) totalGb = Math.Round(mem.ullTotalPhys / 1073741824.0, 1);
        }
        catch { /* ignore */ }

        try
        {
            var slots = ReadSmbiosMemorySlots();
            if (slots.Count > 0)
            {
                var populated = slots.Where(s => s.SizeMb > 0).ToList();
                if (populated.Count > 0)
                {
                    double sumGb = populated.Sum(s => s.SizeMb) / 1024.0;
                    bool uniform = populated.Select(s => (s.SizeMb, s.Speed, s.Type)).Distinct().Count() == 1;
                    string type = populated[0].Type;
                    int speed = populated[0].Speed;
                    if (uniform)
                    {
                        string sizeStr = (populated[0].SizeMb / 1024.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                        string speedStr = speed > 0 ? "-" + speed : "";
                        return (totalGb > 0 ? totalGb : Math.Round(sumGb, 1), $"{populated.Count} × {sizeStr} GB {type}{speedStr}");
                    }
                    return (totalGb > 0 ? totalGb : Math.Round(sumGb, 1), $"{populated.Count} slots, {sumGb:0.#} GB {type}");
                }
            }
        }
        catch { /* ignore */ }

        return (totalGb, totalGb > 0 ? totalGb.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " GB" : "");
    }

    private static List<(int SizeMb, int Speed, string Type)> ReadSmbiosMemorySlots()
    {
        var result = new List<(int, int, string)>();
        byte[]? raw = GetSmbiosRaw();
        if (raw == null || raw.Length < 16) return result;
        int offset = 8;
        while (offset + 4 <= raw.Length)
        {
            byte type = raw[offset];
            byte length = raw[offset + 1];
            if (length < 4) break;
            if (type == 17 && offset + length <= raw.Length)
            {
                int size = BitConverter.ToUInt16(raw, offset + 0x0C);
                int sizeMb = 0;
                if (size == 0x7FFF && length >= 0x20)
                {
                    uint ext = BitConverter.ToUInt32(raw, offset + 0x1C);
                    sizeMb = (int)(ext & 0x7FFFFFFF); // extended size is in MB
                }
                else if (size != 0 && size != 0xFFFF)
                {
                    sizeMb = (size & 0x8000) != 0 ? (size & 0x7FFF) / 1024 : size;
                }
                int speed = length >= 0x17 ? BitConverter.ToUInt16(raw, offset + 0x15) : 0;
                if (length >= 0x22)
                {
                    int configured = BitConverter.ToUInt16(raw, offset + 0x20);
                    if (configured > 0) speed = configured;
                }
                byte memType = length >= 0x13 ? raw[offset + 0x12] : (byte)0;
                result.Add((sizeMb, speed, MemoryTypeName(memType)));
            }
            // skip formatted area + string set
            int next = offset + length;
            while (next + 1 < raw.Length && !(raw[next] == 0 && raw[next + 1] == 0)) next++;
            next += 2;
            if (next <= offset) break;
            offset = next;
        }
        return result;
    }

    private static string MemoryTypeName(byte t) => t switch
    {
        0x18 => "DDR3",
        0x1A => "DDR4",
        0x1B => "LPDDR",
        0x1C => "LPDDR2",
        0x1D => "LPDDR3",
        0x1E => "LPDDR4",
        0x20 => "HBM",
        0x21 => "HBM2",
        0x22 => "DDR5",
        0x23 => "LPDDR5",
        0x24 => "HBM3",
        _ => "RAM",
    };

    private static byte[]? GetSmbiosRaw()
    {
        try
        {
            uint size = GetSystemFirmwareTable(0x52534D42, 0, IntPtr.Zero, 0);
            if (size == 0) return null;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                uint got = GetSystemFirmwareTable(0x52534D42, 0, buf, size);
                if (got == 0) return null;
                byte[] data = new byte[got];
                Marshal.Copy(buf, data, 0, (int)got);
                return data;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return null; }
    }

    private static List<string> ReadStorage()
    {
        var list = new List<string>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                double gb = d.TotalSize / 1073741824.0;
                string model = QueryStorageModel(d.Name.TrimEnd('\\'));
                string label = string.IsNullOrWhiteSpace(model) ? "Drive" : model;
                list.Add($"{label} ({d.Name.TrimEnd('\\')}, {gb:0} GB)");
            }
        }
        catch { /* ignore */ }
        return list;
    }

    private static string QueryStorageModel(string root)
    {
        IntPtr handle = CreateFileW(@"\\.\" + root, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return "";
        try
        {
            int inSize = 12;
            IntPtr inBuf = Marshal.AllocHGlobal(inSize);
            IntPtr outBuf = Marshal.AllocHGlobal(1024);
            try
            {
                for (int i = 0; i < inSize; i++) Marshal.WriteByte(inBuf, i, 0);
                if (!DeviceIoControl(handle, 0x002D1400, inBuf, (uint)inSize, outBuf, 1024, out uint returned, IntPtr.Zero) || returned < 36)
                    return "";
                int vendorOff = Marshal.ReadInt32(outBuf, 12);
                int productOff = Marshal.ReadInt32(outBuf, 16);
                string vendor = ReadAnsi(outBuf, vendorOff, (int)returned);
                string product = ReadAnsi(outBuf, productOff, (int)returned);
                string combined = (vendor + " " + product).Trim();
                return combined;
            }
            finally
            {
                Marshal.FreeHGlobal(inBuf);
                Marshal.FreeHGlobal(outBuf);
            }
        }
        catch { return ""; }
        finally { CloseHandle(handle); }
    }

    private static string ReadAnsi(IntPtr buf, int offset, int total)
    {
        if (offset <= 0 || offset >= total) return "";
        var sb = new StringBuilder();
        for (int i = offset; i < total && sb.Length < 64; i++)
        {
            byte b = Marshal.ReadByte(buf, i);
            if (b == 0) break;
            sb.Append((char)b);
        }
        return sb.ToString().Trim();
    }

    private static string ReadWindowsVersion()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key == null) return Environment.OSVersion.VersionString;
            string product = key.GetValue("ProductName") as string ?? "Windows";
            string display = key.GetValue("DisplayVersion") as string ?? "";
            string build = key.GetValue("CurrentBuildNumber") as string ?? "";
            object? ubrObj = key.GetValue("UBR");
            string ubr = ubrObj != null ? "." + ubrObj : "";
            return $"{product} {display} (Build {build}{ubr})".Replace("  ", " ").Trim();
        }
        catch { return Environment.OSVersion.VersionString; }
    }

    private static string ReadPowerProfile()
    {
        try
        {
            uint res = PowerGetActiveScheme(IntPtr.Zero, out IntPtr ptr);
            if (res != 0 || ptr == IntPtr.Zero) return "";
            try
            {
                Guid g = Marshal.PtrToStructure<Guid>(ptr);
                return g.ToString().ToLowerInvariant() switch
                {
                    "381b4222-f694-41f0-9685-ff5bb260df2e" => "Balanced",
                    "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" => "High performance",
                    "a1841308-3541-4fab-bc81-f71556f20b4a" => "Power saver",
                    _ => "Custom",
                };
            }
            finally { LocalFree(ptr); }
        }
        catch { return ""; }
    }

    private static string ReadMotherboard()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            if (key == null) return "";
            string m = (key.GetValue("BaseBoardManufacturer") as string ?? "").Trim();
            string p = (key.GetValue("BaseBoardProduct") as string ?? "").Trim();
            return (m + " " + p).Trim();
        }
        catch { return ""; }
    }

    private static (int width, int height, int hz) ReadDisplay()
    {
        try
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (EnumDisplaySettings(null, -1, ref dm))
                return ((int)dm.dmPelsWidth, (int)dm.dmPelsHeight, (int)dm.dmDisplayFrequency);
        }
        catch { /* ignore */ }
        return (0, 0, 0);
    }

    // ------------------------------------------------------------------ native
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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref int returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(uint providerSignature, uint tableId, IntPtr buffer, uint bufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize, IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);
}
