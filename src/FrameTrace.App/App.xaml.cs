using System.Windows;
using System.Windows.Threading;
using FrameTrace.AI;
using FrameTrace.App.Services;
using FrameTrace.App.Localization;
using FrameTrace.App.ViewModels;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Hardware;
using FrameTrace.Network;
using FrameTrace.Persistence;
using FrameTrace.PresentMon;
using FrameTrace.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FrameTrace.App;

public partial class App : Application
{
    private IHost? _host;
    private RotatingFileLoggerProvider? _fileLogger;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            try { _fileLogger?.CreateLogger("Unhandled").LogError(args.ExceptionObject as Exception, "Unhandled exception"); } catch { /* ignore */ }
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            try { _fileLogger?.CreateLogger("Task").LogWarning(args.Exception, "Unobserved task exception"); } catch { /* ignore */ }
            args.SetObserved();
        };

        try
        {
            _fileLogger = new RotatingFileLoggerProvider();
            _host = Host.CreateDefaultBuilder()
                .ConfigureLogging(logging =>
                {
                    logging.ClearProviders();
                    logging.AddProvider(_fileLogger);
                    logging.SetMinimumLevel(LogLevel.Information);
                })
                .ConfigureServices(services =>
                {
                    services.AddSingleton<JsonSettingsStore>();
                    services.AddSingleton<DpapiSecretStore>();
                    services.AddSingleton<SqliteSessionRepository>();
                    services.AddSingleton<LibreHardwareMonitorCollector>();
                    services.AddSingleton<IHardwareTelemetryCollector>(sp => sp.GetRequiredService<LibreHardwareMonitorCollector>());
                    services.AddSingleton<WindowsSystemTelemetryCollector>();
                    services.AddSingleton<ISystemTelemetryCollector>(sp => new CompositeTelemetryCollector(
                        sp.GetRequiredService<WindowsSystemTelemetryCollector>(),
                        sp.GetRequiredService<LibreHardwareMonitorCollector>()));
                    services.AddSingleton<PresentMonCaptureService>();
                    services.AddSingleton<NetworkDiagnosticsService>();
                    services.AddSingleton<AppState>();
                    services.AddSingleton<Func<AppSettings>>(sp => () => sp.GetRequiredService<AppState>().Settings);
                    services.AddSingleton<LiveMonitorService>();
                    services.AddSingleton<CaptureService>();
                    services.AddSingleton<AiOrchestrator>(sp =>
                    {
                        var state = sp.GetRequiredService<AppState>();
                        var secrets = sp.GetRequiredService<DpapiSecretStore>();
                        return new AiOrchestrator(() => state.Settings, () => secrets.GetSecret());
                    });

                    services.AddSingleton<DashboardViewModel>();
                    services.AddSingleton<LiveMonitorViewModel>();
                    services.AddSingleton<GameAnalyzerViewModel>();
                    services.AddSingleton<AiDiagnosisViewModel>();
                    services.AddSingleton<HistoryViewModel>();
                    services.AddSingleton<SystemInfoViewModel>();
                    services.AddSingleton<SettingsViewModel>();
                    services.AddSingleton<MainViewModel>();
                    services.AddSingleton<MainWindow>();
                })
                .Build();

            await _host.StartAsync().ConfigureAwait(true);

            var log = _fileLogger.CreateLogger("Startup");
            log.LogInformation("Startup: host started");
            string[] args = e.Args ?? Array.Empty<string>();
            string? selfTestDir = GetArg(args, "--selftest");

            var repository = _host.Services.GetRequiredService<SqliteSessionRepository>();
            await repository.InitializeAsync().ConfigureAwait(true);
            log.LogInformation("Startup: repository initialized");

            var state = _host.Services.GetRequiredService<AppState>();
            state.Load(msg => log.LogInformation("Startup: " + msg));
            log.LogInformation("Startup: state loaded");

            try
            {
                var latest = (await repository.ListSessionsAsync(null, "date_desc").ConfigureAwait(true)).FirstOrDefault();
                if (latest != null) state.SelectSession(latest);
            }
            catch (Exception ex) { log.LogWarning(ex, "Could not load the latest session"); }

            if (selfTestDir != null)
            {
                int code = await SelfTestRunner.RunAsync(selfTestDir, _host.Services).ConfigureAwait(true);
                Shutdown(code);
                return;
            }

            string? langArg = GetArg(args, "--lang");
            if (langArg != null)
            {
                var lang = langArg.Equals("en", StringComparison.OrdinalIgnoreCase) ? Language.English : Language.Persian;
                Loc.Instance.SetLanguage(lang);
            }

            var live = _host.Services.GetRequiredService<LiveMonitorService>();
            live.Start();

            log.LogInformation("Startup: creating window");
            var window = _host.Services.GetRequiredService<MainWindow>();
            var mainVm = _host.Services.GetRequiredService<MainViewModel>();
            window.DataContext = mainVm;
            MainWindow = window;
            window.Show();
            log.LogInformation("Startup: window shown");

            string? sectionArg = GetArg(args, "--section");
            if (sectionArg != null && Enum.TryParse<Section>(sectionArg, true, out var section))
            {
                Dispatcher.BeginInvoke(new Action(() => mainVm.Navigate(section)), DispatcherPriority.ApplicationIdle);
            }
            string? demoArg = GetArg(args, "--demo");
            if (demoArg != null)
            {
                Dispatcher.BeginInvoke(new Action(async () =>
                {
                    mainVm.Navigate(Section.GameAnalyzer);
                    await Task.Delay(600);
                    var ga = _host.Services.GetRequiredService<GameAnalyzerViewModel>();
                    if (Enum.TryParse<SyntheticScenario>(demoArg, true, out var scenario))
                    {
                        var item = ga.Scenarios.FirstOrDefault(x => x.Value == scenario);
                        if (item != null) ga.SelectedScenario = item;
                    }
                    if (ga.RunDemoCommand.CanExecute(null)) ga.RunDemoCommand.Execute(null);
                }), DispatcherPriority.ApplicationIdle);
            }
        }
        catch (Exception ex)
        {
            try { _fileLogger?.CreateLogger("Startup").LogCritical(ex, "Startup failed: " + ex); } catch { /* ignore */ }
            MessageBox.Show("FRAME TRACE failed to start:\n" + ex.Message, "FRAME TRACE", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static string? GetArg(string[] args, string name)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                return i + 1 < args.Length ? args[i + 1] : "";
        }
        return null;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try { _fileLogger?.CreateLogger("Dispatcher").LogError(e.Exception, "Unhandled UI exception"); } catch { /* ignore */ }
        MessageBox.Show("An unexpected error occurred:\n" + e.Exception.Message, "FRAME TRACE", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_host != null)
            {
                var live = _host.Services.GetService<LiveMonitorService>();
                live?.Dispose();
                var hw = _host.Services.GetService<LibreHardwareMonitorCollector>();
                hw?.Dispose();
                _host.StopAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
                _host.Dispose();
            }
        }
        catch { /* ignore */ }
        base.OnExit(e);
    }
}
