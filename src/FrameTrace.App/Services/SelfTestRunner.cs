using System.IO;
using System.Text.Json;
using FrameTrace.AI;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Hardware;
using FrameTrace.Network;
using FrameTrace.Persistence;
using FrameTrace.PresentMon;
using FrameTrace.Reporting;
using FrameTrace.Telemetry;
using Microsoft.Extensions.DependencyInjection;

namespace FrameTrace.App.Services;

/// <summary>
/// Headless end-to-end verification invoked with <c>--selftest &lt;outputDir&gt;</c>. It exercises the real
/// pipeline (synthetic captures, diagnostics, persistence, reports, AI fallback, telemetry, PresentMon
/// discovery, CSV parsing, network diagnostics) and writes a JSON result file.
/// </summary>
public static class SelfTestRunner
{
    public static async Task<int> RunAsync(string outputDir, IServiceProvider services)
    {
        Directory.CreateDirectory(outputDir);
        var results = new List<object>();
        int passed = 0, failed = 0;

        void Check(string name, bool ok, string detail = "")
        {
            if (ok) passed++; else failed++;
            results.Add(new { name, ok, detail });
        }

        try
        {
            var repository = new SqliteSessionRepository(Path.Combine(outputDir, "selftest-data"));
            await repository.InitializeAsync().ConfigureAwait(false);
            await repository.DeleteAllAsync().ConfigureAwait(false);

            // 1. Synthetic scenarios → analysis → diagnosis
            var sessions = new Dictionary<SyntheticScenario, CaptureSession>();
            foreach (var scenario in Enum.GetValues<SyntheticScenario>())
            {
                var syn = SyntheticCaptureGenerator.Generate(scenario, 60, seed: 1234 + (int)scenario, startedAt: DateTimeOffset.Now.AddMinutes(-(int)scenario - 1));
                var session = SessionBuilder.Build(new SessionBuildRequest
                {
                    Name = "SelfTest " + scenario,
                    GameName = syn.GameName,
                    ProcessName = syn.ProcessName,
                    ProcessId = 0,
                    StartedAt = syn.StartedAt,
                    EndedAt = syn.StartedAt.AddSeconds(60),
                    Mode = CaptureMode.Synthetic,
                    IsSynthetic = true,
                    Frames = syn.Frames,
                    Telemetry = syn.Telemetry,
                    Hardware = new HardwareInfo { CpuName = "Test CPU", GpuName = "Test GPU", RamTotalGb = 32, WindowsVersion = "Test OS", DisplayWidth = 1920, DisplayHeight = 1080, RefreshRateHz = 144 },
                    Options = new FrameAnalysisOptions(),
                    IsElevated = true,
                });
                sessions[scenario] = session;
                await repository.SaveSessionAsync(session).ConfigureAwait(false);

                Check($"scenario.{scenario}.frames", session.FrameStats.FrameCount > 1000, $"{session.FrameStats.FrameCount} frames");
                Check($"scenario.{scenario}.fps", session.FrameStats.AverageFps > 10, $"{session.FrameStats.AverageFps:0.##} fps");
                Check($"scenario.{scenario}.findings", session.Report.Findings.Count > 0, $"{session.Report.Findings.Count} findings");
                Check($"scenario.{scenario}.synthetic_flag", session.IsSynthetic && session.Report.Limitations.Contains(TextKeys.LimSynthetic), "synthetic flagged");
                Check($"scenario.{scenario}.no_personal_paths", !ReportExporter.ToHtml(session, Language.Persian).Contains("C:\\Users", StringComparison.OrdinalIgnoreCase), "html has no user paths");
            }

            Check("stutter.cpu_detected", sessions[SyntheticScenario.CpuBoundStutter].StutterEvents.Count > 0, $"{sessions[SyntheticScenario.CpuBoundStutter].StutterEvents.Count} events");
            Check("stutter.thermal_detected", sessions[SyntheticScenario.ThermalThrottling].StutterEvents.Count > 0, $"{sessions[SyntheticScenario.ThermalThrottling].StutterEvents.Count} events");
            Check("stutter.memory_detected", sessions[SyntheticScenario.MemoryPressure].StutterEvents.Count > 0, $"{sessions[SyntheticScenario.MemoryPressure].StutterEvents.Count} events");
            Check("stutter.healthy_none", sessions[SyntheticScenario.Healthy].StutterEvents.Count == 0, $"{sessions[SyntheticScenario.Healthy].StutterEvents.Count} events");
            Check("stutter.gpu_smooth_none", sessions[SyntheticScenario.GpuBoundSmooth].StutterEvents.Count == 0, $"{sessions[SyntheticScenario.GpuBoundSmooth].StutterEvents.Count} events");

            var cpuReport = sessions[SyntheticScenario.CpuBoundStutter].Report;
            Check("diag.cpu_finding", cpuReport.Findings.Any(f => f.Id == "cpu.limitation"), string.Join(",", cpuReport.Findings.Select(f => f.Id)));
            Check("diag.cpu_confidence", cpuReport.Findings.Any(f => f.Id == "cpu.limitation" && f.Confidence is ConfidenceLevel.HighConfidence or ConfidenceLevel.ModerateHypothesis), "confidence category set");
            Check("diag.cpu_evidence", cpuReport.Findings.Any(f => f.Id == "cpu.limitation" && f.SupportingEvidence.Count >= 2), "supporting evidence present");
            Check("diag.cpu_missing", cpuReport.Findings.Any(f => f.Id == "cpu.limitation" && f.MissingMeasurements.Count > 0), "missing measurements listed");
            Check("diag.cpu_status", cpuReport.Status == SystemStatus.PerformanceInstability, cpuReport.Status.ToString());

            var thermalReport = sessions[SyntheticScenario.ThermalThrottling].Report;
            Check("diag.thermal_finding", thermalReport.Findings.Any(f => f.Id == "cpu.thermal"), string.Join(",", thermalReport.Findings.Select(f => f.Id)));
            Check("diag.thermal_confidence", thermalReport.Findings.Any(f => f.Id == "cpu.thermal" && f.Confidence == ConfidenceLevel.ModerateHypothesis), "moderate hypothesis");

            var memReport = sessions[SyntheticScenario.MemoryPressure].Report;
            Check("diag.memory_finding", memReport.Findings.Any(f => f.Id == "memory.pressure"), string.Join(",", memReport.Findings.Select(f => f.Id)));

            var gpuReport = sessions[SyntheticScenario.GpuBoundSmooth].Report;
            Check("diag.gpu_bound", gpuReport.Findings.Any(f => f.Id == "gpu.bound" && f.Severity == Severity.Info), string.Join(",", gpuReport.Findings.Select(f => f.Id)));
            Check("diag.gpu_normal", gpuReport.Status == SystemStatus.Normal, gpuReport.Status.ToString());

            var healthyReport = sessions[SyntheticScenario.Healthy].Report;
            Check("diag.healthy_no_anomaly", healthyReport.Findings.Any(f => f.Id == "frame.no_anomaly") && healthyReport.Status == SystemStatus.Normal, healthyReport.Status.ToString());

            // 2. Reports
            var html = ReportExporter.ToHtml(sessions[SyntheticScenario.CpuBoundStutter], Language.Persian);
            var htmlEn = ReportExporter.ToHtml(sessions[SyntheticScenario.CpuBoundStutter], Language.English);
            var json = ReportExporter.ToJson(sessions[SyntheticScenario.CpuBoundStutter]);
            var csv = ReportExporter.ToCsv(sessions[SyntheticScenario.CpuBoundStutter]);
            File.WriteAllText(Path.Combine(outputDir, "report-fa.html"), html);
            File.WriteAllText(Path.Combine(outputDir, "report-en.html"), htmlEn);
            File.WriteAllText(Path.Combine(outputDir, "report.json"), json);
            File.WriteAllText(Path.Combine(outputDir, "report.csv"), csv);
            Check("report.html_fa", html.Contains("<svg", StringComparison.Ordinal) && html.Contains("dir=\"rtl\"", StringComparison.Ordinal) && html.Contains("FRAME TRACE", StringComparison.Ordinal), $"{html.Length} chars");
            Check("report.html_en", htmlEn.Contains("dir=\"ltr\"", StringComparison.Ordinal) && htmlEn.Contains("Stutter events detected", StringComparison.Ordinal), $"{htmlEn.Length} chars");
            Check("report.json", json.Contains("\"frameStats\"", StringComparison.Ordinal) && !json.Contains("rawCsvPath", StringComparison.OrdinalIgnoreCase), $"{json.Length} chars");
            Check("report.csv", csv.StartsWith("time_seconds,avg_fps", StringComparison.Ordinal) && csv.Split('\n').Length > 50, $"{csv.Split('\n').Length} lines");

            // 3. Persistence
            var list = await repository.ListSessionsAsync().ConfigureAwait(false);
            Check("db.list", list.Count == 5, $"{list.Count} sessions");
            var one = await repository.GetSessionAsync(sessions[SyntheticScenario.CpuBoundStutter].Id).ConfigureAwait(false);
            Check("db.roundtrip", one != null && one.FrameStats.FrameCount == sessions[SyntheticScenario.CpuBoundStutter].FrameStats.FrameCount && one.Report.Findings.Count == sessions[SyntheticScenario.CpuBoundStutter].Report.Findings.Count, "roundtrip ok");
            await repository.UpdateNotesAsync(sessions[SyntheticScenario.Healthy].Id, "note test").ConfigureAwait(false);
            var noted = await repository.GetSessionAsync(sessions[SyntheticScenario.Healthy].Id).ConfigureAwait(false);
            Check("db.notes", noted?.Notes == "note test", noted?.Notes ?? "");
            var searched = await repository.ListSessionsAsync("Thermal").ConfigureAwait(false);
            Check("db.search", searched.Count == 1, $"{searched.Count} results");
            await repository.SaveAiMessageAsync(new AiMessage { SessionId = sessions[SyntheticScenario.Healthy].Id, Role = AiRole.Assistant, Content = "hello", CreatedAt = DateTimeOffset.Now, Provider = "local", Model = "local" }).ConfigureAwait(false);
            var msgs = await repository.GetAiMessagesAsync(sessions[SyntheticScenario.Healthy].Id).ConfigureAwait(false);
            Check("db.ai_messages", msgs.Count == 1 && msgs[0].Content == "hello", $"{msgs.Count} messages");
            await repository.DeleteSessionAsync(sessions[SyntheticScenario.Healthy].Id).ConfigureAwait(false);
            var afterDelete = await repository.ListSessionsAsync().ConfigureAwait(false);
            Check("db.delete", afterDelete.Count == 4, $"{afterDelete.Count} sessions");

            // 4. Baseline comparison
            var cmpSame = BaselineComparer.Compare(sessions[SyntheticScenario.Healthy], sessions[SyntheticScenario.Healthy]);
            Check("baseline.same", cmpSame.IsComparable && cmpSame.VerdictKey == TextKeys.VerdictNoChange, cmpSame.VerdictKey);
            var cmpDiff = BaselineComparer.Compare(sessions[SyntheticScenario.Healthy], sessions[SyntheticScenario.GpuBoundSmooth]);
            Check("baseline.regressed", cmpDiff.VerdictKey == TextKeys.VerdictRegressed, cmpDiff.VerdictKey);
            var fakeBaseline = sessions[SyntheticScenario.Healthy] with { ProcessName = "other.exe" };
            var cmpIncomparable = BaselineComparer.Compare(fakeBaseline, sessions[SyntheticScenario.Healthy]);
            Check("baseline.incomparable", !cmpIncomparable.IsComparable && cmpIncomparable.Warnings.Contains(TextKeys.WarnDifferentGame), string.Join(",", cmpIncomparable.Warnings));

            // 5. AI layer (local fallback, no network)
            var orchestrator = services.GetRequiredService<AiOrchestrator>();
            var ai = await orchestrator.ExplainAsync(sessions[SyntheticScenario.CpuBoundStutter]).ConfigureAwait(false);
            Check("ai.local_fallback", !ai.IsRemote && ai.FallbackUsed && ai.Text.Length > 200, $"{ai.Provider} / {ai.FallbackReasonKey}");
            Check("ai.local_contains_finding", ai.Text.Contains(Localizer.T(TextKeys.FindingCpuTitle, Language.Persian), StringComparison.Ordinal), "contains finding title");
            var prompt = AiPromptBuilder.UserPrompt(sessions[SyntheticScenario.CpuBoundStutter], Language.English);
            Check("ai.prompt_no_paths", !prompt.Contains("C:\\\\", StringComparison.Ordinal) && prompt.Contains("findings", StringComparison.Ordinal), $"{prompt.Length} chars");

            // 6. PresentMon discovery + CSV parser
            var pm = PresentMonLocator.Locate();
            Check("presentmon.found", pm.Found, pm.Path);
            Check("presentmon.version", pm.Version.StartsWith("2.", StringComparison.Ordinal), pm.Version);
            string v1 = "Application,ProcessID,SwapChainAddress,Runtime,SyncInterval,PresentFlags,Dropped,TimeInSeconds,msInPresentAPI,msBetweenPresents,AllowsTearing,PresentMode,msUntilRenderComplete,msUntilDisplayed,msBetweenDisplayChange,msFlipDelay,msUntilRenderStart,msGPUActive,msSinceInput\n"
                      + "game.exe,1234,0x0,DXGI,1,0,0,0.000,0.1,8.333,0,0,0.2,8.5,8.4,0,0.1,4.2,0\n"
                      + "game.exe,1234,0x0,DXGI,1,0,1,0.008,0.2,33.333,0,0,0.3,33.5,33.4,0,0.2,20.1,0\n";
            var cols = PresentMonCsvParser.ParseHeader(v1.Split('\n')[0]);
            var f1 = PresentMonCsvParser.ParseRow(v1.Split('\n')[1], cols!);
            var f2 = PresentMonCsvParser.ParseRow(v1.Split('\n')[2], cols!);
            Check("csv.v1_parse", cols != null && f1 != null && f2 != null && Math.Abs(f1.FrameTimeMs - 8.333) < 0.001 && f2.Dropped && Math.Abs((f2.GpuBusyMs ?? 0) - 20.1) < 0.001, $"{f1?.FrameTimeMs} / {f2?.FrameTimeMs}");
            string v2 = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,CPUStartTime,FrameTime,CPUBusy,CPUWait,GPULatency,GPUTime,GPUBusy,GPUWait,DisplayLatency,DisplayedTime,AnimationError,AnimationTime,MsFlipDelay\n"
                      + "game.exe,1234,0x0,DXGI,1,0,0,0,1000.0,16.667,1.2,0.3,5.0,15.1,15.8,0.2,1.0,16.7,0,0,0\n";
            var cols2 = PresentMonCsvParser.ParseHeader(v2.Split('\n')[0]);
            var f3 = PresentMonCsvParser.ParseRow(v2.Split('\n')[1], cols2!);
            Check("csv.v2_parse", cols2 != null && f3 != null && Math.Abs(f3.TimeSeconds - 1.0) < 0.001 && Math.Abs(f3.FrameTimeMs - 16.667) < 0.001 && Math.Abs((f3.GpuBusyMs ?? 0) - 15.8) < 0.001, $"{f3?.TimeSeconds} / {f3?.FrameTimeMs}");

            // 7. Telemetry + hardware
            var sys = new WindowsSystemTelemetryCollector();
            var t1 = sys.Collect();
            await Task.Delay(1100).ConfigureAwait(false);
            var t2 = sys.Collect();
            Check("telemetry.cpu", t2.CpuTotalPercent.HasValue && t2.CpuTotalPercent >= 0 && t2.CpuTotalPercent <= 100, $"{t2.CpuTotalPercent}");
            Check("telemetry.memory", t2.RamTotalMb is > 1024 && t2.RamUsedMb is > 0, $"{t2.RamUsedMb}/{t2.RamTotalMb} MB");
            Check("telemetry.network", t2.NetworkRxKbps.HasValue, $"{t2.NetworkRxKbps} kbps");
            using var lhm = new LibreHardwareMonitorCollector();
            var hw = HardwareInventoryProvider.Collect(lhm);
            Check("hardware.cpu", !string.IsNullOrWhiteSpace(hw.CpuName), hw.CpuName);
            Check("hardware.gpu", !string.IsNullOrWhiteSpace(hw.GpuName), hw.GpuName);
            Check("hardware.ram", hw.RamTotalGb > 1, $"{hw.RamTotalGb} GB — {hw.RamConfiguration}");
            Check("hardware.windows", !string.IsNullOrWhiteSpace(hw.WindowsVersion), hw.WindowsVersion);
            Check("hardware.display", hw.DisplayWidth > 0 && hw.RefreshRateHz > 0, $"{hw.DisplayWidth}x{hw.DisplayHeight}@{hw.RefreshRateHz}");
            var hs = lhm.Collect();
            Check("hardware.lhm_sample", lhm.LastError == null, lhm.LastError ?? "ok");

            // 8. Network diagnostics (loopback)
            var net = new NetworkDiagnosticsService();
            var netResult = await net.RunAsync("127.0.0.1", 3, 100, 1000).ConfigureAwait(false);
            Check("network.loopback", netResult.Sent == 3 && netResult.Received == 3 && netResult.LossPercent == 0, $"loss {netResult.LossPercent}% avg {netResult.AvgRttMs} ms");

            // 9. PresentMon capture without elevation → access denied is reported, not crashed
            if (!PresentMonCaptureService.IsElevated())
            {
                var svc = new PresentMonCaptureService();
                var csvPath = Path.Combine(outputDir, "pm-test.csv");
                var res = await svc.CaptureAsync(new PresentMonCaptureRequest
                {
                    PresentMonPath = pm.Path,
                    ProcessId = Environment.ProcessId,
                    Duration = TimeSpan.FromSeconds(2),
                    OutputCsvPath = csvPath,
                }, null, CancellationToken.None).ConfigureAwait(false);
                Check("presentmon.access_denied_handled", res.AccessDenied && res.Frames.Count == 0, res.StandardError.Split('\n').FirstOrDefault() ?? "");
            }

            // 10. Cleanup
            await repository.DeleteAllAsync().ConfigureAwait(false);
            Check("db.cleanup", await repository.CountAsync().ConfigureAwait(false) == 0, "clean");
        }
        catch (Exception ex)
        {
            failed++;
            results.Add(new { name = "exception", ok = false, detail = ex.ToString() });
        }

        var summary = new { passed, failed, total = passed + failed, timestamp = DateTimeOffset.Now, results };
        string jsonOut = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(outputDir, "selftest.json"), jsonOut);
        Console.WriteLine(jsonOut);
        return failed == 0 ? 0 : 1;
    }
}
