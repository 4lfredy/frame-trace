using System.Diagnostics;
using FrameTrace.Domain;
using FrameTrace.Telemetry;
using Microsoft.Extensions.Logging;

namespace FrameTrace.App.Services;

/// <summary>
/// Background telemetry sampler with a bounded ring buffer. Runs at the configured interval (default 1 s)
/// and raises <see cref="SampleAdded"/> for live views. It never blocks the UI thread.
/// </summary>
public sealed class LiveMonitorService : IDisposable
{
    private readonly ISystemTelemetryCollector _collector;
    private readonly Func<AppSettings> _settingsProvider;
    private readonly ILogger<LiveMonitorService> _logger;
    private readonly object _lock = new();
    private readonly List<TelemetrySample> _recent = new();
    private CancellationTokenSource? _cts;
    private Task? _task;

    public int MaxSamples { get; init; } = 300;
    public event Action<TelemetrySample>? SampleAdded;
    public int? TargetProcessId { get; set; }
    public bool IsRunning => _task is { IsCompleted: false };

    public LiveMonitorService(ISystemTelemetryCollector collector, Func<AppSettings> settingsProvider, ILogger<LiveMonitorService> logger)
    {
        _collector = collector;
        _settingsProvider = settingsProvider;
        _logger = logger;
    }

    public IReadOnlyList<TelemetrySample> Recent
    {
        get { lock (_lock) return _recent.ToList(); }
    }

    public void Start()
    {
        if (IsRunning) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _task = Task.Run(() => LoopAsync(token), token);
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
    }

    public void Clear()
    {
        lock (_lock) _recent.Clear();
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var sample = _collector.Collect(TargetProcessId);
                lock (_lock)
                {
                    _recent.Add(sample);
                    if (_recent.Count > MaxSamples) _recent.RemoveRange(0, _recent.Count - MaxSamples);
                }
                SampleAdded?.Invoke(sample);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Telemetry sampling failed");
            }
            int interval = Math.Clamp(_settingsProvider().HardwareSampleIntervalMs, 250, 10000);
            int wait = Math.Max(50, interval - (int)sw.ElapsedMilliseconds);
            try { await Task.Delay(wait, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    public void Dispose()
    {
        Stop();
        try { _task?.Wait(1500); } catch { /* ignore */ }
        _cts?.Dispose();
    }
}
