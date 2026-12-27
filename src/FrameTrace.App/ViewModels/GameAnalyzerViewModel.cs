using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.PresentMon;
using FrameTrace.Reporting;
using Microsoft.Win32;

namespace FrameTrace.App.ViewModels;

public sealed class GameProcessItem
{
    public GameProcess Process { get; }
    public string Display { get; }
    public string MemoryText { get; }
    public string Title { get; }

    public GameProcessItem(GameProcess process)
    {
        Process = process;
        Title = string.IsNullOrWhiteSpace(process.MainWindowTitle) ? process.Name : process.MainWindowTitle!;
        Display = $"{process.Name}  (PID {process.ProcessId})";
        MemoryText = process.WorkingSetBytes > 0 ? Fmt.Num(process.WorkingSetBytes / 1048576.0, "0") + " MB" : "—";
    }

    public override string ToString() => Display;
}

public sealed class StutterEventItem
{
    public StutterEvent Event { get; }
    public string TimeText { get; }
    public string KindText { get; }
    public string DurationText { get; }
    public string PeakText { get; }
    public string RatioText { get; }
    public string CpuText { get; }
    public string GpuText { get; }
    public string CpuTempText { get; }
    public string GpuTempText { get; }
    public string RamText { get; }
    public string Line { get; }

    public StutterEventItem(StutterEvent e, Language lang)
    {
        Event = e;
        TimeText = Fmt.Num(e.StartTimeSeconds) + " s";
        KindText = Localizer.StutterKind(e.Kind, lang);
        DurationText = Fmt.Num(e.DurationSeconds) + " ms";
        PeakText = Fmt.Num(e.PeakFrameTimeMs) + " ms";
        RatioText = Fmt.Num(e.SeverityRatio) + "×";
        CpuText = e.CpuPercentAtEvent.HasValue ? Fmt.Num(e.CpuPercentAtEvent) + "%" : "—";
        GpuText = e.GpuPercentAtEvent.HasValue ? Fmt.Num(e.GpuPercentAtEvent) + "%" : "—";
        CpuTempText = e.CpuTempAtEvent.HasValue ? Fmt.Num(e.CpuTempAtEvent) + "°C" : "—";
        GpuTempText = e.GpuTempAtEvent.HasValue ? Fmt.Num(e.GpuTempAtEvent) + "°C" : "—";
        RamText = e.RamUsedPercentAtEvent.HasValue ? Fmt.Num(e.RamUsedPercentAtEvent) + "%" : "—";
        Line = $"{TimeText} · {KindText} · {PeakText}";
    }
}

public sealed class ScenarioItem
{
    public SyntheticScenario Value { get; }
    public string Label { get; }
    public ScenarioItem(SyntheticScenario value, string label) { Value = value; Label = label; }
    public override string ToString() => Label;
}

public sealed class GameAnalyzerViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly CaptureService _capture;
    private CancellationTokenSource? _cts;

    public Action<Section>? NavigateRequested { get; set; }

    private ObservableCollection<GameProcessItem> _processes = new();
    private GameProcessItem? _selectedProcess;
    private bool _showAllProcesses;
    private string _sessionName = "";
    private string _durationSeconds = "60";
    private bool _runNetwork = true;
    private bool _isCapturing;
    private string _statusText = "", _progressText = "", _presentMonStatus = "";
    private bool _presentMonOk;
    private double _progressPercent;
    private CaptureSession? _session;
    private bool _isSynthetic;
    private string _modeBadge = "";
    private string _avgFps = "—", _oneLow = "—", _median = "—", _p95 = "—", _p99 = "—", _slowFrames = "—", _stutters = "—", _pacing = "—", _frames = "—", _durationText = "—";
    private double[] _frameChartValues = Array.Empty<double>(), _frameChartMarkers = Array.Empty<double>(), _histogramValues = Array.Empty<double>();
    private string _histogramCaption = "";
    private ObservableCollection<StutterEventItem> _stutterEvents = new();
    private StutterEventItem? _selectedStutter;
    private string _eventTime = "—", _eventKind = "—", _eventDuration = "—", _eventPeak = "—", _eventRatio = "—", _eventCpu = "—", _eventGpu = "—", _eventCpuTemp = "—", _eventGpuTemp = "—", _eventRam = "—";
    private ScenarioItem? _selectedScenario;

    public ObservableCollection<GameProcessItem> Processes { get => _processes; private set => Set(ref _processes, value); }
    public GameProcessItem? SelectedProcess { get => _selectedProcess; set => Set(ref _selectedProcess, value); }
    public bool ShowAllProcesses { get => _showAllProcesses; set { if (Set(ref _showAllProcesses, value)) RefreshProcesses(); } }
    public string SessionName { get => _sessionName; set => Set(ref _sessionName, value); }
    public string DurationSeconds { get => _durationSeconds; set => Set(ref _durationSeconds, value); }
    public bool RunNetwork { get => _runNetwork; set => Set(ref _runNetwork, value); }
    public bool IsCapturing { get => _isCapturing; private set { if (Set(ref _isCapturing, value)) { OnPropertyChanged(nameof(CanStart)); OnPropertyChanged(nameof(CanStop)); } } }
    public bool CanStart => !IsCapturing;
    public bool CanStop => IsCapturing;
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string ProgressText { get => _progressText; private set => Set(ref _progressText, value); }
    public double ProgressPercent { get => _progressPercent; private set => Set(ref _progressPercent, value); }
    public string PresentMonStatus { get => _presentMonStatus; private set => Set(ref _presentMonStatus, value); }
    public bool PresentMonOk { get => _presentMonOk; private set => Set(ref _presentMonOk, value); }
    public bool ShowAdminHint => !PresentMonCaptureService.IsElevated();

    public bool HasSession => _session != null;
    public bool IsSynthetic { get => _isSynthetic; private set => Set(ref _isSynthetic, value); }
    public string ModeBadge { get => _modeBadge; private set => Set(ref _modeBadge, value); }
    public string AvgFps { get => _avgFps; private set => Set(ref _avgFps, value); }
    public string OneLow { get => _oneLow; private set => Set(ref _oneLow, value); }
    public string Median { get => _median; private set => Set(ref _median, value); }
    public string P95 { get => _p95; private set => Set(ref _p95, value); }
    public string P99 { get => _p99; private set => Set(ref _p99, value); }
    public string SlowFrames { get => _slowFrames; private set => Set(ref _slowFrames, value); }
    public string Stutters { get => _stutters; private set => Set(ref _stutters, value); }
    public string Pacing { get => _pacing; private set => Set(ref _pacing, value); }
    public string Frames { get => _frames; private set => Set(ref _frames, value); }
    public string DurationText { get => _durationText; private set => Set(ref _durationText, value); }
    public IReadOnlyList<double> FrameChartValues { get => _frameChartValues; private set => Set(ref _frameChartValues, (double[])value); }
    public IReadOnlyList<double> FrameChartMarkers { get => _frameChartMarkers; private set => Set(ref _frameChartMarkers, (double[])value); }
    public IReadOnlyList<double> HistogramValues { get => _histogramValues; private set => Set(ref _histogramValues, (double[])value); }
    public string HistogramCaption { get => _histogramCaption; private set => Set(ref _histogramCaption, value); }
    public ObservableCollection<StutterEventItem> StutterEvents { get => _stutterEvents; private set => Set(ref _stutterEvents, value); }
    public StutterEventItem? SelectedStutter { get => _selectedStutter; set { if (Set(ref _selectedStutter, value)) UpdateSelectedEvent(); } }
    public bool HasStutters => StutterEvents.Count > 0;
    public bool NoStuttersVisible => HasSession && StutterEvents.Count == 0;
    public bool HasSelectedEvent => SelectedStutter != null;
    public string EventTime { get => _eventTime; private set => Set(ref _eventTime, value); }
    public string EventKind { get => _eventKind; private set => Set(ref _eventKind, value); }
    public string EventDuration { get => _eventDuration; private set => Set(ref _eventDuration, value); }
    public string EventPeak { get => _eventPeak; private set => Set(ref _eventPeak, value); }
    public string EventRatio { get => _eventRatio; private set => Set(ref _eventRatio, value); }
    public string EventCpu { get => _eventCpu; private set => Set(ref _eventCpu, value); }
    public string EventGpu { get => _eventGpu; private set => Set(ref _eventGpu, value); }
    public string EventCpuTemp { get => _eventCpuTemp; private set => Set(ref _eventCpuTemp, value); }
    public string EventGpuTemp { get => _eventGpuTemp; private set => Set(ref _eventGpuTemp, value); }
    public string EventRam { get => _eventRam; private set => Set(ref _eventRam, value); }

    public ObservableCollection<ScenarioItem> Scenarios { get; } = new();
    public ScenarioItem? SelectedScenario { get => _selectedScenario; set => Set(ref _selectedScenario, value); }

    public AsyncRelayCommand StartCaptureCommand { get; }
    public RelayCommand StopCaptureCommand { get; }
    public RelayCommand RefreshProcessesCommand { get; }
    public AsyncRelayCommand RunDemoCommand { get; }
    public RelayCommand GoToDiagnosisCommand { get; }
    public RelayCommand ExportHtmlCommand { get; }
    public RelayCommand ExportJsonCommand { get; }
    public RelayCommand ExportCsvCommand { get; }

    public GameAnalyzerViewModel(AppState state, CaptureService capture)
    {
        _state = state;
        _capture = capture;

        StartCaptureCommand = new AsyncRelayCommand(StartCaptureAsync, () => !IsCapturing);
        StopCaptureCommand = new RelayCommand(() => { try { _cts?.Cancel(); } catch { /* ignore */ } }, () => IsCapturing);
        RefreshProcessesCommand = new RelayCommand(RefreshProcesses);
        RunDemoCommand = new AsyncRelayCommand(RunDemoAsync, () => !IsCapturing);
        GoToDiagnosisCommand = new RelayCommand(() => { if (_session != null) { _state.SelectSession(_session); NavigateRequested?.Invoke(Section.AiDiagnosis); } }, () => HasSession);
        ExportHtmlCommand = new RelayCommand(() => Export("html"), () => HasSession);
        ExportJsonCommand = new RelayCommand(() => Export("json"), () => HasSession);
        ExportCsvCommand = new RelayCommand(() => Export("csv"), () => HasSession);

        _state.EnvironmentChanged += OnEnvironmentChanged;
        _state.SettingsChanged += OnSettingsChanged;
        _state.SessionSaved += s => OnUi(() => { if (_session == null || _session.Id != s.Id) ApplySession(s); });

        DurationSeconds = _state.Settings.DefaultCaptureDurationSeconds.ToString();
        RefreshLocalization();
        OnEnvironmentChanged();
        RefreshProcesses();
        if (_state.CurrentSession != null) ApplySession(_state.CurrentSession);
    }

    public override void OnNavigatedTo()
    {
        RefreshLocalization();
        OnEnvironmentChanged();
        if (Processes.Count == 0) RefreshProcesses();
    }

    protected override void RefreshLocalization()
    {
        var loc = Loc.Instance;
        StatusText = loc.T(IsCapturing ? "Ga.Capturing" : "Ga.Idle");
        OnEnvironmentChanged();
        Scenarios.Clear();
        Scenarios.Add(new ScenarioItem(SyntheticScenario.Healthy, loc.T("Ga.ScenarioHealthy")));
        Scenarios.Add(new ScenarioItem(SyntheticScenario.CpuBoundStutter, loc.T("Ga.ScenarioCpu")));
        Scenarios.Add(new ScenarioItem(SyntheticScenario.GpuBoundSmooth, loc.T("Ga.ScenarioGpu")));
        Scenarios.Add(new ScenarioItem(SyntheticScenario.ThermalThrottling, loc.T("Ga.ScenarioThermal")));
        Scenarios.Add(new ScenarioItem(SyntheticScenario.MemoryPressure, loc.T("Ga.ScenarioMemory")));
        SelectedScenario = Scenarios[1];
        if (_session != null) ApplySession(_session);
    }

    private void OnSettingsChanged()
    {
        if (!IsCapturing && string.IsNullOrWhiteSpace(SessionName))
            DurationSeconds = _state.Settings.DefaultCaptureDurationSeconds.ToString();
        OnEnvironmentChanged();
    }

    private void OnEnvironmentChanged()
    {
        var pm = _state.PresentMon;
        PresentMonOk = pm.Found;
        PresentMonStatus = pm.Found
            ? $"{Loc.Instance.T("Ga.PresentMonReady")} — PresentMon {pm.Version} ({pm.Source})"
            : Loc.Instance.T("Ga.PresentMonMissing");
        OnPropertyChanged(nameof(ShowAdminHint));
    }

    private void RefreshProcesses()
    {
        var list = new List<GameProcessItem>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == Environment.ProcessId) continue;
                bool visible = p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(p.MainWindowTitle);
                string name = p.ProcessName;
                if (!ShowAllProcesses && !visible && !IsKnownGame(name)) continue;
                DateTimeOffset start = DateTimeOffset.MinValue;
                try { start = new DateTimeOffset(p.StartTime); } catch { /* ignore */ }
                list.Add(new GameProcessItem(new GameProcess
                {
                    ProcessId = p.Id,
                    Name = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe",
                    DisplayName = name,
                    MainWindowTitle = p.MainWindowTitle,
                    WorkingSetBytes = SafeWorkingSet(p),
                    HasVisibleWindow = visible,
                    StartTime = start,
                }));
            }
            catch { /* process exited */ }
        }
        var ordered = list.OrderByDescending(x => x.Process.HasVisibleWindow).ThenBy(x => x.Process.Name, StringComparer.OrdinalIgnoreCase).ToList();
        Processes = new ObservableCollection<GameProcessItem>(ordered);
        if (SelectedProcess == null || !Processes.Any(x => x.Process.ProcessId == SelectedProcess.Process.ProcessId))
            SelectedProcess = Processes.FirstOrDefault();
    }

    private static long SafeWorkingSet(Process p)
    {
        try { return p.WorkingSet64; } catch { return 0; }
    }

    private static bool IsKnownGame(string name)
    {
        string n = name.ToLowerInvariant();
        string[] keys = { "cs2", "valorant", "fortnite", "gta", "rdr2", "cyberpunk", "eldenring", "dota2", "overwatch", "r5apex", "pubg", "minecraft", "league", "rocketleague", "warzone", "battlefield", "rainbowsix", "r6", "escapefromtarkov", "destiny2", "witcher", "farcry", "assassinscreed", "horizon", "godofwar", "spiderman", "nfs", "forza", "rust", "ark", "terraria", "stardew" };
        return keys.Any(k => n.Contains(k));
    }

    private async Task StartCaptureAsync()
    {
        if (IsCapturing) return;
        var proc = SelectedProcess?.Process;
        if (proc == null) { StatusText = Loc.Instance.T("Ga.SelectProcessFirst"); return; }
        if (!int.TryParse(DurationSeconds, out int dur) || dur < 5 || dur > 1800) { StatusText = Loc.Instance.T("Set.InvalidNumber"); return; }
        var pm = PresentMonLocator.Locate(_state.Settings.PresentMonPath);
        if (!pm.Found) { StatusText = Loc.Instance.T("Ga.PresentMonMissing"); return; }

        IsCapturing = true;
        _state.IsCapturing = true;
        _state.ActiveProcessName = proc.Name;
        _cts = new CancellationTokenSource();
        StatusText = Loc.Instance.T("Ga.Capturing");
        ProgressPercent = 0;
        ProgressText = "";
        UpdateCommands();

        var progress = new Progress<CaptureProgressInfo>(p =>
        {
            ProgressPercent = p.DurationSeconds > 0 ? Math.Min(100, p.ElapsedSeconds / p.DurationSeconds * 100) : 0;
            ProgressText = $"{Fmt.Int(p.FramesCaptured)} frames · {Fmt.Num(p.ElapsedSeconds, "0")}s / {Fmt.Num(p.DurationSeconds, "0")}s";
        });

        try
        {
            var session = await _capture.RunPresentMonCaptureAsync(proc, SessionName, TimeSpan.FromSeconds(dur), RunNetwork, progress, _cts.Token);
            ApplySession(session);
            StatusText = Loc.Instance.T("Ga.SavedToHistory");
            ProgressPercent = 100;
        }
        catch (PresentMonAccessDeniedException)
        {
            StatusText = Loc.Instance.T("Ga.AccessDenied");
        }
        catch (OperationCanceledException)
        {
            StatusText = Loc.Instance.T("Ga.Idle");
        }
        catch (Exception ex)
        {
            StatusText = Loc.Instance.T("Ga.CaptureFailed") + ": " + ex.Message;
        }
        finally
        {
            IsCapturing = false;
            _state.IsCapturing = false;
            _state.ActiveProcessName = "";
            _cts?.Dispose();
            _cts = null;
            UpdateCommands();
        }
    }

    private async Task RunDemoAsync()
    {
        if (IsCapturing) return;
        IsCapturing = true;
        _state.IsCapturing = true;
        StatusText = Loc.Instance.T("Ga.Capturing");
        ProgressPercent = 10;
        ProgressText = Loc.Instance.T("Ga.Demo");
        UpdateCommands();
        try
        {
            var scenario = SelectedScenario?.Value ?? SyntheticScenario.CpuBoundStutter;
            var session = await _capture.RunSyntheticCaptureAsync(scenario, 60, new Progress<CaptureProgressInfo>(_ => ProgressPercent = 60), CancellationToken.None);
            ApplySession(session);
            ProgressPercent = 100;
            StatusText = Loc.Instance.T("Ga.SavedToHistory");
        }
        catch (Exception ex)
        {
            StatusText = Loc.Instance.T("Ga.CaptureFailed") + ": " + ex.Message;
        }
        finally
        {
            IsCapturing = false;
            _state.IsCapturing = false;
            UpdateCommands();
        }
    }

    private void UpdateCommands()
    {
        StartCaptureCommand.RaiseCanExecuteChanged();
        StopCaptureCommand.RaiseCanExecuteChanged();
        RunDemoCommand.RaiseCanExecuteChanged();
    }

    public void ApplySession(CaptureSession session)
    {
        _session = session;
        var s = session.FrameStats;
        IsSynthetic = session.IsSynthetic;
        ModeBadge = Loc.Instance.T(session.IsSynthetic ? "Ga.SyntheticBadge" : "Ga.RealBadge");
        AvgFps = Fmt.Num(s.AverageFps);
        OneLow = Fmt.Num(s.OnePercentLowFps);
        Median = Fmt.Num(s.MedianFrameTimeMs) + " ms";
        P95 = Fmt.Num(s.P95FrameTimeMs) + " ms";
        P99 = Fmt.Num(s.P99FrameTimeMs) + " ms";
        SlowFrames = Fmt.Int(s.SlowFrameCount) + " (" + Fmt.Num(s.SlowFramePercent) + "%)";
        Stutters = Fmt.Int(s.StutterEventCount) + " · " + Fmt.Num(s.StutterFrequencyPerMinute) + "/min";
        Pacing = Fmt.Num(s.PacingConsistencyPercent) + "%";
        Frames = Fmt.Int(s.FrameCount);
        DurationText = Fmt.Num(s.DurationSeconds) + " s";

        FrameChartValues = session.FrameSeries.Select(p => p.AverageFrameTimeMs).ToArray();
        FrameChartMarkers = session.StutterEvents.Where(e => e.Kind != StutterKind.PerformanceDegradation).Select(e => e.StartTimeSeconds).ToArray();
        HistogramValues = session.HistogramCounts.ToArray();
        HistogramCaption = session.HistogramBucketMs > 0 ? $"{Fmt.Num(session.HistogramBucketMs)} ms / bucket" : "";

        var lang = Loc.Instance.Language;
        StutterEvents = new ObservableCollection<StutterEventItem>(session.StutterEvents.Select(e => new StutterEventItem(e, lang)));
        SelectedStutter = StutterEvents.FirstOrDefault();
        UpdateSelectedEvent();
        OnPropertyChanged(nameof(HasSession));
        OnPropertyChanged(nameof(HasStutters));
        OnPropertyChanged(nameof(NoStuttersVisible));
        GoToDiagnosisCommand.RaiseCanExecuteChanged();
        ExportHtmlCommand.RaiseCanExecuteChanged();
        ExportJsonCommand.RaiseCanExecuteChanged();
        ExportCsvCommand.RaiseCanExecuteChanged();
    }

    private void UpdateSelectedEvent()
    {
        var e = SelectedStutter;
        if (e == null)
        {
            EventTime = EventKind = EventDuration = EventPeak = EventRatio = EventCpu = EventGpu = EventCpuTemp = EventGpuTemp = EventRam = "—";
        }
        else
        {
            EventTime = e.TimeText;
            EventKind = e.KindText;
            EventDuration = e.DurationText;
            EventPeak = e.PeakText;
            EventRatio = e.RatioText;
            EventCpu = e.CpuText;
            EventGpu = e.GpuText;
            EventCpuTemp = e.CpuTempText;
            EventGpuTemp = e.GpuTempText;
            EventRam = e.RamText;
        }
        OnPropertyChanged(nameof(HasSelectedEvent));
    }

    private void Export(string format)
    {
        if (_session == null) return;
        string ext = format switch { "json" => ".json", "csv" => ".csv", _ => ".html" };
        string filter = format switch { "json" => "JSON (*.json)|*.json", "csv" => "CSV (*.csv)|*.csv", _ => "HTML (*.html)|*.html" };
        var dlg = new SaveFileDialog
        {
            FileName = $"frametrace-{_session.StartedAt:yyyyMMdd-HHmmss}{ext}",
            Filter = filter,
            OverwritePrompt = true,
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            string content = format switch
            {
                "json" => ReportExporter.ToJson(_session),
                "csv" => ReportExporter.ToCsv(_session),
                _ => ReportExporter.ToHtml(_session, Loc.Instance.Language),
            };
            File.WriteAllText(dlg.FileName, content, new System.Text.UTF8Encoding(false));
            StatusText = Loc.Instance.T("Hist.Exported") + " — " + Path.GetFileName(dlg.FileName);
        }
        catch (Exception ex)
        {
            StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message;
        }
    }
}
