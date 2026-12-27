using System.Collections.ObjectModel;
using System.Windows;
using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Persistence;
using FrameTrace.PresentMon;

namespace FrameTrace.App.ViewModels;

public sealed class SensorItem
{
    public string Name { get; init; } = "";
    public bool Available { get; init; }
    public string StatusText { get; init; } = "";
    public string Detail { get; init; } = "";
}

public sealed class SystemInfoViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly JsonSettingsStore _settingsStore;

    private string _cpuName = "—", _cores = "—", _gpuName = "—", _gpuMem = "—", _ram = "—", _ramConfig = "—", _storage = "—", _windows = "—", _power = "—", _display = "—", _motherboard = "—";
    private string _pmStatus = "—", _pmVersion = "—", _pmPath = "—", _pmSource = "—", _elevated = "—", _appVersion = "—", _dataDir = "—", _lhmError = "", _statusText = "";
    private bool _pmFound;
    private ObservableCollection<SensorItem> _sensors = new();

    public string CpuName { get => _cpuName; private set => Set(ref _cpuName, value); }
    public string Cores { get => _cores; private set => Set(ref _cores, value); }
    public string GpuName { get => _gpuName; private set => Set(ref _gpuName, value); }
    public string GpuMem { get => _gpuMem; private set => Set(ref _gpuMem, value); }
    public string Ram { get => _ram; private set => Set(ref _ram, value); }
    public string RamConfig { get => _ramConfig; private set => Set(ref _ramConfig, value); }
    public string Storage { get => _storage; private set => Set(ref _storage, value); }
    public string Windows { get => _windows; private set => Set(ref _windows, value); }
    public string Power { get => _power; private set => Set(ref _power, value); }
    public string Display { get => _display; private set => Set(ref _display, value); }
    public string Motherboard { get => _motherboard; private set => Set(ref _motherboard, value); }
    public string PresentMonStatus { get => _pmStatus; private set => Set(ref _pmStatus, value); }
    public string PresentMonVersion { get => _pmVersion; private set => Set(ref _pmVersion, value); }
    public string PresentMonPath { get => _pmPath; private set => Set(ref _pmPath, value); }
    public string PresentMonSource { get => _pmSource; private set => Set(ref _pmSource, value); }
    public bool PresentMonFound { get => _pmFound; private set => Set(ref _pmFound, value); }
    public string Elevated { get => _elevated; private set => Set(ref _elevated, value); }
    public string AppVersion { get => _appVersion; private set => Set(ref _appVersion, value); }
    public string DataDir { get => _dataDir; private set => Set(ref _dataDir, value); }
    public string LhmError { get => _lhmError; private set => Set(ref _lhmError, value); }
    public bool HasLhmError => !string.IsNullOrWhiteSpace(LhmError);
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public ObservableCollection<SensorItem> Sensors { get => _sensors; private set => Set(ref _sensors, value); }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand CopyInfoCommand { get; }

    public SystemInfoViewModel(AppState state, JsonSettingsStore settingsStore)
    {
        _state = state;
        _settingsStore = settingsStore;
        RefreshCommand = new RelayCommand(() => { _state.RefreshEnvironment(); Refresh(); });
        CopyInfoCommand = new RelayCommand(CopyInfo);
        _state.EnvironmentChanged += () => OnUi(Refresh);
        _state.SettingsChanged += () => OnUi(RefreshLocalization);
        RefreshLocalization();
        Refresh();
    }

    public override void OnNavigatedTo()
    {
        RefreshLocalization();
        Refresh();
    }

    protected override void RefreshLocalization()
    {
        Refresh();
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        var hw = _state.Hardware;
        CpuName = string.IsNullOrWhiteSpace(hw.CpuName) ? "—" : hw.CpuName;
        Cores = hw.CpuPhysicalCores > 0 ? $"{hw.CpuPhysicalCores}C / {hw.CpuLogicalProcessors}T" : "—";
        GpuName = string.IsNullOrWhiteSpace(hw.GpuName) ? "—" : hw.GpuName;
        GpuMem = hw.GpuMemoryTotalMb.HasValue ? Fmt.Num(hw.GpuMemoryTotalMb, "0") + " MB" : "—";
        Ram = hw.RamTotalGb > 0 ? Fmt.Num(hw.RamTotalGb, "0.#") + " GB" : "—";
        RamConfig = string.IsNullOrWhiteSpace(hw.RamConfiguration) ? "—" : hw.RamConfiguration;
        Storage = hw.StorageDevices.Count > 0 ? string.Join("\n", hw.StorageDevices) : "—";
        Windows = string.IsNullOrWhiteSpace(hw.WindowsVersion) ? "—" : hw.WindowsVersion;
        Power = string.IsNullOrWhiteSpace(hw.PowerProfile) ? "—" : hw.PowerProfile;
        Display = hw.DisplayWidth > 0 ? $"{hw.DisplayWidth}×{hw.DisplayHeight} @ {hw.RefreshRateHz} Hz" : "—";
        Motherboard = string.IsNullOrWhiteSpace(hw.Motherboard) ? "—" : hw.Motherboard;

        var pm = _state.PresentMon;
        PresentMonFound = pm.Found;
        PresentMonStatus = loc.T(pm.Found ? "Sys.Found" : "Sys.NotFound");
        PresentMonVersion = string.IsNullOrWhiteSpace(pm.Version) ? "—" : pm.Version;
        PresentMonPath = string.IsNullOrWhiteSpace(pm.Path) ? "—" : pm.Path;
        PresentMonSource = string.IsNullOrWhiteSpace(pm.Source) ? "—" : pm.Source;
        Elevated = loc.T(PresentMonCaptureService.IsElevated() ? "Common.Admin" : "Common.NotAdmin");
        AppVersion = "1.0.0";
        DataDir = _settingsStore.DataDirectory;
        LhmError = _state.HardwareCollector.LastError ?? "";
        OnPropertyChanged(nameof(HasLhmError));

        var availability = _state.HardwareCollector.GetSensorAvailability();
        Sensors = new ObservableCollection<SensorItem>(availability.Select(a => new SensorItem
        {
            Name = loc.T("Sys.Sensor." + a.Group),
            Available = a.Available,
            StatusText = loc.T(a.Available ? "Sys.SensorAvailable" : "Sys.SensorUnavailable"),
            Detail = a.Detail,
        }));
    }

    private void CopyInfo()
    {
        try
        {
            string text = string.Join(Environment.NewLine, new[]
            {
                $"FRAME TRACE 1.0.0",
                $"CPU: {CpuName} ({Cores})",
                $"GPU: {GpuName} ({GpuMem})",
                $"RAM: {Ram} — {RamConfig}",
                $"Storage: {Storage.Replace("\n", "; ")}",
                $"Windows: {Windows}",
                $"Power: {Power}",
                $"Display: {Display}",
                $"Motherboard: {Motherboard}",
                $"PresentMon: {PresentMonStatus} {PresentMonVersion} ({PresentMonSource})",
                $"Elevated: {Elevated}",
            });
            Clipboard.SetText(text);
            StatusText = Loc.Instance.T("Sys.Copied");
        }
        catch (Exception ex)
        {
            StatusText = Loc.Instance.T("Common.Error") + ": " + ex.Message;
        }
    }
}
