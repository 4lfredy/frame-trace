# Security Policy

## Reporting a vulnerability

Please report security issues privately through GitHub's [Security Advisories](https://github.com/4lfredy/frame-trace/security/advisories/new) for this repository. Do not open a public issue for a vulnerability. You can expect an initial response within a few days.

## Security model

FRAME TRACE is a local diagnostic tool. It runs on the user's own machine, stores its data locally and does not operate any server.

### What the app does

- Reads performance counters, hardware sensors (LibreHardwareMonitor), SMBIOS/registry inventory, display mode and network interface statistics.
- Runs the bundled PresentMon console binary to capture frame times for a process the user selects. PresentMon requires an elevated process; FRAME TRACE explains this when it is not elevated and offers demo mode instead.
- Optionally runs ICMP echo (and TCP connect) to a host the user configures, to measure latency, jitter and loss.
- Stores sessions in a local SQLite database and settings in a local JSON file under `%LOCALAPPDATA%\FrameTrace`.
- Optionally sends a structured diagnostic summary to an OpenAI-compatible endpoint that the user configures, only after the user enables the AI layer, gives explicit consent and provides an API key.

### What the app never does

- No telemetry, analytics, crash reporting or accounts.
- No modification of the registry, services, drivers, BIOS/UEFI settings, power plans or network configuration.
- No killing or suspending processes.
- No background network traffic other than the optional AI request and the user-initiated network test.
- No logging of API keys, tokens or secrets.

## Secrets

- The AI API key is stored with Windows DPAPI (`ProtectedData.Protect`, `DataProtectionScope.CurrentUser`) in `%LOCALAPPDATA%\FrameTrace\secret.dat`. It can only be decrypted by the same Windows user on the same machine.
- The key is never written to `settings.json`, logs, reports, the SQLite database or the AI prompt.
- The key is sent only in the `Authorization: Bearer` header to the endpoint the user configured.
- Clearing the key in Settings deletes `secret.dat`.

## Reports and privacy

Exported HTML, JSON and CSV reports exclude:

- the raw CSV path and any file paths,
- the Windows user name and profile directory,
- API keys and AI provider configuration.

The AI prompt contains only the structured diagnostic summary (session metadata, statistics, telemetry summary, findings, limitations) — no paths, no user names, no raw frame data.

## Input handling

- PresentMon is executed with an argument list (no shell), with a fixed set of flags and a user-selected process id/name.
- The network endpoint is normalized and validated before use.
- HTML reports encode all dynamic text with `WebUtility.HtmlEncode`.
- SQLite access uses parameterized commands.
- Settings are clamped to safe ranges on load and save.

## Dependencies

Third-party components and licenses are listed in [NOTICE](NOTICE). The bundled PresentMon binary is the official Intel release (MIT). LibreHardwareMonitor is used as a NuGet package (MPL-2.0).
