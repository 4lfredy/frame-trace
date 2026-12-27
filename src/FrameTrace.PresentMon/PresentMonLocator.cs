using System.Diagnostics;

namespace FrameTrace.PresentMon;

public sealed record PresentMonInfo
{
    public bool Found { get; init; }
    public string Path { get; init; } = "";
    public string Version { get; init; } = "";
    public string Source { get; init; } = "";
}

/// <summary>Discovers a compatible PresentMon console binary and checks its version.</summary>
public static class PresentMonLocator
{
    public static PresentMonInfo Locate(string? configuredPath = null)
    {
        var candidates = new List<(string path, string source)>();
        if (!string.IsNullOrWhiteSpace(configuredPath))
            candidates.Add((configuredPath!, "settings"));

        string baseDir = AppContext.BaseDirectory;
        candidates.Add((Path.Combine(baseDir, "tools", "PresentMon", "PresentMon.exe"), "bundled"));
        candidates.Add((Path.Combine(baseDir, "PresentMon.exe"), "bundled"));
        candidates.Add((Path.Combine(baseDir, "tools", "PresentMon.exe"), "bundled"));

        try
        {
            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(pathEnv))
            {
                foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    try { candidates.Add((Path.Combine(dir.Trim(), "PresentMon.exe"), "PATH")); } catch { /* ignore */ }
                }
            }
        }
        catch { /* ignore */ }

        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(pf))
        {
            candidates.Add((Path.Combine(pf, "PresentMon", "PresentMon.exe"), "Program Files"));
            candidates.Add((Path.Combine(pf, "PresentMon", "PresentMon.exe"), "Program Files"));
        }

        foreach (var (path, source) in candidates)
        {
            try
            {
                if (File.Exists(path))
                {
                    return new PresentMonInfo { Found = true, Path = Path.GetFullPath(path), Version = GetVersion(path), Source = source };
                }
            }
            catch { /* ignore */ }
        }
        return new PresentMonInfo { Found = false };
    }

    public static string GetVersion(string path)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = path,
                Arguments = "--help",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc != null)
            {
                var outTask = proc.StandardOutput.ReadToEndAsync();
                var errTask = proc.StandardError.ReadToEndAsync();
                if (!proc.WaitForExit(4000))
                {
                    try { proc.Kill(true); } catch { /* ignore */ }
                }
                string output = "";
                try { output = outTask.GetAwaiter().GetResult() + "\n" + errTask.GetAwaiter().GetResult(); } catch { /* ignore */ }
                foreach (var line in output.Split('\n'))
                {
                    string l = line.Trim().TrimStart('\uFEFF');
                    if (l.StartsWith("PresentMon ", StringComparison.OrdinalIgnoreCase))
                        return l.Substring("PresentMon ".Length).Trim();
                }
            }
        }
        catch { /* ignore */ }
        try
        {
            var vi = FileVersionInfo.GetVersionInfo(path);
            return vi.ProductVersion ?? vi.FileVersion ?? "";
        }
        catch { return ""; }
    }
}
