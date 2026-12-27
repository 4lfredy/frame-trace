using System.Globalization;
using FrameTrace.Domain;

namespace FrameTrace.PresentMon;

/// <summary>Column index map for a PresentMon CSV header. Supports both v1 and v2 metric layouts.</summary>
public sealed class PresentMonCsvColumns
{
    public int Application { get; set; } = -1;
    public int ProcessId { get; set; } = -1;
    public int TimeSeconds { get; set; } = -1;
    public int TimeMs { get; set; } = -1;
    public int FrameTime { get; set; } = -1;
    public int DisplayedFrameTime { get; set; } = -1;
    public int GpuBusy { get; set; } = -1;
    public int GpuTime { get; set; } = -1;
    public int CpuBusy { get; set; } = -1;
    public int Dropped { get; set; } = -1;
    public bool IsV2 { get; set; }
    public int ColumnCount { get; set; }
}

/// <summary>
/// Structured PresentMon CSV parser. It maps columns by header name (never by fixed position) so it works
/// across PresentMon releases and option combinations. Malformed rows are skipped, never guessed.
/// </summary>
public static class PresentMonCsvParser
{
    public static PresentMonCsvColumns? ParseHeader(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var parts = SplitCsv(line);
        var cols = new PresentMonCsvColumns { ColumnCount = parts.Count };
        for (int i = 0; i < parts.Count; i++)
        {
            string name = parts[i].Trim().Trim('"');
            switch (name.ToLowerInvariant())
            {
                case "application": cols.Application = i; break;
                case "processid": cols.ProcessId = i; break;
                case "timeinseconds": cols.TimeSeconds = i; break;
                case "cpustarttime": cols.TimeMs = i; cols.IsV2 = true; break;
                case "msbetweenpresents": cols.FrameTime = i; break;
                case "frametime": cols.FrameTime = i; cols.IsV2 = true; break;
                case "msbetweendisplaychange": cols.DisplayedFrameTime = i; break;
                case "displayedtime": cols.DisplayedFrameTime = i; break;
                case "msgpuactive": cols.GpuBusy = i; break;
                case "gpubusy": cols.GpuBusy = i; break;
                case "gputime": cols.GpuTime = i; break;
                case "msgputime": cols.GpuTime = i; break;
                case "msinpresentapi": cols.CpuBusy = i; break;
                case "cpubusy": cols.CpuBusy = i; break;
                case "dropped": cols.Dropped = i; break;
            }
        }
        if (cols.FrameTime < 0) return null;
        if (cols.TimeSeconds < 0 && cols.TimeMs < 0) return null;
        return cols;
    }

    public static FrameSample? ParseRow(string line, PresentMonCsvColumns cols)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var parts = SplitCsv(line);
        if (parts.Count < cols.ColumnCount) return null;
        if (!TryDouble(parts, cols.FrameTime, out double frameTime) || frameTime <= 0 || !double.IsFinite(frameTime)) return null;

        double timeSeconds;
        if (cols.TimeSeconds >= 0 && TryDouble(parts, cols.TimeSeconds, out double ts))
        {
            timeSeconds = ts;
        }
        else if (cols.TimeMs >= 0 && TryDouble(parts, cols.TimeMs, out double tms))
        {
            timeSeconds = tms / 1000.0;
        }
        else
        {
            return null;
        }

        double? displayed = TryDouble(parts, cols.DisplayedFrameTime, out double d) && d > 0 ? d : null;
        double? gpuBusy = TryDouble(parts, cols.GpuBusy, out double gb) && gb >= 0 ? gb : null;
        double? gpuTime = TryDouble(parts, cols.GpuTime, out double gt) && gt >= 0 ? gt : null;
        double? cpuBusy = TryDouble(parts, cols.CpuBusy, out double cb) && cb >= 0 ? cb : null;
        bool dropped = false;
        if (cols.Dropped >= 0 && cols.Dropped < parts.Count)
        {
            string dv = parts[cols.Dropped].Trim().Trim('"').ToLowerInvariant();
            dropped = dv == "1" || dv == "true";
        }
        int pid = 0;
        if (cols.ProcessId >= 0 && cols.ProcessId < parts.Count) int.TryParse(parts[cols.ProcessId].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out pid);
        string app = cols.Application >= 0 && cols.Application < parts.Count ? parts[cols.Application].Trim().Trim('"') : "";

        return new FrameSample
        {
            TimeSeconds = timeSeconds,
            FrameTimeMs = frameTime,
            DisplayedFrameTimeMs = displayed,
            GpuBusyMs = gpuBusy,
            GpuTimeMs = gpuTime,
            CpuBusyMs = cpuBusy,
            Dropped = dropped,
            ProcessId = pid,
            Application = app,
        };
    }

    public static List<FrameSample> ParseFile(string path)
    {
        var frames = new List<FrameSample>();
        if (!File.Exists(path)) return frames;
        PresentMonCsvColumns? cols = null;
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(fs);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (cols == null)
            {
                cols = ParseHeader(line);
                if (cols == null) return frames;
                continue;
            }
            var sample = ParseRow(line, cols);
            if (sample != null) frames.Add(sample);
        }
        return frames;
    }

    public static int CountDataLines(string path)
    {
        try
        {
            if (!File.Exists(path)) return 0;
            int count = 0;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (!string.IsNullOrWhiteSpace(line)) count++;
            }
            return Math.Max(0, count - 1);
        }
        catch
        {
            return 0;
        }
    }

    private static List<string> SplitCsv(string line)
    {
        var result = new List<string>();
        var sb = new System.Text.StringBuilder();
        bool inQuotes = false;
        foreach (char c in line)
        {
            if (c == '"') { inQuotes = !inQuotes; continue; }
            if (c == ',' && !inQuotes) { result.Add(sb.ToString()); sb.Clear(); continue; }
            sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }

    private static bool TryDouble(List<string> parts, int index, out double value)
    {
        value = 0;
        if (index < 0 || index >= parts.Count) return false;
        string s = parts[index].Trim().Trim('"');
        if (s.Length == 0 || s.Equals("N/A", StringComparison.OrdinalIgnoreCase)) return false;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
