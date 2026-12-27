# FRAME TRACE

**Intelligent PC performance diagnostics and gaming stability analysis for Windows.**

FRAME TRACE measures what actually happens on your machine — frame times, stutter events, CPU/GPU load, clocks, temperatures, memory, storage and network — and turns the measurements into an evidence-based diagnosis instead of a guess. It is a native Windows desktop app (WPF, .NET 10) with a Persian (RTL) interface by default and a full English interface, a deterministic diagnostic engine, optional AI explanations that require explicit consent, baseline comparisons, history and shareable reports.

> نسخهٔ فارسی: [README.fa.md](README.fa.md)

![Dashboard — Persian (RTL)](docs/screenshots/dashboard-fa.png)

## Highlights

- **Real frame-time capture** with a bundled [PresentMon](https://github.com/GameTechDev/PresentMon) 2.6.1 console binary. No external downloads, no manual setup.
- **Deterministic diagnostic engine** — every finding carries a confidence category, supporting and contradicting evidence, missing measurements, a next test and a verification method. It never claims a cause the data does not support.
- **Stutter Detection Engine** — robust rolling baseline (median + MAD), three independent spike tests, grouping of consecutive spikes, and classification into isolated spike, repeated spikes, long freeze, pacing instability and sustained degradation.
- **Hardware telemetry** — CPU/GPU load, clocks, temperatures, package power, fan, VRAM and RAM via [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6 plus native Win32 counters. Sensors that are unavailable are shown as unavailable — never as zero.
- **Network diagnostics** — ICMP round-trip time, jitter and packet loss (plus optional TCP connect time) to any host.
- **Baseline comparison** — compare two sessions with explicit warnings when test conditions differ (different game, mode, resolution, refresh rate, duration).
- **History** — SQLite storage with search, sort, notes, delete and AI conversation history.
- **Reports** — self-contained HTML (Persian RTL / English LTR, inline SVG charts), JSON and CSV. Reports never contain personal paths or user names.
- **Optional AI layer** — off by default. Requires enabling, explicit consent and your own API key (stored with Windows DPAPI, per user). Any OpenAI-compatible endpoint works. Without it, a local deterministic explanation is always available.
- **Synthetic demo mode** — five clearly-labelled synthetic scenarios let you explore every screen without a game or administrator rights.
- **Bilingual UI** — Persian (RTL) default, English (LTR) with one click.

## Screenshots

| | |
|---|---|
| ![Dashboard (English)](docs/screenshots/dashboard-en.png) | ![Live Monitor](docs/screenshots/live-monitor-fa.png) |
| Dashboard — English (LTR) | Live Monitor — live telemetry and charts |
| ![Game Analyzer](docs/screenshots/game-analyzer-fa.png) | ![AI Diagnosis](docs/screenshots/ai-diagnosis-fa.png) |
| Game Analyzer — capture and results | AI Diagnosis — findings, evidence and next tests |
| ![Performance History](docs/screenshots/history-fa.png) | ![System Information](docs/screenshots/system-info-fa.png) |
| Performance History — baseline comparison | System Information — hardware, PresentMon, sensors |
| ![Settings](docs/screenshots/settings-fa.png) | ![HTML report](docs/screenshots/report-fa.png) |
| Settings — thresholds, network, AI | Exported HTML report (Persian RTL) |

## Install

### Installer (recommended)

Download `FrameTrace-Setup-1.0.0.exe` from the [latest release](https://github.com/4lfredy/frame-trace/releases/latest) and run it. The installer is per-user by default (no administrator rights needed to install) and includes the bundled PresentMon binary. Windows 10 1809+ / Windows 11, x64.

### Portable

The release also ships `FrameTrace-1.0.0-portable-win-x64.zip`. Extract it anywhere and run `FrameTrace.exe`. Keep the `tools\PresentMon\PresentMon.exe` file next to the executable.

## Using FRAME TRACE

1. **Dashboard** — live CPU/GPU/RAM cards, live graphs, the last session and the current performance status.
2. **Live Monitor** — start/stop hardware sampling and watch CPU, GPU, memory and temperature charts.
3. **Game Analyzer** — pick a running process, choose a duration and start the capture. PresentMon requires administrator rights to query processes; if FRAME TRACE is not elevated it explains this and offers **demo mode** instead. Demo mode generates a synthetic capture (always labelled «دادهٔ مصنوعی» / “Synthetic data” in the UI, reports and JSON).
4. **AI Diagnosis** — the findings for the selected session: status, confidence badges, evidence, missing measurements, recommended action, next test and verification. The local explanation is always available; the optional AI explanation is only sent after you enable it, give consent and configure a key.
5. **Performance History** — search and sort sessions, edit notes, compare a baseline with a candidate session, export HTML/JSON/CSV, delete sessions.
6. **System Information** — CPU, GPU, RAM configuration, storage, Windows version, power profile, display, motherboard, PresentMon status and sensor availability.
7. **Settings** — language, sampling interval, default capture duration, stutter thresholds, PresentMon path, network endpoint, AI configuration.

### Command line

```
FrameTrace.exe [--lang fa|en] [--section Dashboard|LiveMonitor|GameAnalyzer|AiDiagnosis|History|SystemInfo|Settings]
               [--demo Healthy|CpuBoundStutter|GpuBoundSmooth|ThermalThrottling|MemoryPressure]
               [--selftest <output-directory>]
```

`--selftest` runs the built-in end-to-end self-test (73 checks: synthetic scenarios, diagnostics, reports, SQLite, baseline comparison, AI fallback, PresentMon discovery and CSV parsing, telemetry, hardware inventory, network) and writes `selftest.json` plus sample reports to the given directory. It uses its own temporary database and never touches your sessions.

## How the diagnosis works

```
PresentMon CSV ──► FrameTimeAnalyzer ──► FrameTimeStats (avg FPS, 1% low, P50/P95/P99, pacing)
                        │
Telemetry (1 Hz) ──► StutterDetector ──► StutterEvents (kind, peak, baseline, telemetry context)
                        │
                        ▼
                 DiagnosticEngine ──► DiagnosticReport
                        │                 ├─ findings (category, severity, confidence, evidence, missing, next test, verification)
                        │                 ├─ recommendations (why, check, confirmation)
                        │                 └─ limitations (what this capture cannot prove)
                        ▼
        SQLite history · HTML/JSON/CSV reports · optional AI explanation
```

Metric definitions:

- **Average FPS** = `(N − 1) / (t_last − t_first)` — frames over measured elapsed time, never an average of instantaneous FPS.
- **Percentiles** (P50/P95/P99) use linear interpolation between order statistics (R-7 / Excel `PERCENTILE.INC`).
- **1% low FPS** = `1000 / mean(slowest max(1, floor(0.01 × N)) frame times)`.
- **Slow frame** = frame time above `max(SlowFrameThresholdMs, SlowFrameRatio × median)`.
- **Pacing consistency** = `100 × (1 − (P99 − P50) / P99)`, clamped to `[0, 100]`.
- **Stutter spike** = frame time above `median × ratio` **and** at least `MinSpikeMs` **and** robust z-score `(x − median) / (1.4826 × MAD) ≥ StutterRobustZ` against the rolling baseline.

Diagnostic rules (all deterministic, all evidence-based):

| Finding | Fires when | Confidence |
|---|---|---|
| `data.empty` / `data.short_capture` | no frames / fewer than 300 frames or 10 s | Insufficient evidence |
| `frame.stutter` | stutter events detected | Confirmed observation |
| `frame.pacing` | pacing consistency below threshold | Confirmed observation |
| `cpu.limitation` | high CPU load (avg ≥ 80% or a core ≥ 95%) with GPU below 80% | High confidence or moderate hypothesis |
| `cpu.thermal` | stutter events coincide with a CPU clock drop ≥ 8% and CPU temperature ≥ 85 °C | Moderate hypothesis |
| `gpu.thermal` | stutter events coincide with a GPU clock drop ≥ 8% and GPU temperature ≥ 80 °C | Moderate hypothesis |
| `gpu.bound` | GPU ≥ 90% with no stutter | Info |
| `memory.pressure` | RAM usage ≥ 90% or commit ≥ 95% with stutter | Moderate hypothesis |
| `storage.contention` | disk active ≥ 90% during stutter events | Moderate hypothesis |
| `thermal.high_temperature` | high temperature without a clock drop | Observation |
| `process.cpu` | the captured process itself is CPU-heavy | Observation |
| `network.instability` | loss ≥ 2%, jitter ≥ 30 ms or RTT ≥ 150 ms | Confirmed observation |
| `frame.no_anomaly` | no problem found | Confirmed observation |

Confidence categories: `ConfirmedObservation`, `HighConfidence`, `ModerateHypothesis`, `LowConfidence`, `InsufficientEvidence`. Every finding lists what would contradict it and what is missing from the measurements.

## Privacy and security

- **No telemetry, no analytics, no accounts.** FRAME TRACE never sends data anywhere unless you explicitly enable the AI layer, give consent and configure a key — and then only the structured diagnostic summary is sent (no paths, no user names, no raw frames).
- **API key** is stored encrypted with Windows DPAPI (`CurrentUser` scope) in `%LOCALAPPDATA%\FrameTrace\secret.dat`; it is never written to settings, logs or reports.
- **Reports** exclude raw CSV paths, user names and personal directories.
- **The app itself does not require administrator rights** and never modifies the registry, services, drivers, BIOS settings or network configuration, and never kills processes.
- **Diagnostic-first:** FRAME TRACE only measures and explains; it does not “optimize” or change your system.

See [SECURITY.md](SECURITY.md) for details.

## Data locations

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\FrameTrace\settings.json` | settings (no secrets) |
| `%LOCALAPPDATA%\FrameTrace\frametrace.db` | SQLite: sessions, AI messages |
| `%LOCALAPPDATA%\FrameTrace\secret.dat` | DPAPI-encrypted AI key (only if configured) |
| `%LOCALAPPDATA%\FrameTrace\logs\` | rotating logs (2 MB × 5) |
| `%LOCALAPPDATA%\FrameTrace\captures\` | raw PresentMon CSV (only when “keep raw CSV” is enabled) |

## Build from source

Requirements: Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/download) (10.0.100 or newer), optionally [Inno Setup 7](https://jrsoftware.org/isinfo.php) for the installer.

```powershell
dotnet build FRAME-TRACE.slnx -c Release
dotnet test  FRAME-TRACE.slnx -c Release
dotnet run --project src/FrameTrace.App -c Release
```

Publish a self-contained single-file build and compile the installer:

```powershell
pwsh scripts/publish.ps1          # -> dist/FrameTrace.exe + tools/PresentMon/PresentMon.exe
ISCC.exe installer\FrameTrace.iss # -> installer/Output/FrameTrace-Setup-1.0.0.exe
```

Or run `pwsh scripts/build.ps1` which does both.

### Tests

- **125 xUnit tests** in four projects: `FrameTrace.Core.Tests` (frame statistics, stutter detection, baseline comparison, synthetic scenarios, localization), `FrameTrace.Diagnostics.Tests` (diagnostic rules, confidence, evidence, report export), `FrameTrace.Telemetry.Tests` (PresentMon CSV v1/v2 parsing, telemetry aggregation, network diagnostics, collectors), `FrameTrace.Integration.Tests` (SQLite repository, AI orchestrator and fallback, settings store, DPAPI secret store, PresentMon discovery).
- **73-check in-app self-test** (`FrameTrace.exe --selftest <dir>`) covering the full pipeline end to end.

## Project structure

```
FRAME-TRACE.slnx
src/
  FrameTrace.Domain/        models, enums, settings
  FrameTrace.Core/          frame analysis, stutter detection, diagnostic engine, recommendations, baseline, localization, synthetic generator
  FrameTrace.Telemetry/     Win32 system telemetry + composite collector
  FrameTrace.Hardware/      LibreHardwareMonitor collector, hardware inventory (registry, SMBIOS, storage IOCTL)
  FrameTrace.PresentMon/    PresentMon locator, CSV parser (v1/v2), capture service
  FrameTrace.Network/       ICMP/TCP network diagnostics
  FrameTrace.Persistence/   SQLite repository, JSON settings, DPAPI secret store, rotating logger
  FrameTrace.Reporting/     HTML/JSON/CSV exporters, SVG charts
  FrameTrace.AI/            OpenAI-compatible provider, prompt builder, orchestrator with local fallback
  FrameTrace.App/           WPF app (MVVM, DI), views, view models, controls, themes, fonts, bundled PresentMon
tests/                      xUnit test projects
docs/                       architecture, screenshots
installer/                  Inno Setup script (English + Persian)
scripts/                    build / test / publish helpers
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full design.

## Limitations (stated honestly)

- PresentMon capture requires an elevated process. Without elevation FRAME TRACE explains this and offers demo mode; it does not silently fail.
- Some hardware sensors (CPU temperature, package power, fan) are unavailable without administrator rights or on some platforms. They are shown as unavailable and listed in System Information; the diagnostic engine lists them as missing measurements.
- Network diagnostics use ICMP echo (and optional TCP connect). They measure the path to the endpoint you choose, not the game server's latency.
- The AI layer is optional and only rephrases the deterministic diagnosis; it is never the source of measurements or findings.
- Synthetic demo captures are clearly labelled everywhere and are never presented as real measurements.

## License

MIT — see [LICENSE](LICENSE). Third-party components and their licenses are listed in [NOTICE](NOTICE).
