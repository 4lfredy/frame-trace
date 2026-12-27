using System.Diagnostics;
using System.IO;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Network;
using FrameTrace.Persistence;
using FrameTrace.PresentMon;
using FrameTrace.Telemetry;
using Microsoft.Extensions.Logging;

namespace FrameTrace.App.Services;

public sealed record CaptureProgressInfo
{
    public string Phase { get; init; } = "";
    public int FramesCaptured { get; init; }
    public double ElapsedSeconds { get; init; }
    public double DurationSeconds { get; init; }
    public string Message { get; init; } = "";
    public bool IsSynthetic { get; init; }
}

public sealed class PresentMonAccessDeniedException : Exception
{
    public PresentMonAccessDeniedException(string message) : base(message) { }
}

/// <summary>
/// Orchestrates one capture: PresentMon frame capture (or synthetic demo data), concurrent telemetry sampling,
/// optional network diagnostics, session analysis, persistence and notification.
/// </summary>
public sealed class CaptureService
{
    private readonly AppState _state;
    private readonly ISystemTelemetryCollector _telemetry;
    private readonly SqliteSessionRepository _repository;
    private readonly PresentMonCaptureService _presentMon;
    private readonly NetworkDiagnosticsService _network;
    private readonly ILogger<CaptureService> _logger;

    public CaptureService(
        AppState state,
        ISystemTelemetryCollector telemetry,
        SqliteSessionRepository repository,
        PresentMonCaptureService presentMon,
        NetworkDiagnosticsService network,
        ILogger<CaptureService> logger)
    {
        _state = state;
        _telemetry = telemetry;
        _repository = repository;
        _presentMon = presentMon;
        _network = network;
        _logger = logger;
    }

    public async Task<CaptureSession> RunPresentMonCaptureAsync(
        GameProcess process,
        string sessionName,
        TimeSpan duration,
        bool runNetwork,
        IProgress<CaptureProgressInfo>? progress,
        CancellationToken ct)
    {
        var settings = _state.Settings;
        var pm = PresentMonLocator.Locate(settings.PresentMonPath);
        if (!pm.Found)
            throw new InvalidOperationException("PresentMon binary was not found.");

        string capturesDir = Path.Combine(JsonSettingsStore.DefaultDataDirectory, "captures");
        Directory.CreateDirectory(capturesDir);
        string csvPath = Path.Combine(capturesDir, $"capture-{DateTime.Now:yyyyMMdd-HHmmss}.csv");

        var startedAt = DateTimeOffset.Now;
        var telemetry = new List<TelemetrySample>();
        using var telCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var telTask = Task.Run(() => SampleTelemetryAsync(process.ProcessId, telemetry, telCts.Token), CancellationToken.None);

        Task<NetworkDiagnosticsResult?>? netTask = null;
        if (runNetwork)
        {
            netTask = Task.Run(async () =>
            {
                try
                {
                    return (NetworkDiagnosticsResult?)await _network.RunAsync(
                        settings.NetworkEndpoint, settings.NetworkPingCount, settings.NetworkPingIntervalMs, 1500, null, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Network diagnostics failed");
                    return null;
                }
            }, CancellationToken.None);
        }

        var request = new PresentMonCaptureRequest
        {
            PresentMonPath = pm.Path,
            ProcessId = process.ProcessId,
            ProcessName = process.Name,
            Duration = duration,
            OutputCsvPath = csvPath,
            SessionName = "FrameTrace",
            StopExistingSession = true,
            TerminateOnProcessExit = true,
        };

        var pmProgress = new Progress<PresentMonCaptureProgress>(p =>
        {
            double fps = p.ElapsedSeconds > 0.5 ? p.FramesCaptured / p.ElapsedSeconds : 0;
            _state.LiveFps = fps > 0 ? fps : null;
            _state.LiveFrameTimeMs = fps > 0 ? 1000.0 / fps : null;
            progress?.Report(new CaptureProgressInfo
            {
                Phase = "capturing",
                FramesCaptured = p.FramesCaptured,
                ElapsedSeconds = p.ElapsedSeconds,
                DurationSeconds = p.DurationSeconds,
                Message = p.StatusLine,
            });
        });

        PresentMonCaptureResult result;
        try
        {
            result = await _presentMon.CaptureAsync(request, pmProgress, ct).ConfigureAwait(false);
        }
        finally
        {
            telCts.Cancel();
            try { await telTask.ConfigureAwait(false); } catch { /* ignore */ }
        }

        NetworkDiagnosticsResult? network = null;
        if (netTask != null)
        {
            try { network = await netTask.ConfigureAwait(false); } catch { /* ignore */ }
        }

        _state.LiveFps = null;
        _state.LiveFrameTimeMs = null;

        if (result.AccessDenied)
            throw new PresentMonAccessDeniedException(result.StandardError);
        if (result.Frames.Count == 0)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.StandardError) ? "No frames were recorded." : result.StandardError);

        var endedAt = DateTimeOffset.Now;
        List<TelemetrySample> telemetrySnapshot;
        lock (telemetry) telemetrySnapshot = telemetry.ToList();

        var session = SessionBuilder.Build(new SessionBuildRequest
        {
            Name = sessionName,
            GameName = string.IsNullOrWhiteSpace(process.DisplayName) ? process.Name : process.DisplayName!,
            ProcessName = process.Name,
            ProcessId = process.ProcessId,
            StartedAt = startedAt,
            EndedAt = endedAt,
            Mode = CaptureMode.PresentMon,
            IsSynthetic = false,
            Frames = result.Frames,
            Telemetry = telemetrySnapshot,
            Hardware = _state.Hardware,
            Network = network,
            Options = settings.ToAnalysisOptions(),
            IsElevated = PresentMonCaptureService.IsElevated(),
            RawCsvPath = settings.KeepRawCsv ? csvPath : null,
        });

        if (!settings.KeepRawCsv)
        {
            try { if (File.Exists(csvPath)) File.Delete(csvPath); } catch { /* ignore */ }
        }

        await _repository.SaveSessionAsync(session, CancellationToken.None).ConfigureAwait(false);
        _state.NotifySessionSaved(session);
        _logger.LogInformation("PresentMon capture saved: {Frames} frames, {Stutters} stutter events, status {Status}",
            session.FrameStats.FrameCount, session.StutterEvents.Count, session.Report.Status);
        return session;
    }

    public async Task<CaptureSession> RunSyntheticCaptureAsync(
        SyntheticScenario scenario,
        double durationSeconds,
        IProgress<CaptureProgressInfo>? progress,
        CancellationToken ct)
    {
        var settings = _state.Settings;
        var startedAt = DateTimeOffset.Now;
        progress?.Report(new CaptureProgressInfo { Phase = "synthetic", DurationSeconds = durationSeconds, IsSynthetic = true, Message = "generating" });

        var synthetic = await Task.Run(() => SyntheticCaptureGenerator.Generate(scenario, durationSeconds, seed: Environment.TickCount, startedAt: startedAt), ct).ConfigureAwait(false);
        await Task.Delay(350, ct).ConfigureAwait(false);

        var session = SessionBuilder.Build(new SessionBuildRequest
        {
            Name = $"Demo — {scenario} — {startedAt.LocalDateTime:HH:mm}",
            GameName = synthetic.GameName,
            ProcessName = synthetic.ProcessName,
            ProcessId = 0,
            StartedAt = startedAt,
            EndedAt = DateTimeOffset.Now,
            Mode = CaptureMode.Synthetic,
            IsSynthetic = true,
            Frames = synthetic.Frames,
            Telemetry = synthetic.Telemetry,
            Hardware = _state.Hardware,
            Network = null,
            Options = settings.ToAnalysisOptions(),
            IsElevated = PresentMonCaptureService.IsElevated(),
        });

        await _repository.SaveSessionAsync(session, CancellationToken.None).ConfigureAwait(false);
        _state.NotifySessionSaved(session);
        _logger.LogInformation("Synthetic capture saved: scenario {Scenario}, {Frames} frames, status {Status}",
            scenario, session.FrameStats.FrameCount, session.Report.Status);
        return session;
    }

    private async Task SampleTelemetryAsync(int processId, List<TelemetrySample> into, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var sample = _telemetry.Collect(processId);
                lock (into) into.Add(sample);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Telemetry sample failed during capture");
            }
            int interval = Math.Clamp(_state.Settings.HardwareSampleIntervalMs, 250, 10000);
            try { await Task.Delay(Math.Max(50, interval - (int)sw.ElapsedMilliseconds), ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }
}
