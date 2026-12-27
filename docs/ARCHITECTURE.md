# FRAME TRACE — Architecture

FRAME TRACE is a native Windows desktop application built with WPF on .NET 10 (`net10.0-windows`). It follows MVVM with dependency injection (`Microsoft.Extensions.Hosting`), keeps all measurement and diagnostic logic in UI-free class libraries, and stores data locally in SQLite and JSON.

## Design principles

1. **Diagnostic-first.** The app measures, explains and reports. It never modifies the registry, services, drivers, BIOS settings or network configuration, and never kills processes.
2. **Never fabricate measurements.** Missing sensors stay `null` end to end (telemetry → summary → diagnosis → UI → reports) and are shown as unavailable. Synthetic data is always flagged as synthetic.
3. **Evidence over claims.** Every diagnostic finding carries a confidence category, supporting and contradicting evidence, missing measurements, a next test and a verification method.
4. **Local by default.** No network calls except the optional, consented AI explanation and the user-initiated network diagnostics test.
5. **Deterministic core.** The same input always produces the same findings, confidence levels and recommendations (covered by tests).

## Solution layout

| Project | Target | Responsibility |
|---|---|---|
| `FrameTrace.Domain` | `net10.0` | Records and enums: `FrameSample`, `FrameTimeStats`, `StutterEvent`, `TelemetrySample`, `TelemetrySummary`, `DiagnosticReport`, `DiagnosticFinding`, `EvidenceItem`, `Recommendation`, `CaptureSession`, `BaselineComparison`, `HardwareInfo`, `NetworkDiagnosticsResult`, `AppSettings`. |
| `FrameTrace.Core` | `net10.0` | `FrameTimeAnalyzer`, `StutterDetector`, `TelemetryAggregator`, `DiagnosticEngine`, `RecommendationCatalog`, `BaselineComparer`, `Localizer`, `LocalExplanationProvider`, `SyntheticCaptureGenerator`, `SessionBuilder`, `TextKeys`, `Fmt`. |
| `FrameTrace.Telemetry` | `net10.0-windows` | `WindowsSystemTelemetryCollector` (Win32: `GetSystemTimes`, `NtQuerySystemInformation`, `CallNtPowerInformation`, `GlobalMemoryStatusEx`, process CPU/working set, network interface statistics, optional disk performance counters) and `CompositeTelemetryCollector` that merges OS telemetry with hardware sensors. |
| `FrameTrace.Hardware` | `net10.0` | `LibreHardwareMonitorCollector` (LHM 0.9.6: CPU/GPU temperatures, clocks, power, fan, VRAM, RAM; sensor availability list) and `HardwareInventoryProvider` (registry CPU/GPU/BIOS, SMBIOS Type 17 memory configuration, storage model via `IOCTL_STORAGE_QUERY_PROPERTY`, Windows version, power profile GUID, display mode). |
| `FrameTrace.PresentMon` | `net10.0` | `PresentMonLocator` (configured path → bundled `tools/PresentMon/PresentMon.exe` → PATH; version from `--help`), `PresentMonCsvParser` (v1 `MsBetweenPresents` and v2 `FrameTime`/`CPUStartTime` headers), `PresentMonCaptureService` (runs PresentMon with `--process_id/--process_name --output_file --timed --terminate_after_timed --terminate_on_proc_exit --no_console_stats --v1_metrics --session_name FrameTrace --stop_existing_session`, detects access-denied). |
| `FrameTrace.Network` | `net10.0` | `NetworkDiagnosticsService`: ICMP echo RTT/jitter/loss with optional TCP connect time; host normalization. |
| `FrameTrace.Persistence` | `net10.0` | `SqliteSessionRepository` (Microsoft.Data.Sqlite; `sessions` + `ai_messages` tables; JSON payload plus indexed summary columns; search, sort, notes, delete, delete-all), `JsonSettingsStore` (atomic write, sanitize/clamp), `DpapiSecretStore` (DPAPI `CurrentUser`, `secret.dat`), `RotatingFileLoggerProvider` (2 MB × 5 files in `%LOCALAPPDATA%\FrameTrace\logs`). |
| `FrameTrace.Reporting` | `net10.0` | `ReportExporter` (HTML fa/en with inline CSS and SVG charts, JSON without raw CSV path, CSV per-second series) and `SvgChart` (line/area/bar charts with markers and thresholds, `direction="ltr"` for RTL pages). |
| `FrameTrace.AI` | `net10.0` | `IAiProvider`, `OpenAiCompatibleProvider` (`/chat/completions`, bearer key from a provider delegate, never logged), `AiPromptBuilder` (strict system prompt + structured JSON summary, no paths), `AiOrchestrator` (local fallback when disabled / no consent / no key / error). |
| `FrameTrace.App` | `net10.0-windows` | WPF application: DI host, `MainWindow`, 7 views and view models, `ChartControl`, styles, Vazirmatn fonts, `Loc` (~230 UI strings fa/en), `AppState`, `LiveMonitorService`, `CaptureService`, `SelfTestRunner`. |

## Capture pipeline

```
PresentMon.exe ──► CSV ──► PresentMonCsvParser ──► List<FrameSample>
                                                       │
WindowsSystemTelemetryCollector + LibreHardwareMonitor ─┴─► List<TelemetrySample> (1 Hz)
                                                       │
                                                       ▼
                                                SessionBuilder.Build
   ├─ StutterDetector.Detect(frames, options, telemetry, captureStart)
   ├─ FrameTimeAnalyzer.Analyze(frames, options, stutterCount)
   ├─ TelemetryAggregator.Summarize(telemetry)
   ├─ DiagnosticEngine.Diagnose(DiagnosticInput)
   ├─ FrameTimeAnalyzer.BuildSeries(frames)  (1-second buckets)
   └─ SessionBuilder.BuildHistogram(frames)  (24 buckets)
                                                       │
                                                       ▼
                                              CaptureSession (immutable record)
                                                       │
                       ┌───────────────────────────────┼───────────────────────────────┐
                       ▼                               ▼                               ▼
             SqliteSessionRepository            ReportExporter                 AiOrchestrator
```

`CaptureService` orchestrates the real capture: it locates PresentMon, starts the capture process, samples telemetry on the configured interval while PresentMon runs, parses the CSV on completion, builds the session, saves it and raises `AppState.NotifySessionSaved`. If PresentMon is missing or access is denied, it reports the reason and the UI offers demo mode. Demo mode calls `SyntheticCaptureGenerator.Generate(scenario, duration, seed)` and builds a session with `IsSynthetic = true`, `Mode = CaptureMode.Synthetic`.

## Metric definitions

- **Average FPS** = `(N − 1) / (t_last − t_first)`.
- **Percentiles** P50/P95/P99: linear interpolation between order statistics (R-7).
- **1% low FPS** = `1000 / mean(slowest max(1, floor(0.01 × N)) frame times)`.
- **Slow frame**: `frameTime > max(SlowFrameThresholdMs, SlowFrameRatio × median)`.
- **Pacing consistency** = `100 × (1 − (P99 − P50) / P99)` clamped to `[0, 100]`.
- **Stutter spike**: `frameTime > median × StutterThresholdRatio` AND `frameTime ≥ MinSpikeMs` AND robust z `(x − median) / (1.4826 × MAD) ≥ StutterRobustZ`, where median/MAD come from the previous `RollingWindowFrames` frames (minimum 10).
- **Stutter event kinds**: `IsolatedSpike`, `RepeatedSpikes` (≥ `RepeatedSpikeCount` consecutive spikes), `LongFreeze` (sum of spike frame times ≥ `LongFreezeMs`), `PacingInstability` (sliding 5 s window with spike fraction > `PacingInstabilitySpikeFraction`), `PerformanceDegradation` (rolling 5 s median > initial median × `DegradationRatio`).
- **Telemetry context**: each event is annotated with the nearest telemetry sample (within 3 s) — CPU/GPU load, temperatures, RAM usage, clocks.

## Diagnostic engine

`DiagnosticEngine.Diagnose(DiagnosticInput)` evaluates rules in a fixed order and produces a `DiagnosticReport`:

- **Findings** (`DiagnosticFinding`): `Id`, `Category` (`FramePacing`, `Cpu`, `Gpu`, `Memory`, `Storage`, `Thermal`, `Network`, `DataQuality`), `Severity` (`Info`…`Critical`), `Confidence` (`ConfirmedObservation`, `HighConfidence`, `ModerateHypothesis`, `LowConfidence`, `InsufficientEvidence`), localized keys + args, `SupportingEvidence`, `ContradictingEvidence`, `MissingMeasurements`, `RecommendedActionKey`, `NextTestKey`, `VerificationKey`, optional time range.
- **Recommendations** (`Recommendation`): `TitleKey`, `WhyKey`, `CheckKey`, `ConfirmationKey`, `EvidenceKeys`, `Priority`. Deduplicated by `Id` and ordered by priority.
- **Limitations**: what the capture cannot prove (synthetic data, no elevation, no network test, ICMP only, short capture, PresentMon measurement scope).
- **Status**: `InsufficientData` (< 100 frames or < 3 s), `PerformanceInstability` (any finding ≥ High), `PotentialIssue` (any finding ≥ Low), otherwise `Normal`.
- **Summary**: localized template key + args.

Rules never fire without the measurements they require; when telemetry is absent the CPU/thermal/memory/storage rules are skipped and the missing measurements are listed.

## Baseline comparison

`BaselineComparer.Compare(baseline, candidate)` computes deltas (candidate − baseline) for average FPS %, 1% low %, P95/P99 ms, stutter count, CPU/GPU/RAM averages and max temperatures. It emits warnings when the process, mode (real vs synthetic), resolution, refresh rate or duration differ, and returns `VerdictKey` ∈ `verdict.improved`, `verdict.regressed`, `verdict.no_change`, `verdict.not_comparable`. Sessions with a different process or mode are not comparable.

## Persistence

- **SQLite** (`frametrace.db`, WAL): `sessions` (id, name, game_name, process_name, process_id, started_at, ended_at, duration_seconds, mode, is_synthetic, notes, avg_fps, one_percent_low, stutter_count, status, payload JSON) and `ai_messages` (id, session_id, role, content, created_at, provider, model). Saves are upserts inside a transaction. The payload is the full `CaptureSession` serialized with camelCase and string enums.
- **Settings** (`settings.json`): written atomically (temp file + move) and sanitized/clamped on load and save. Corrupt files fall back to defaults.
- **Secrets** (`secret.dat`): DPAPI `ProtectedData.Protect` with `CurrentUser` scope; never stored in settings, logs or reports.
- **Logs**: rotating file logger, 2 MB per file, 5 files, in `%LOCALAPPDATA%\FrameTrace\logs`.

## Reporting

- **HTML**: self-contained document with inline CSS, `lang`/`dir` per language, hero with status, synthetic notice when applicable, meta cards, key statistics, SVG charts (frame time with stutter markers, CPU/GPU load, temperatures, RAM, frame-time distribution), stutter timeline table, findings with confidence/severity badges and evidence lists, recommendations, hardware, network, limitations. No personal paths, user names or raw CSV paths.
- **JSON**: camelCase serialization of the session without `rawCsvPath`.
- **CSV**: `time_seconds,avg_fps,avg_frame_time_ms,max_frame_time_ms,cpu_percent,gpu_percent,cpu_temp_c,gpu_temp_c,ram_used_percent,disk_active_percent` — one row per second, invariant decimal separator.

## AI layer (optional)

- Disabled by default (`AiEnabled = false`). Requires `AiEnabled`, `AiConsentGiven` and a key.
- `AiOrchestrator.ExplainAsync` returns `LocalExplanationProvider.Explain(session, language)` with a reason key (`ai.reason.disabled`, `ai.reason.no_consent`, `ai.reason.no_key`, `ai.reason.error`) whenever the remote path is not allowed or fails.
- `AiPromptBuilder.UserPrompt` sends a structured JSON summary: session metadata (name, game, process name, duration, mode, synthetic flag), frame statistics, telemetry summary, findings (id, category, severity, confidence, evidence keys), limitations. It never includes file paths, user names or raw frames.
- `OpenAiCompatibleProvider` posts to `{AiBaseUrl}/chat/completions` with `model`, `temperature = 0.2`, `max_tokens = 1400`, system + user messages; the key is read from a delegate and only placed in the `Authorization` header.

## UI architecture

- `App.xaml.cs` builds the DI host, initializes the repository, loads settings, selects the latest session, starts `LiveMonitorService`, shows `MainWindow` and handles CLI arguments (`--selftest`, `--section`, `--lang`, `--demo`).
- `MainViewModel` owns navigation (`Section` enum), the FA/EN toggle, the status pill and the PresentMon/admin indicator.
- Each section has a view model deriving from a common base (`ObservableObject`, `OnUi` dispatch, localization refresh on language change) and a `UserControl` view.
- `ChartControl` is a lightweight custom-drawn chart (line/area/bar, markers, threshold line) used by Dashboard, Live Monitor and Game Analyzer.
- RTL: `Loc.FlowDirection` switches the whole window; technical values are wrapped with LRM marks by `LtrIsolateConverter` so numbers and units keep their order in Persian.
- Fonts: Vazirmatn (OFL) embedded as resources; icons use Segoe MDL2 Assets.

## Threading and error handling

- Telemetry sampling runs on a background timer; UI updates are marshalled through the dispatcher (`OnUi`).
- Capture runs asynchronously; PresentMon stdout/stderr are drained concurrently to avoid pipe deadlocks; cancellation stops the process tree.
- All external calls (PresentMon, LHM, registry, SMBIOS, network, SQLite, HTTP) are wrapped so a failure degrades to "unavailable" rather than crashing the app; errors are logged and surfaced in the UI where relevant.

## Testing

- **Unit tests** (`FrameTrace.Core.Tests`, `FrameTrace.Diagnostics.Tests`, `FrameTrace.Telemetry.Tests`): metric definitions, percentile interpolation, stutter detection kinds and telemetry context, baseline verdicts and warnings, synthetic scenario plausibility and determinism, localization completeness, diagnostic rules and confidence, report export (RTL/LTR, no personal paths, JSON/CSV shape), PresentMon CSV v1/v2 parsing, telemetry aggregation with nulls, network normalization and loopback ping, collector composition.
- **Integration tests** (`FrameTrace.Integration.Tests`): SQLite roundtrip/search/notes/delete/AI messages/persistence across instances, AI orchestrator fallback paths and a fake HTTP provider, prompt privacy, settings sanitize/clamp/reset, DPAPI secret roundtrip and non-plaintext storage, PresentMon discovery with the bundled binary.
- **In-app self-test** (`--selftest`): 73 end-to-end checks using an isolated temporary database.
