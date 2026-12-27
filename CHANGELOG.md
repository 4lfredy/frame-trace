# Changelog

All notable changes to FRAME TRACE are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.0] — 2026-12-28

First public release.

### Added

- **WPF desktop application** (.NET 10, MVVM, dependency injection) with seven sections: Dashboard, Live Monitor, Game Analyzer, AI Diagnosis, Performance History, System Information, Settings.
- **Persian (RTL) interface by default** and a complete English (LTR) interface with one-click switching.
- **Frame-time capture** through a bundled PresentMon 2.6.1 console binary, with CSV parsing for PresentMon v1 (`MsBetweenPresents`) and v2 (`FrameTime` / `CPUStartTime`) headers, access-denied detection and clear guidance when not elevated.
- **Synthetic demo mode** with five scenarios (Healthy, CpuBoundStutter, GpuBoundSmooth, ThermalThrottling, MemoryPressure), always labelled as synthetic data.
- **Frame-time analysis**: average FPS over measured elapsed time, R-7 percentiles (P50/P95/P99), 1% low FPS, slow frames, pacing consistency, dropped frames, per-second series and a 24-bucket histogram.
- **Stutter Detection Engine**: rolling median + MAD baseline, three independent spike tests, grouping of consecutive spikes, and classification into isolated spike, repeated spikes, long freeze, pacing instability and sustained performance degradation, with telemetry context attached to each event.
- **Telemetry**: OS-level CPU, per-core load, frequency, memory, process counters, network interface rates and optional disk counters via Win32; hardware sensors (temperatures, clocks, power, fan, VRAM) via LibreHardwareMonitor 0.9.6. Missing sensors remain unavailable, never zero.
- **Hardware inventory**: CPU, GPU, RAM configuration (SMBIOS Type 17), storage devices, Windows version, power profile, display mode and motherboard.
- **Network diagnostics**: ICMP RTT, jitter and packet loss with optional TCP connect time.
- **Deterministic diagnostic engine** with 13 evidence-based rules, confidence categories (ConfirmedObservation, HighConfidence, ModerateHypothesis, LowConfidence, InsufficientEvidence), supporting and contradicting evidence, missing measurements, recommended action, next test, verification method, recommendations and limitations.
- **Baseline comparison** with verdicts (improved, regressed, no change, not comparable) and warnings for differing test conditions.
- **History** in SQLite: search, sort, notes, delete, AI message history.
- **Reports**: self-contained HTML (Persian RTL / English LTR, inline SVG charts), JSON and CSV; no personal paths or user names.
- **Optional AI layer**: off by default, requires enabling, explicit consent and an API key stored with Windows DPAPI; OpenAI-compatible endpoint; local deterministic explanation as fallback in every case; prompts contain no paths or user names.
- **Settings** with sanitized/clamped values, PresentMon path override, network endpoint, thresholds and AI configuration.
- **Rotating file logs** (2 MB × 5) in `%LOCALAPPDATA%\FrameTrace\logs`.
- **Tests**: 125 xUnit tests across four projects and a 73-check in-app self-test (`--selftest`).
- **Packaging**: self-contained single-file win-x64 publish, Inno Setup installer (English + Persian) with per-user install, portable ZIP, GitHub Actions workflow.
