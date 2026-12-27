using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.App.ViewModels;

public sealed class LiveMonitorViewModel : ViewModelBase
{
    private const int HistoryCapacity = 120;
    private readonly AppState _state;
    private readonly LiveMonitorService _live;
    private readonly List<double> _cpuHist = new();
    private readonly List<double> _gpuHist = new();
    private readonly List<double> _cpuTempHist = new();
    private readonly List<double> _gpuTempHist = new();
    private readonly List<double> _ramHist = new();
    private readonly List<double> _fpsHist = new();

    private bool _isRunning;
    private string _statusText = "", _intervalText = "", _samplesText = "", _sensorsHint = "";
    private string _cpuUsage = "—", _cpuTemp = "—", _cpuFreq = "—", _gpuUsage = "—", _gpuTemp = "—", _gpuFreq = "—", _ramUsage = "—", _fps = "—", _frameTime = "—";
    private double[] _cpuHistory = Array.Empty<double>(), _gpuHistory = Array.Empty<double>(), _cpuTempHistory = Array.Empty<double>(), _gpuTempHistory = Array.Empty<double>(), _ramHistory = Array.Empty<double>(), _fpsHistory = Array.Empty<double>();

    public bool IsRunning { get => _isRunning; private set { if (Set(ref _isRunning, value)) { OnPropertyChanged(nameof(CanStart)); OnPropertyChanged(nameof(CanStop)); } } }
    public bool CanStart => !IsRunning;
    public bool CanStop => IsRunning;
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string IntervalText { get => _intervalText; private set => Set(ref _intervalText, value); }
    public string SamplesText { get => _samplesText; private set => Set(ref _samplesText, value); }
    public string SensorsHint { get => _sensorsHint; private set => Set(ref _sensorsHint, value); }
    public string CpuUsage { get => _cpuUsage; private set => Set(ref _cpuUsage, value); }
    public string CpuTemp { get => _cpuTemp; private set => Set(ref _cpuTemp, value); }
    public string CpuFreq { get => _cpuFreq; private set => Set(ref _cpuFreq, value); }
    public string GpuUsage { get => _gpuUsage; private set => Set(ref _gpuUsage, value); }
    public string GpuTemp { get => _gpuTemp; private set => Set(ref _gpuTemp, value); }
    public string GpuFreq { get => _gpuFreq; private set => Set(ref _gpuFreq, value); }
    public string RamUsage { get => _ramUsage; private set => Set(ref _ramUsage, value); }
    public string Fps { get => _fps; private set => Set(ref _fps, value); }
    public string FrameTime { get => _frameTime; private set => Set(ref _frameTime, value); }

    public IReadOnlyList<double> CpuHistory { get => _cpuHistory; private set => Set(ref _cpuHistory, (double[])value); }
    public IReadOnlyList<double> GpuHistory { get => _gpuHistory; private set => Set(ref _gpuHistory, (double[])value); }
    public IReadOnlyList<double> CpuTempHistory { get => _cpuTempHistory; private set => Set(ref _cpuTempHistory, (double[])value); }
    public IReadOnlyList<double> GpuTempHistory { get => _gpuTempHistory; private set => Set(ref _gpuTempHistory, (double[])value); }
    public IReadOnlyList<double> RamHistory { get => _ramHistory; private set => Set(ref _ramHistory, (double[])value); }
    public IReadOnlyList<double> FpsHistory { get => _fpsHistory; private set => Set(ref _fpsHistory, (double[])value); }

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }

    public LiveMonitorViewModel(AppState state, LiveMonitorService live)
    {
        _state = state;
        _live = live;
        StartCommand = new RelayCommand(() => { _live.Start(); UpdateRunning(); }, () => !_live.IsRunning);
        StopCommand = new RelayCommand(() => { _live.Stop(); UpdateRunning(); }, () => _live.IsRunning);
        _live.SampleAdded += OnSampleAdded;
        _state.SettingsChanged += RefreshLocalization;
        _state.EnvironmentChanged += RefreshLocalization;
        RefreshLocalization();
        foreach (var s in _live.Recent.TakeLast(HistoryCapacity)) Append(s);
        RaiseHistories();
        UpdateRunning();
    }

    public override void OnNavigatedTo()
    {
        RefreshLocalization();
        UpdateRunning();
    }

    protected override void RefreshLocalization()
    {
        StatusText = Loc.Instance.T(IsRunning ? "Live.Sampling" : "Live.Stopped");
        IntervalText = Loc.Instance.F("Live.Interval") + ": " + Fmt.Num(_state.Settings.HardwareSampleIntervalMs, "0") + " ms";
        SensorsHint = Loc.Instance.T("Live.SensorsUnavailable");
        UpdateSamplesText();
    }

    private void UpdateRunning()
    {
        IsRunning = _live.IsRunning;
        StatusText = Loc.Instance.T(IsRunning ? "Live.Sampling" : "Live.Stopped");
        (StartCommand as RelayCommand)?.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
    }

    private void UpdateSamplesText() => SamplesText = Loc.Instance.T("Live.Samples") + ": " + Fmt.Int(_live.Recent.Count);

    private void OnSampleAdded(TelemetrySample sample) => OnUi(() => Apply(sample));

    private void Apply(TelemetrySample s)
    {
        CpuUsage = Pct(s.CpuTotalPercent);
        CpuTemp = Temp(s.CpuTemperatureC);
        CpuFreq = s.CpuFrequencyMhz.HasValue ? Fmt.Num(s.CpuFrequencyMhz, "0") + " MHz" : "—";
        GpuUsage = Pct(s.GpuUtilizationPercent);
        GpuTemp = Temp(s.GpuTemperatureC);
        GpuFreq = s.GpuCoreClockMhz.HasValue ? Fmt.Num(s.GpuCoreClockMhz, "0") + " MHz" : "—";
        RamUsage = Pct(s.RamUsedPercent);
        Fps = _state.LiveFps.HasValue ? Fmt.Num(_state.LiveFps, "0.#") : "—";
        FrameTime = _state.LiveFrameTimeMs.HasValue ? Fmt.Num(_state.LiveFrameTimeMs, "0.##") + " ms" : "—";
        Append(s);
        RaiseHistories();
        UpdateSamplesText();
        if (!IsRunning) UpdateRunning();
    }

    private void Append(TelemetrySample s)
    {
        Push(_cpuHist, s.CpuTotalPercent);
        Push(_gpuHist, s.GpuUtilizationPercent);
        Push(_cpuTempHist, s.CpuTemperatureC);
        Push(_gpuTempHist, s.GpuTemperatureC);
        Push(_ramHist, s.RamUsedPercent);
        if (_state.LiveFps.HasValue) Push(_fpsHist, _state.LiveFps);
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
        FpsHistory = _fpsHist.ToArray();
    }

    private static string Pct(double? v) => v.HasValue ? Fmt.Num(v, "0.#") + "%" : "—";
    private static string Temp(double? v) => v.HasValue ? Fmt.Num(v, "0.#") + "°C" : "—";
}
