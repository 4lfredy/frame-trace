using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Domain;
using FrameTrace.Persistence;
using Microsoft.Win32;

namespace FrameTrace.App.ViewModels;

public sealed class LanguageItem
{
    public Language Value { get; }
    public string Label { get; }
    public LanguageItem(Language value, string label) { Value = value; Label = label; }
    public override string ToString() => Label;
}

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly JsonSettingsStore _settingsStore;
    private readonly DpapiSecretStore _secrets;
    private readonly SqliteSessionRepository _repository;

    private string _sampleInterval = "1000", _defaultDuration = "60", _stutterRatio = "2", _minSpike = "6", _slowRatio = "2", _longFreeze = "250";
    private bool _keepRawCsv, _aiEnabled, _aiConsent;
    private string _presentMonPath = "", _networkEndpoint = "1.1.1.1", _pingCount = "20", _aiBaseUrl = "", _aiModel = "", _apiKeyInput = "", _keyStatus = "", _statusText = "";
    private bool _hasKey;
    private LanguageItem? _selectedLanguage;

    public ObservableCollection<LanguageItem> Languages { get; } = new();
    public LanguageItem? SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (Set(ref _selectedLanguage, value) && value != null && _state.Settings.Language != value.Value)
            {
                _state.UpdateSettings(_state.Settings with { Language = value.Value });
            }
        }
    }

    public string SampleInterval { get => _sampleInterval; set => Set(ref _sampleInterval, value); }
    public string DefaultDuration { get => _defaultDuration; set => Set(ref _defaultDuration, value); }
    public string StutterRatio { get => _stutterRatio; set => Set(ref _stutterRatio, value); }
    public string MinSpike { get => _minSpike; set => Set(ref _minSpike, value); }
    public string SlowRatio { get => _slowRatio; set => Set(ref _slowRatio, value); }
    public string LongFreeze { get => _longFreeze; set => Set(ref _longFreeze, value); }
    public bool KeepRawCsv { get => _keepRawCsv; set => Set(ref _keepRawCsv, value); }
    public string PresentMonPath { get => _presentMonPath; set => Set(ref _presentMonPath, value); }
    public string NetworkEndpoint { get => _networkEndpoint; set => Set(ref _networkEndpoint, value); }
    public string PingCount { get => _pingCount; set => Set(ref _pingCount, value); }
    public bool AiEnabled { get => _aiEnabled; set => Set(ref _aiEnabled, value); }
    public bool AiConsent { get => _aiConsent; set => Set(ref _aiConsent, value); }
    public string AiBaseUrl { get => _aiBaseUrl; set => Set(ref _aiBaseUrl, value); }
    public string AiModel { get => _aiModel; set => Set(ref _aiModel, value); }
    public string ApiKeyInput { get => _apiKeyInput; set => Set(ref _apiKeyInput, value); }
    public string KeyStatus { get => _keyStatus; private set => Set(ref _keyStatus, value); }
    public bool HasKey { get => _hasKey; private set => Set(ref _hasKey, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public RelayCommand SaveCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand BrowsePresentMonCommand { get; }
    public RelayCommand SaveKeyCommand { get; }
    public RelayCommand ClearKeyCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public AsyncRelayCommand DeleteAllDataCommand { get; }

    public SettingsViewModel(AppState state, JsonSettingsStore settingsStore, DpapiSecretStore secrets, SqliteSessionRepository repository)
    {
        _state = state;
        _settingsStore = settingsStore;
        _secrets = secrets;
        _repository = repository;

        SaveCommand = new RelayCommand(Save);
        ResetCommand = new RelayCommand(Reset);
        BrowsePresentMonCommand = new RelayCommand(BrowsePresentMon);
        SaveKeyCommand = new RelayCommand(SaveKey);
        ClearKeyCommand = new RelayCommand(ClearKey);
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        DeleteAllDataCommand = new AsyncRelayCommand(DeleteAllData);

        _state.SettingsChanged += () => OnUi(RefreshLocalization);
        RefreshLocalization();
        LoadFromSettings();
    }

    public override void OnNavigatedTo()
    {
        RefreshLocalization();
        LoadFromSettings();
    }

    protected override void RefreshLocalization()
    {
        var loc = Loc.Instance;
        Languages.Clear();
        Languages.Add(new LanguageItem(Language.Persian, loc.T("Set.LanguageFa")));
        Languages.Add(new LanguageItem(Language.English, loc.T("Set.LanguageEn")));
        _selectedLanguage = Languages.FirstOrDefault(l => l.Value == _state.Settings.Language);
        OnPropertyChanged(nameof(SelectedLanguage));
        UpdateKeyStatus();
    }

    private void LoadFromSettings()
    {
        var s = _state.Settings;
        SampleInterval = s.HardwareSampleIntervalMs.ToString();
        DefaultDuration = s.DefaultCaptureDurationSeconds.ToString();
        StutterRatio = s.StutterThresholdRatio.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        MinSpike = s.MinSpikeMs.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        SlowRatio = s.SlowFrameRatio.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        LongFreeze = s.LongFreezeMs.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        KeepRawCsv = s.KeepRawCsv;
        PresentMonPath = s.PresentMonPath;
        NetworkEndpoint = s.NetworkEndpoint;
        PingCount = s.NetworkPingCount.ToString();
        AiEnabled = s.AiEnabled;
        AiConsent = s.AiConsentGiven;
        AiBaseUrl = s.AiBaseUrl;
        AiModel = s.AiModel;
        ApiKeyInput = "";
        UpdateKeyStatus();
    }

    private void UpdateKeyStatus()
    {
        HasKey = _secrets.HasSecret;
        KeyStatus = Loc.Instance.T(HasKey ? "Set.KeyStored" : "Set.KeyNotStored");
    }

    private void Save()
    {
        if (!int.TryParse(SampleInterval, out int interval) ||
            !int.TryParse(DefaultDuration, out int duration) ||
            !double.TryParse(StutterRatio, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ratio) ||
            !double.TryParse(MinSpike, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double minSpike) ||
            !double.TryParse(SlowRatio, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double slowRatio) ||
            !double.TryParse(LongFreeze, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double freeze) ||
            !int.TryParse(PingCount, out int pingCount))
        {
            StatusText = Loc.Instance.T("Set.InvalidNumber");
            return;
        }

        var updated = _state.Settings with
        {
            Language = SelectedLanguage?.Value ?? _state.Settings.Language,
            HardwareSampleIntervalMs = interval,
            DefaultCaptureDurationSeconds = duration,
            StutterThresholdRatio = ratio,
            MinSpikeMs = minSpike,
            SlowFrameRatio = slowRatio,
            LongFreezeMs = freeze,
            KeepRawCsv = KeepRawCsv,
            PresentMonPath = PresentMonPath.Trim(),
            NetworkEndpoint = NetworkEndpoint.Trim(),
            NetworkPingCount = pingCount,
            AiEnabled = AiEnabled,
            AiConsentGiven = AiConsent,
            AiBaseUrl = AiBaseUrl.Trim(),
            AiModel = AiModel.Trim(),
        };
        _state.UpdateSettings(updated);
        _state.RefreshEnvironment();
        LoadFromSettings();
        StatusText = Loc.Instance.T("Set.Saved");
    }

    private void Reset()
    {
        var res = MessageBox.Show(Loc.Instance.T("Set.ResetConfirm"), Loc.Instance.T("Set.Reset"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res != MessageBoxResult.Yes) return;
        _settingsStore.Reset();
        var defaults = new AppSettings { Language = _state.Settings.Language };
        _state.UpdateSettings(defaults);
        _state.RefreshEnvironment();
        LoadFromSettings();
        StatusText = Loc.Instance.T("Set.Saved");
    }

    private void BrowsePresentMon()
    {
        var dlg = new OpenFileDialog { Filter = "PresentMon (PresentMon.exe)|PresentMon.exe|Executable (*.exe)|*.exe", CheckFileExists = true };
        if (dlg.ShowDialog() == true) PresentMonPath = dlg.FileName;
    }

    private void SaveKey()
    {
        string key = (ApiKeyInput ?? "").Trim();
        if (string.IsNullOrEmpty(key)) { StatusText = Loc.Instance.T("Set.InvalidNumber"); return; }
        try
        {
            _secrets.SetSecret(key);
            ApiKeyInput = "";
            UpdateKeyStatus();
            StatusText = Loc.Instance.T("Set.KeySaved");
        }
        catch (Exception ex)
        {
            StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message;
        }
    }

    private void ClearKey()
    {
        _secrets.Clear();
        UpdateKeyStatus();
        StatusText = Loc.Instance.T("Set.KeyCleared");
    }

    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _settingsStore.DataDirectory + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message;
        }
    }

    private async Task DeleteAllData()
    {
        var res = MessageBox.Show(Loc.Instance.T("Set.DeleteAllConfirm"), Loc.Instance.T("Set.DeleteAll"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (res != MessageBoxResult.Yes) return;
        try
        {
            await _repository.DeleteAllAsync().ConfigureAwait(false);
            _state.SelectSession(null);
            OnUi(() => StatusText = Loc.Instance.T("Set.Deleted"));
        }
        catch (Exception ex)
        {
            OnUi(() => StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message);
        }
    }
}
