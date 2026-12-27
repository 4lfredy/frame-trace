using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.App.ViewModels;

public sealed class DashboardViewModel : ViewModelBase
{
    private const int HistoryCapacity = 120;
    private readonly AppState _state;
    private readonly LiveMonitorService _live;
    private readonly List<double> _cpuHist = new();
    private readonly List<double> _gpuHist = new();
    private readonly List<double> _cpuTempHist = new();
    private readonly List<double> _gpuTempHist = new();
    private readonly List<double> _ramHist = new();

    private string _cpuName = "—", _gpuName = "—", _ramText = "—", _windowsText = "—", _displayText = "—", _powerProfile = "—", _storageText = "—", _motherboardText = "—", _coresText = "—";
    private string _cpuUsage = "—", _cpuTemp = "—", _cpuFreq = "—", _gpuUsage = "—", _gpuTemp = "—", _gpuFreq = "—", _ramUsage = "—", _gpuMem = "—", _currentGame = "—", _currentFps = "—", _frameTime = "—";
    private string _statusText = "", _statusHint = "", _lastSessionText = "";
    private int _statusLevel = 3;
    private double[] _cpuHistory = Array.Empty<double>(), _gpuHistory = Array.Empty<double>(), _cpuTempHistory = Array.Empty<double>(), _gpuTempHistory = Array.Empty<double>(), _ramHistory = Array.Empty<double>();

    public string CpuName { get => _cpuName; private set => Set(ref _cpuName, value); }
    public string GpuName { get => _gpuName; private set => Set(ref _gpuName, value); }
    public string RamText { get => _ramText; private set => Set(ref _ramText, value); }
    public string WindowsText { get => _windowsText; private set => Set(ref _windowsText, value); }
    public string DisplayText { get => _displayText; private set => Set(ref _displayText, value); }
    public string PowerProfile { get => _powerProfile; private set => Set(ref _powerProfile, value); }
    public string StorageText { get => _storageText; private set => Set(ref _storageText, value); }
    public string MotherboardText { get => _motherboardText; private set => Set(ref _motherboardText, value); }
    public string CoresText { get => _coresText; private set => Set(ref _coresText, value); }

    public string CpuUsage { get => _cpuUsage; private set => Set(ref _cpuUsage, value); }
    public string CpuTemp { get => _cpuTemp; private set => Set(ref _cpuTemp, value); }
    public string CpuFreq { get => _cpuFreq; private set => Set(ref _cpuFreq, value); }
    public string GpuUsage { get => _gpuUsage; private set => Set(ref _gpuUsage, value); }
    public string GpuTemp { get => _gpuTemp; private set => Set(ref _gpuTemp, value); }
    public string GpuFreq { get => _gpuFreq; private set => Set(ref _gpuFreq, value); }
    public string RamUsage { get => _ramUsage; private set => Set(ref _ramUsage, value); }
    public string GpuMem { get => _gpuMem; private set => Set(ref _gpuMem, value); }
    public string CurrentGame { get => _currentGame; private set => Set(ref _currentGame, value); }
    public string CurrentFps { get => _currentFps; private set => Set(ref _currentFps, value); }
    public string FrameTime { get => _frameTime; private set => Set(ref _frameTime, value); }

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string StatusHint { get => _statusHint; private set => Set(ref _statusHint, value); }
    public int StatusLevel { get => _statusLevel; private set => Set(ref _statusLevel, value); }
    public string LastSessionText { get => _lastSessionText; private set => Set(ref _lastSessionText, value); }

    public IReadOnlyList<double> CpuHistory { get => _cpuHistory; private set => Set(ref _cpuHistory, (double[])value); }
    public IReadOnlyList<double> GpuHistory { get => _gpuHistory; private set => Set(ref _gpuHistory, (double[])value); }
    public IReadOnlyList<double> CpuTempHistory { get => _cpuTempHistory; private set => Set(ref _cpuTempHistory, (double[])value); }
    public IReadOnlyList<double> GpuTempHistory { get => _gpuTempHistory; private set => Set(ref _gpuTempHistory, (double[])value); }
    public IReadOnlyList<double> RamHistory { get => _ramHistory; private set => Set(ref _ramHistory, (double[])value); }

    public DashboardViewModel(AppState state, LiveMonitorService live)
    {
        _state = state;
        _live = live;
        _live.SampleAdded += OnSampleAdded;
        _state.EnvironmentChanged += RefreshHardware;
        _state.SessionSaved += OnSessionSaved;
        _state.CurrentSessionChanged += OnSessionChanged;
        _state.SettingsChanged += RefreshLocalization;
        RefreshHardware();
        RefreshLocalization();
        foreach (var s in _live.Recent.TakeLast(HistoryCapacity)) Append(s);
        RaiseHistories();
        if (_state.CurrentSession != null) OnSessionSaved(_state.CurrentSession);
    }

    public override void OnNavigatedTo()
    {
        RefreshHardware();
        RefreshLocalization();
    }

    protected override void RefreshLocalization()
    {
        StatusHint = Loc.Instance.T("Dash.StatusHint");
        ApplyStatus(_statusLevel);
        if (_state.CurrentSession != null) UpdateLastSessionText(_state.CurrentSession);
    }

    private void RefreshHardware()
    {
        var hw = _state.Hardware;
        CpuName = string.IsNullOrWhiteSpace(hw.CpuName) ? "—" : hw.CpuName;
        GpuName = string.IsNullOrWhiteSpace(hw.GpuName) ? "—" : hw.GpuName;
        RamText = hw.RamTotalGb > 0 ? $"{Fmt.Num(hw.RamTotalGb, "0.#")} GB" + (string.IsNullOrWhiteSpace(hw.RamConfiguration) ? "" : $" — {hw.RamConfiguration}") : "—";
        WindowsText = string.IsNullOrWhiteSpace(hw.WindowsVersion) ? "—" : hw.WindowsVersion;
        DisplayText = hw.DisplayWidth > 0 ? $"{hw.DisplayWidth}×{hw.DisplayHeight} @ {hw.RefreshRateHz} Hz" : "—";
        PowerProfile = string.IsNullOrWhiteSpace(hw.PowerProfile) ? "—" : hw.PowerProfile;
        StorageText = hw.StorageDevices.Count > 0 ? string.Join(" · ", hw.StorageDevices) : "—";
        MotherboardText = string.IsNullOrWhiteSpace(hw.Motherboard) ? "—" : hw.Motherboard;
        CoresText = hw.CpuPhysicalCores > 0 ? $"{hw.CpuPhysicalCores}C / {hw.CpuLogicalProcessors}T" : "—";
    }

    private void OnSessionSaved(CaptureSession session) => OnUi(() => OnSessionSavedUi(session));

    private void OnSessionChanged(CaptureSession? session) => OnUi(() =>
    {
        if (session != null) OnSessionSavedUi(session);
        else { LastSessionText = ""; CurrentGame = "—"; }
    });

    private void OnSessionSavedUi(CaptureSession session)
    {
        UpdateLastSessionText(session);
        CurrentGame = string.IsNullOrWhiteSpace(session.GameName) ? "—" : session.GameName;
        if (!_state.IsCapturing)
        {
            CurrentFps = Fmt.Num(session.FrameStats.AverageFps);
            FrameTime = Fmt.Num(session.FrameStats.MedianFrameTimeMs) + " ms";
        }
    }

    private void UpdateLastSessionText(CaptureSession session)
    {
        string status = Localizer.Status(session.Report.Status, Loc.Instance.Language);
        LastSessionText = $"{session.Name} — {Fmt.Num(session.FrameStats.AverageFps)} FPS · {status}";
    }

    private void OnSampleAdded(TelemetrySample sample) => OnUi(() => ApplySample(sample));

    private void ApplySample(TelemetrySample s)
    {
        CpuUsage = Pct(s.CpuTotalPercent);
        CpuTemp = Temp(s.CpuTemperatureC);
        CpuFreq = s.CpuFrequencyMhz.HasValue ? Fmt.Num(s.CpuFrequencyMhz, "0") + " MHz" : "—";
        GpuUsage = Pct(s.GpuUtilizationPercent);
        GpuTemp = Temp(s.GpuTemperatureC);
        GpuFreq = s.GpuCoreClockMhz.HasValue ? Fmt.Num(s.GpuCoreClockMhz, "0") + " MHz" : "—";
        RamUsage = s.RamUsedPercent.HasValue ? Pct(s.RamUsedPercent) + (s.RamUsedMb.HasValue && s.RamTotalMb.HasValue ? $" ({Fmt.Num(s.RamUsedMb / 1024.0, "0.#")}/{Fmt.Num(s.RamTotalMb / 1024.0, "0.#")} GB)" : "") : "—";
        GpuMem = s.GpuMemoryUsedMb.HasValue ? (s.GpuMemoryTotalMb.HasValue ? $"{Fmt.Num(s.GpuMemoryUsedMb, "0")} / {Fmt.Num(s.GpuMemoryTotalMb, "0")} MB" : $"{Fmt.Num(s.GpuMemoryUsedMb, "0")} MB") : "—";

        if (_state.IsCapturing)
        {
            CurrentGame = string.IsNullOrWhiteSpace(_state.ActiveProcessName) ? "—" : _state.ActiveProcessName;
            CurrentFps = _state.LiveFps.HasValue ? Fmt.Num(_state.LiveFps, "0.#") : "—";
            FrameTime = _state.LiveFrameTimeMs.HasValue ? Fmt.Num(_state.LiveFrameTimeMs, "0.##") + " ms" : "—";
        }

        Append(s);
        RaiseHistories();

        // live status heuristic (clearly labelled as a live snapshot)
        int level;
        if (s.CpuTemperatureC >= 95 || s.RamUsedPercent >= 95 || (s.CpuTotalPercent >= 97 && (s.GpuUtilizationPercent ?? 0) < 60))
            level = 1;
        else
            level = 0;
        ApplyStatus(level);
    }

    private void ApplyStatus(int level)
    {
        StatusLevel = level;
        StatusText = level switch
        {
            0 => Loc.Instance.T("Dash.StatusNormal"),
            1 => Loc.Instance.T("Dash.StatusPotential"),
            2 => Loc.Instance.T("Dash.StatusInstability"),
            _ => Loc.Instance.T("Dash.StatusInsufficient"),
        };
    }

    private void Append(TelemetrySample s)
    {
        Push(_cpuHist, s.CpuTotalPercent);
        Push(_gpuHist, s.GpuUtilizationPercent);
        Push(_cpuTempHist, s.CpuTemperatureC);
        Push(_gpuTempHist, s.GpuTemperatureC);
        Push(_ramHist, s.RamUsedPercent);
    }

    private static void Push(List<double> list, double? value)
    {
        if (!value.HasValue) return;
        list.Add(value.Value);
        if (list.Count > HistoryCapacity) list.RemoveRange(0, list.Count - HistoryCapacity);
    }

    private void RaiseHistories()
    {
        CpuHistory = _cpuHist.ToArray();
        GpuHistory = _gpuHist.ToArray();
        CpuTempHistory = _cpuTempHist.ToArray();
        GpuTempHistory = _gpuTempHist.ToArray();
        RamHistory = _ramHist.ToArray();
    }

    private static string Pct(double? v) => v.HasValue ? Fmt.Num(v, "0.#") + "%" : "—";
    private static string Temp(double? v) => v.HasValue ? Fmt.Num(v, "0.#") + "°C" : "—";
}
