using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Domain;
using FrameTrace.PresentMon;

namespace FrameTrace.App.ViewModels;

public enum Section
{
    Dashboard = 0,
    LiveMonitor = 1,
    GameAnalyzer = 2,
    AiDiagnosis = 3,
    History = 4,
    SystemInfo = 5,
    Settings = 6,
}

public sealed class MainViewModel : ViewModelBase
{
    private readonly AppState _state;
    private object _currentViewModel;
    private Section _currentSection = Section.Dashboard;
    private string _pageTitle = "", _pageSubtitle = "", _statusText = "", _presentMonText = "", _elevationText = "";
    private bool _isElevated;

    public DashboardViewModel Dashboard { get; }
    public LiveMonitorViewModel LiveMonitor { get; }
    public GameAnalyzerViewModel GameAnalyzer { get; }
    public AiDiagnosisViewModel AiDiagnosis { get; }
    public HistoryViewModel History { get; }
    public SystemInfoViewModel SystemInfo { get; }
    public SettingsViewModel Settings { get; }

    public object CurrentViewModel { get => _currentViewModel; private set => Set(ref _currentViewModel, value); }
    public Section CurrentSection { get => _currentSection; private set => Set(ref _currentSection, value); }
    public string PageTitle { get => _pageTitle; private set => Set(ref _pageTitle, value); }
    public string PageSubtitle { get => _pageSubtitle; private set => Set(ref _pageSubtitle, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string PresentMonText { get => _presentMonText; private set => Set(ref _presentMonText, value); }
    public string ElevationText { get => _elevationText; private set => Set(ref _elevationText, value); }
    public bool IsElevated { get => _isElevated; private set => Set(ref _isElevated, value); }

    public RelayCommand NavigateCommand { get; }
    public RelayCommand ToggleLanguageCommand { get; }

    public MainViewModel(
        AppState state,
        DashboardViewModel dashboard,
        LiveMonitorViewModel liveMonitor,
        GameAnalyzerViewModel gameAnalyzer,
        AiDiagnosisViewModel aiDiagnosis,
        HistoryViewModel history,
        SystemInfoViewModel systemInfo,
        SettingsViewModel settings)
    {
        _state = state;
        Dashboard = dashboard;
        LiveMonitor = liveMonitor;
        GameAnalyzer = gameAnalyzer;
        AiDiagnosis = aiDiagnosis;
        History = history;
        SystemInfo = systemInfo;
        Settings = settings;
        _currentViewModel = dashboard;
        GameAnalyzer.NavigateRequested = Navigate;
        AiDiagnosis.NavigateRequested = Navigate;
        History.NavigateRequested = Navigate;

        NavigateCommand = new RelayCommand(p =>
        {
            if (p is Section s) Navigate(s);
            else if (p is string str && Enum.TryParse<Section>(str, true, out var parsed)) Navigate(parsed);
        });
        ToggleLanguageCommand = new RelayCommand(() =>
        {
            var next = _state.Settings.Language == Language.Persian ? Language.English : Language.Persian;
            _state.UpdateSettings(_state.Settings with { Language = next });
        });

        _state.SettingsChanged += () => OnUi(RefreshChrome);
        _state.EnvironmentChanged += () => OnUi(RefreshChrome);
        _state.SessionSaved += _ => OnUi(RefreshChrome);
        RefreshChrome();
        UpdatePageText();
    }

    public void Navigate(Section section)
    {
        CurrentSection = section;
        CurrentViewModel = section switch
        {
            Section.Dashboard => Dashboard,
            Section.LiveMonitor => LiveMonitor,
            Section.GameAnalyzer => GameAnalyzer,
            Section.AiDiagnosis => AiDiagnosis,
            Section.History => History,
            Section.SystemInfo => SystemInfo,
            _ => Settings,
        };
        UpdatePageText();
        switch (section)
        {
            case Section.Dashboard: Dashboard.OnNavigatedTo(); break;
            case Section.LiveMonitor: LiveMonitor.OnNavigatedTo(); break;
            case Section.GameAnalyzer: GameAnalyzer.OnNavigatedTo(); break;
            case Section.AiDiagnosis: AiDiagnosis.OnNavigatedTo(); break;
            case Section.History: History.OnNavigatedTo(); break;
            case Section.SystemInfo: SystemInfo.OnNavigatedTo(); break;
            case Section.Settings: Settings.OnNavigatedTo(); break;
        }
    }

    protected override void RefreshLocalization()
    {
        UpdatePageText();
        RefreshChrome();
    }

    private void UpdatePageText()
    {
        var loc = Loc.Instance;
        (PageTitle, PageSubtitle) = CurrentSection switch
        {
            Section.Dashboard => (loc.T("Dash.Title"), loc.T("Dash.Subtitle")),
            Section.LiveMonitor => (loc.T("Live.Title"), loc.T("Live.Subtitle")),
            Section.GameAnalyzer => (loc.T("Ga.Title"), loc.T("Ga.Subtitle")),
            Section.AiDiagnosis => (loc.T("Ai.Title"), loc.T("Ai.Subtitle")),
            Section.History => (loc.T("Hist.Title"), loc.T("Hist.Subtitle")),
            Section.SystemInfo => (loc.T("Sys.Title"), loc.T("Sys.Subtitle")),
            _ => (loc.T("Set.Title"), loc.T("Set.Subtitle")),
        };
    }

    private void RefreshChrome()
    {
        var loc = Loc.Instance;
        StatusText = loc.T(_state.IsCapturing ? "Main.StatusCapturing" : "Main.StatusReady");
        var pm = _state.PresentMon;
        PresentMonText = pm.Found ? $"PresentMon {pm.Version}" : loc.T("Main.PresentMonMissing");
        IsElevated = PresentMonCaptureService.IsElevated();
        ElevationText = loc.T(IsElevated ? "Common.Admin" : "Common.NotAdmin");
        UpdatePageText();
    }
}
