using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Persistence;
using FrameTrace.Reporting;
using Microsoft.Win32;

namespace FrameTrace.App.ViewModels;

public sealed class SessionListItem
{
    public CaptureSession Session { get; }
    public string Name { get; }
    public string Game { get; }
    public string DateText { get; }
    public string DurationText { get; }
    public string FpsText { get; }
    public string LowText { get; }
    public string StutterText { get; }
    public string StatusText { get; }
    public string ModeText { get; }
    public int StatusLevel { get; }
    public bool IsSynthetic { get; }
    public string Line { get; }

    public SessionListItem(CaptureSession s, Language lang)
    {
        Session = s;
        Name = s.Name;
        Game = s.GameName;
        DateText = s.StartedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm");
        DurationText = Fmt.Num(s.DurationSeconds) + " s";
        FpsText = Fmt.Num(s.FrameStats.AverageFps);
        LowText = Fmt.Num(s.FrameStats.OnePercentLowFps);
        StutterText = Fmt.Int(s.FrameStats.StutterEventCount);
        StatusText = Localizer.Status(s.Report.Status, lang);
        StatusLevel = (int)s.Report.Status;
        ModeText = Localizer.T(s.IsSynthetic ? TextKeys.ReportModeSynthetic : TextKeys.ReportModePresentMon, lang);
        IsSynthetic = s.IsSynthetic;
        Line = $"{DateText} · {FpsText} FPS · {StatusText}";
    }

    public override string ToString() => $"{Name} ({DateText})";
}

public sealed class SortItem
{
    public string Key { get; }
    public string Label { get; }
    public SortItem(string key, string label) { Key = key; Label = label; }
    public override string ToString() => Label;
}

public sealed class ComparisonRow
{
    public string Metric { get; init; } = "";
    public string BaselineValue { get; init; } = "";
    public string CandidateValue { get; init; } = "";
    public string DeltaText { get; init; } = "";
    public int DeltaLevel { get; init; }
}

public sealed class HistoryViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly SqliteSessionRepository _repository;

    public Action<Section>? NavigateRequested { get; set; }

    private ObservableCollection<SessionListItem> _sessions = new();
    private SessionListItem? _selectedSession;
    private SessionListItem? _baseline;
    private SessionListItem? _candidate;
    private string _searchText = "";
    private SortItem? _selectedSort;
    private string _notesText = "", _verdictText = "", _statusText = "";
    private int _verdictLevel;
    private bool _hasComparison, _hasSelection;
    private ObservableCollection<ComparisonRow> _comparisonRows = new();
    private ObservableCollection<string> _warnings = new();

    public ObservableCollection<SessionListItem> Sessions { get => _sessions; private set => Set(ref _sessions, value); }
    public ObservableCollection<SortItem> SortOptions { get; } = new();
    public SortItem? SelectedSort
    {
        get => _selectedSort;
        set { if (Set(ref _selectedSort, value) && value != null) _ = LoadAsync(); }
    }
    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) _ = LoadAsync(); }
    }
    public SessionListItem? SelectedSession
    {
        get => _selectedSession;
        set
        {
            if (Set(ref _selectedSession, value))
            {
                NotesText = value?.Session.Notes ?? "";
                HasSelection = value != null;
                RaiseSelection();
                RaiseCommands();
            }
        }
    }
    public SessionListItem? Baseline { get => _baseline; set => Set(ref _baseline, value); }
    public SessionListItem? Candidate { get => _candidate; set => Set(ref _candidate, value); }
    public string NotesText { get => _notesText; set => Set(ref _notesText, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public bool HasSelection { get => _hasSelection; private set => Set(ref _hasSelection, value); }
    public bool IsEmpty => Sessions.Count == 0;
    public bool HasSessions => Sessions.Count > 0;
    public bool HasComparison { get => _hasComparison; private set => Set(ref _hasComparison, value); }
    public ObservableCollection<ComparisonRow> ComparisonRows { get => _comparisonRows; private set => Set(ref _comparisonRows, value); }
    public ObservableCollection<string> Warnings { get => _warnings; private set => Set(ref _warnings, value); }
    public bool HasWarnings => Warnings.Count > 0;
    public string VerdictText { get => _verdictText; private set => Set(ref _verdictText, value); }
    public int VerdictLevel { get => _verdictLevel; private set => Set(ref _verdictLevel, value); }

    // selected session details
    private string _detailName = "—", _detailGame = "—", _detailDate = "—", _detailDuration = "—", _detailFps = "—", _detailLow = "—", _detailP95 = "—", _detailP99 = "—", _detailStutters = "—", _detailPacing = "—", _detailStatus = "—", _detailMode = "—";
    private int _detailStatusLevel = 3;
    public string DetailName { get => _detailName; private set => Set(ref _detailName, value); }
    public string DetailGame { get => _detailGame; private set => Set(ref _detailGame, value); }
    public string DetailDate { get => _detailDate; private set => Set(ref _detailDate, value); }
    public string DetailDuration { get => _detailDuration; private set => Set(ref _detailDuration, value); }
    public string DetailFps { get => _detailFps; private set => Set(ref _detailFps, value); }
    public string DetailLow { get => _detailLow; private set => Set(ref _detailLow, value); }
    public string DetailP95 { get => _detailP95; private set => Set(ref _detailP95, value); }
    public string DetailP99 { get => _detailP99; private set => Set(ref _detailP99, value); }
    public string DetailStutters { get => _detailStutters; private set => Set(ref _detailStutters, value); }
    public string DetailPacing { get => _detailPacing; private set => Set(ref _detailPacing, value); }
    public string DetailStatus { get => _detailStatus; private set => Set(ref _detailStatus, value); }
    public string DetailMode { get => _detailMode; private set => Set(ref _detailMode, value); }
    public int DetailStatusLevel { get => _detailStatusLevel; private set => Set(ref _detailStatusLevel, value); }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand CompareCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public RelayCommand OpenDiagnosisCommand { get; }
    public AsyncRelayCommand SaveNotesCommand { get; }
    public RelayCommand ExportHtmlCommand { get; }
    public RelayCommand ExportJsonCommand { get; }
    public RelayCommand ExportCsvCommand { get; }

    public HistoryViewModel(AppState state, SqliteSessionRepository repository)
    {
        _state = state;
        _repository = repository;
        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        CompareCommand = new RelayCommand(Compare, () => Baseline != null && Candidate != null);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedSession != null);
        OpenDiagnosisCommand = new RelayCommand(OpenDiagnosis, () => SelectedSession != null);
        SaveNotesCommand = new AsyncRelayCommand(SaveNotesAsync, () => SelectedSession != null);
        ExportHtmlCommand = new RelayCommand(() => Export("html"), () => SelectedSession != null);
        ExportJsonCommand = new RelayCommand(() => Export("json"), () => SelectedSession != null);
        ExportCsvCommand = new RelayCommand(() => Export("csv"), () => SelectedSession != null);
        _state.SessionSaved += s => OnUi(() => { _ = LoadAsync(); });
        _state.SettingsChanged += () => OnUi(RefreshLocalization);
        RefreshLocalization();
    }

    public override void OnNavigatedTo()
    {
        RefreshLocalization();
        _ = LoadAsync();
    }

    protected override void RefreshLocalization()
    {
        var loc = Loc.Instance;
        string? currentKey = SelectedSort?.Key;
        SortOptions.Clear();
        SortOptions.Add(new SortItem("date_desc", loc.T("Hist.SortDateDesc")));
        SortOptions.Add(new SortItem("date_asc", loc.T("Hist.SortDateAsc")));
        SortOptions.Add(new SortItem("name", loc.T("Hist.SortName")));
        SortOptions.Add(new SortItem("fps_desc", loc.T("Hist.SortFpsDesc")));
        SortOptions.Add(new SortItem("fps_asc", loc.T("Hist.SortFpsAsc")));
        SortOptions.Add(new SortItem("stutters_desc", loc.T("Hist.SortStutters")));
        _selectedSort = SortOptions.FirstOrDefault(s => s.Key == currentKey) ?? SortOptions[0];
        OnPropertyChanged(nameof(SelectedSort));
        if (SelectedSession != null) RaiseSelection();
        if (HasComparison && Baseline != null && Candidate != null) Compare();
    }

    private async Task LoadAsync()
    {
        try
        {
            var list = await _repository.ListSessionsAsync(SearchText, SelectedSort?.Key ?? "date_desc").ConfigureAwait(false);
            var lang = Loc.Instance.Language;
            OnUi(() =>
            {
                var items = list.Select(s => new SessionListItem(s, lang)).ToList();
                Guid? selectedId = SelectedSession?.Session.Id;
                Guid? baselineId = Baseline?.Session.Id;
                Guid? candidateId = Candidate?.Session.Id;
                Sessions = new ObservableCollection<SessionListItem>(items);
                SelectedSession = items.FirstOrDefault(x => x.Session.Id == selectedId) ?? items.FirstOrDefault();
                Baseline = items.FirstOrDefault(x => x.Session.Id == baselineId) ?? items.Skip(1).FirstOrDefault() ?? items.FirstOrDefault();
                Candidate = items.FirstOrDefault(x => x.Session.Id == candidateId) ?? items.FirstOrDefault();
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(HasSessions));
                RaiseCommands();
            });
        }
        catch (Exception ex)
        {
            OnUi(() => StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message);
        }
    }

    private void RaiseSelection()
    {
        var s = SelectedSession?.Session;
        if (s == null)
        {
            DetailName = DetailGame = DetailDate = DetailDuration = DetailFps = DetailLow = DetailP95 = DetailP99 = DetailStutters = DetailPacing = DetailStatus = DetailMode = "—";
            return;
        }
        var lang = Loc.Instance.Language;
        DetailName = s.Name;
        DetailGame = string.IsNullOrWhiteSpace(s.ProcessName) ? s.GameName : $"{s.GameName} ({s.ProcessName})";
        DetailDate = s.StartedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm");
        DetailDuration = Fmt.Num(s.DurationSeconds) + " s";
        DetailFps = Fmt.Num(s.FrameStats.AverageFps);
        DetailLow = Fmt.Num(s.FrameStats.OnePercentLowFps);
        DetailP95 = Fmt.Num(s.FrameStats.P95FrameTimeMs) + " ms";
        DetailP99 = Fmt.Num(s.FrameStats.P99FrameTimeMs) + " ms";
        DetailStutters = Fmt.Int(s.FrameStats.StutterEventCount) + " · " + Fmt.Num(s.FrameStats.StutterFrequencyPerMinute) + "/min";
        DetailPacing = Fmt.Num(s.FrameStats.PacingConsistencyPercent) + "%";
        DetailStatus = Localizer.Status(s.Report.Status, lang);
        DetailStatusLevel = (int)s.Report.Status;
        DetailMode = Localizer.T(s.IsSynthetic ? TextKeys.ReportModeSynthetic : TextKeys.ReportModePresentMon, lang);
    }

    private void RaiseCommands()
    {
        CompareCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
        OpenDiagnosisCommand.RaiseCanExecuteChanged();
        SaveNotesCommand.RaiseCanExecuteChanged();
        ExportHtmlCommand.RaiseCanExecuteChanged();
        ExportJsonCommand.RaiseCanExecuteChanged();
        ExportCsvCommand.RaiseCanExecuteChanged();
    }

    private void Compare()
    {
        if (Baseline == null || Candidate == null) { StatusText = Loc.Instance.T("Hist.SelectBoth"); return; }
        var cmp = BaselineComparer.Compare(Baseline.Session, Candidate.Session);
        var lang = Loc.Instance.Language;
        var rows = new List<ComparisonRow>
        {
            Row(Loc.Instance.T("Hist.AvgFps"), Fmt.Num(Baseline.Session.FrameStats.AverageFps), Fmt.Num(Candidate.Session.FrameStats.AverageFps), cmp.AvgFpsDeltaPercent, "%", higherIsBetter: true),
            Row(Loc.Instance.T("Hist.OneLow"), Fmt.Num(Baseline.Session.FrameStats.OnePercentLowFps), Fmt.Num(Candidate.Session.FrameStats.OnePercentLowFps), cmp.OnePercentLowDeltaPercent, "%", higherIsBetter: true),
            Row(Loc.Instance.T("Hist.P95"), Fmt.Num(Baseline.Session.FrameStats.P95FrameTimeMs) + " ms", Fmt.Num(Candidate.Session.FrameStats.P95FrameTimeMs) + " ms", cmp.P95DeltaMs, " ms", higherIsBetter: false),
            Row(Loc.Instance.T("Hist.P99"), Fmt.Num(Baseline.Session.FrameStats.P99FrameTimeMs) + " ms", Fmt.Num(Candidate.Session.FrameStats.P99FrameTimeMs) + " ms", cmp.P99DeltaMs, " ms", higherIsBetter: false),
            new ComparisonRow
            {
                Metric = Loc.Instance.T("Hist.Stutters"),
                BaselineValue = Fmt.Int(Baseline.Session.FrameStats.StutterEventCount),
                CandidateValue = Fmt.Int(Candidate.Session.FrameStats.StutterEventCount),
                DeltaText = (cmp.StutterDelta > 0 ? "+" : "") + Fmt.Int(cmp.StutterDelta),
                DeltaLevel = cmp.StutterDelta < 0 ? 0 : cmp.StutterDelta > 0 ? 2 : 3,
            },
            Row(Loc.Instance.T("Hist.CpuAvg"), Fmt.Num(Baseline.Session.Telemetry.CpuAvgPercent) + "%", Fmt.Num(Candidate.Session.Telemetry.CpuAvgPercent) + "%", cmp.CpuAvgDeltaPercent, " pp", null),
            Row(Loc.Instance.T("Hist.GpuAvg"), Fmt.Num(Baseline.Session.Telemetry.GpuAvgPercent) + "%", Fmt.Num(Candidate.Session.Telemetry.GpuAvgPercent) + "%", cmp.GpuAvgDeltaPercent, " pp", null),
            Row(Loc.Instance.T("Hist.RamAvg"), Fmt.Num(Baseline.Session.Telemetry.RamAvgUsedPercent) + "%", Fmt.Num(Candidate.Session.Telemetry.RamAvgUsedPercent) + "%", cmp.RamAvgDeltaPercent, " pp", null),
            Row(Loc.Instance.T("Hist.CpuTemp"), Fmt.Num(Baseline.Session.Telemetry.CpuMaxTemperatureC) + "°C", Fmt.Num(Candidate.Session.Telemetry.CpuMaxTemperatureC) + "°C", cmp.CpuTempDeltaC, "°C", null),
            Row(Loc.Instance.T("Hist.GpuTemp"), Fmt.Num(Baseline.Session.Telemetry.GpuMaxTemperatureC) + "°C", Fmt.Num(Candidate.Session.Telemetry.GpuMaxTemperatureC) + "°C", cmp.GpuTempDeltaC, "°C", null),
        };
        ComparisonRows = new ObservableCollection<ComparisonRow>(rows);
        Warnings = new ObservableCollection<string>(cmp.Warnings.Select(w => Localizer.T(w, lang)));
        VerdictText = Localizer.T(cmp.VerdictKey, lang);
        VerdictLevel = cmp.VerdictKey == TextKeys.VerdictImproved ? 0 : cmp.VerdictKey == TextKeys.VerdictRegressed ? 2 : cmp.VerdictKey == TextKeys.VerdictNoChange ? 3 : 1;
        HasComparison = true;
        OnPropertyChanged(nameof(HasWarnings));
    }

    private static ComparisonRow Row(string metric, string baseVal, string candVal, double? delta, string unit, bool? higherIsBetter)
    {
        if (!delta.HasValue)
            return new ComparisonRow { Metric = metric, BaselineValue = baseVal, CandidateValue = candVal, DeltaText = "—", DeltaLevel = 3 };
        string sign = delta.Value > 0 ? "+" : "";
        int level = 3;
        if (higherIsBetter.HasValue && Math.Abs(delta.Value) >= 1.0)
        {
            bool better = higherIsBetter.Value ? delta.Value > 0 : delta.Value < 0;
            level = better ? 0 : 2;
        }
        return new ComparisonRow
        {
            Metric = metric,
            BaselineValue = baseVal,
            CandidateValue = candVal,
            DeltaText = sign + Fmt.Num(delta.Value) + unit,
            DeltaLevel = level,
        };
    }

    private async Task DeleteAsync()
    {
        var item = SelectedSession;
        if (item == null) return;
        var res = MessageBox.Show(Loc.Instance.T("Hist.DeleteConfirm"), Loc.Instance.T("Hist.Delete"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res != MessageBoxResult.Yes) return;
        try
        {
            await _repository.DeleteSessionAsync(item.Session.Id).ConfigureAwait(false);
            if (_state.CurrentSession?.Id == item.Session.Id) _state.SelectSession(null);
            await LoadAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            OnUi(() => StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message);
        }
    }

    private void OpenDiagnosis()
    {
        var item = SelectedSession;
        if (item == null) return;
        _state.SelectSession(item.Session);
        NavigateRequested?.Invoke(Section.AiDiagnosis);
    }

    private async Task SaveNotesAsync()
    {
        var item = SelectedSession;
        if (item == null) return;
        try
        {
            await _repository.UpdateNotesAsync(item.Session.Id, NotesText).ConfigureAwait(false);
            OnUi(() => StatusText = Loc.Instance.T("Common.Saved"));
            await LoadAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            OnUi(() => StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message);
        }
    }

    private void Export(string format)
    {
        var item = SelectedSession;
        if (item == null) return;
        string ext = format switch { "json" => ".json", "csv" => ".csv", _ => ".html" };
        string filter = format switch { "json" => "JSON (*.json)|*.json", "csv" => "CSV (*.csv)|*.csv", _ => "HTML (*.html)|*.html" };
        var dlg = new SaveFileDialog
        {
            FileName = $"frametrace-{item.Session.StartedAt:yyyyMMdd-HHmmss}{ext}",
            Filter = filter,
            OverwritePrompt = true,
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            string content = format switch
            {
                "json" => ReportExporter.ToJson(item.Session),
                "csv" => ReportExporter.ToCsv(item.Session),
                _ => ReportExporter.ToHtml(item.Session, Loc.Instance.Language),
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
