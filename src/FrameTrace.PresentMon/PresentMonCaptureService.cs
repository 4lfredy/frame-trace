using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using System.Text;
using FrameTrace.Domain;

namespace FrameTrace.PresentMon;

public sealed record PresentMonCaptureRequest
{
    public string PresentMonPath { get; init; } = "";
    public int ProcessId { get; init; }
    public string ProcessName { get; init; } = "";
    public TimeSpan Duration { get; init; } = TimeSpan.FromSeconds(60);
    public string OutputCsvPath { get; init; } = "";
    public string SessionName { get; init; } = "FrameTrace";
    public bool StopExistingSession { get; init; } = true;
    public bool TerminateOnProcessExit { get; init; } = true;
}

public sealed record PresentMonCaptureProgress
{
    public int FramesCaptured { get; init; }
    public double ElapsedSeconds { get; init; }
    public double DurationSeconds { get; init; }
    public string StatusLine { get; init; } = "";
}

public sealed record PresentMonCaptureResult
{
    public List<FrameSample> Frames { get; init; } = new();
    public string CsvPath { get; init; } = "";
    public int ExitCode { get; init; }
    public string StandardError { get; init; } = "";
    public bool Cancelled { get; init; }
    public bool AccessDenied { get; init; }
    public bool TimedOut { get; init; }
    public TimeSpan Elapsed { get; init; }
    public string CommandLine { get; init; } = "";
}

/// <summary>
/// Starts and stops the PresentMon console application safely. It never injects into or reads memory of the
/// target process: PresentMon uses ETW and requires elevated privileges, which is detected and reported.
/// </summary>
public sealed class PresentMonCaptureService
{
    public static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public string BuildArguments(PresentMonCaptureRequest request)
    {
        var args = new List<string>();
        if (request.ProcessId > 0)
        {
            args.Add("--process_id");
            args.Add(request.ProcessId.ToString(CultureInfo.InvariantCulture));
        }
        else if (!string.IsNullOrWhiteSpace(request.ProcessName))
        {
            args.Add("--process_name");
            args.Add(Quote(request.ProcessName));
        }
        args.Add("--output_file");
        args.Add(Quote(request.OutputCsvPath));
        args.Add("--timed");
        args.Add(Math.Max(1, Math.Round(request.Duration.TotalSeconds)).ToString(CultureInfo.InvariantCulture));
        args.Add("--terminate_after_timed");
        if (request.TerminateOnProcessExit) args.Add("--terminate_on_proc_exit");
        args.Add("--no_console_stats");
        args.Add("--v1_metrics");
        args.Add("--session_name");
        args.Add(Quote(string.IsNullOrWhiteSpace(request.SessionName) ? "FrameTrace" : request.SessionName));
        if (request.StopExistingSession) args.Add("--stop_existing_session");
        return string.Join(" ", args);
    }

    public async Task<PresentMonCaptureResult> CaptureAsync(PresentMonCaptureRequest request, IProgress<PresentMonCaptureProgress>? progress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.PresentMonPath) || !File.Exists(request.PresentMonPath))
            throw new FileNotFoundException("PresentMon binary was not found.", request.PresentMonPath);
        if (request.ProcessId <= 0 && string.IsNullOrWhiteSpace(request.ProcessName))
            throw new ArgumentException("A process id or process name is required.");
        if (string.IsNullOrWhiteSpace(request.OutputCsvPath))
            throw new ArgumentException("An output CSV path is required.");

        string? dir = Path.GetDirectoryName(request.OutputCsvPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        try { if (File.Exists(request.OutputCsvPath)) File.Delete(request.OutputCsvPath); } catch { /* ignore */ }

        string arguments = BuildArguments(request);
        var psi = new ProcessStartInfo
        {
            FileName = request.PresentMonPath,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        var stderr = new StringBuilder();
        var sw = Stopwatch.StartNew();
        using var proc = new Process { StartInfo = psi };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) { lock (stderr) stderr.AppendLine(e.Data); } };
        proc.OutputDataReceived += (_, _) => { };
        proc.Start();
        proc.BeginErrorReadLine();
        proc.BeginOutputReadLine();

        double durationSec = Math.Max(1, request.Duration.TotalSeconds);
        bool cancelled = false;
        bool timedOut = false;
        int lastFrames = 0;

        while (!proc.HasExited)
        {
            if (ct.IsCancellationRequested)
            {
                cancelled = true;
                break;
            }
            if (sw.Elapsed.TotalSeconds > durationSec + 20.0)
            {
                timedOut = true;
                break;
            }
            try
            {
                int frames = PresentMonCsvParser.CountDataLines(request.OutputCsvPath);
                if (frames != lastFrames || frames == 0)
                {
                    lastFrames = frames;
                    progress?.Report(new PresentMonCaptureProgress
                    {
                        FramesCaptured = frames,
                        ElapsedSeconds = Math.Min(sw.Elapsed.TotalSeconds, durationSec),
                        DurationSeconds = durationSec,
                        StatusLine = "capturing",
                    });
                }
            }
            catch { /* ignore */ }
            try { await Task.Delay(400, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { cancelled = true; break; }
        }

        if (cancelled || timedOut)
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
            try { proc.WaitForExit(4000); } catch { /* ignore */ }
        }
        else
        {
            try { proc.WaitForExit(4000); } catch { /* ignore */ }
        }
        sw.Stop();

        string errText;
        lock (stderr) errText = stderr.ToString();
        int exitCode = 0;
        try { exitCode = proc.HasExited ? proc.ExitCode : -1; } catch { exitCode = -1; }

        var framesList = PresentMonCsvParser.ParseFile(request.OutputCsvPath);
        bool accessDenied = errText.Contains("access denied", StringComparison.OrdinalIgnoreCase)
                            || errText.Contains("requires elevated privilege", StringComparison.OrdinalIgnoreCase);

        progress?.Report(new PresentMonCaptureProgress
        {
            FramesCaptured = framesList.Count,
            ElapsedSeconds = Math.Min(sw.Elapsed.TotalSeconds, durationSec),
            DurationSeconds = durationSec,
            StatusLine = accessDenied ? "access_denied" : cancelled ? "cancelled" : "completed",
        });

        return new PresentMonCaptureResult
        {
            Frames = framesList,
            CsvPath = request.OutputCsvPath,
            ExitCode = exitCode,
            StandardError = errText.Trim(),
            Cancelled = cancelled,
            AccessDenied = accessDenied,
            TimedOut = timedOut,
            Elapsed = sw.Elapsed,
            CommandLine = arguments,
        };
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
}
