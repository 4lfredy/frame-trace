using FrameTrace.App.Localization;
using FrameTrace.Domain;
using FrameTrace.Hardware;
using FrameTrace.Persistence;
using FrameTrace.PresentMon;
using Microsoft.Extensions.Logging;

namespace FrameTrace.App.Services;

/// <summary>Shared application state: settings, environment inventory, current session and change notifications.</summary>
public sealed class AppState
{
    private readonly JsonSettingsStore _store;
    private readonly ILogger<AppState>? _logger;

    public AppSettings Settings { get; private set; } = new();
    public HardwareInfo Hardware { get; private set; } = new();
    public PresentMonInfo PresentMon { get; private set; } = new() { Found = false };
    public LibreHardwareMonitorCollector HardwareCollector { get; }
    public CaptureSession? CurrentSession { get; private set; }
    public string ActiveProcessName { get; set; } = "";
    public double? LiveFps { get; set; }
    public double? LiveFrameTimeMs { get; set; }
    public bool IsCapturing { get; set; }

    public event Action? SettingsChanged;
    public event Action<CaptureSession>? SessionSaved;
    public event Action<CaptureSession?>? CurrentSessionChanged;
    public event Action? EnvironmentChanged;

    public AppState(JsonSettingsStore store, LibreHardwareMonitorCollector hardwareCollector, ILogger<AppState>? logger = null)
    {
        _store = store;
        HardwareCollector = hardwareCollector;
        _logger = logger;
    }

    public void Load(Action<string>? trace = null)
    {
        trace?.Invoke("loading settings");
        Settings = _store.Load();
        Loc.Instance.SetLanguage(Settings.Language);
        RefreshEnvironmentSafe(trace);
    }

    public void UpdateSettings(AppSettings settings)
    {
        var previousLanguage = Settings.Language;
        Settings = settings;
        _store.Save(settings);
        try { _logger?.LogInformation("Settings updated: language={Lang} ai={Ai} consent={Consent} stack={Stack}", settings.Language, settings.AiEnabled, settings.AiConsentGiven, string.Join(" <- ", Environment.StackTrace.Split('\n').Where(l => l.Contains("FrameTrace")).Take(4).Select(l => l.Trim()))); } catch { }
        if (settings.Language != previousLanguage) Loc.Instance.SetLanguage(settings.Language);
        SettingsChanged?.Invoke();
    }

    public void RefreshEnvironment()
    {
        PresentMon = PresentMonLocator.Locate(Settings.PresentMonPath);
        Hardware = HardwareInventoryProvider.Collect(HardwareCollector);
        EnvironmentChanged?.Invoke();
    }

    public void RefreshEnvironmentSafe(Action<string>? trace = null)
    {
        trace?.Invoke("locating PresentMon");
        PresentMon = PresentMonLocator.Locate(Settings.PresentMonPath);
        trace?.Invoke("collecting hardware inventory");
        Hardware = HardwareInventoryProvider.Collect(HardwareCollector);
        trace?.Invoke("environment refreshed");
        EnvironmentChanged?.Invoke();
    }

    public void NotifySessionSaved(CaptureSession session)
    {
        CurrentSession = session;
        SessionSaved?.Invoke(session);
        CurrentSessionChanged?.Invoke(session);
    }

    public void SelectSession(CaptureSession? session)
    {
        CurrentSession = session;
        CurrentSessionChanged?.Invoke(session);
    }
}
