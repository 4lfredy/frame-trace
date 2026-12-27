namespace FrameTrace.Core;

/// <summary>Localization keys used by the diagnostic engine, reports and AI layer.</summary>
public static class TextKeys
{
    // Status
    public const string StatusNormal = "status.normal";
    public const string StatusPotentialIssue = "status.potential_issue";
    public const string StatusPerformanceInstability = "status.performance_instability";
    public const string StatusInsufficientData = "status.insufficient_data";

    // Confidence
    public const string ConfConfirmed = "conf.confirmed";
    public const string ConfHigh = "conf.high";
    public const string ConfModerate = "conf.moderate";
    public const string ConfLow = "conf.low";
    public const string ConfInsufficient = "conf.insufficient";

    // Severity
    public const string SevInfo = "sev.info";
    public const string SevLow = "sev.low";
    public const string SevMedium = "sev.medium";
    public const string SevHigh = "sev.high";
    public const string SevCritical = "sev.critical";

    // Categories
    public const string CatFramePacing = "cat.frame_pacing";
    public const string CatCpu = "cat.cpu";
    public const string CatGpu = "cat.gpu";
    public const string CatMemory = "cat.memory";
    public const string CatStorage = "cat.storage";
    public const string CatThermal = "cat.thermal";
    public const string CatNetwork = "cat.network";
    public const string CatDataQuality = "cat.data_quality";

    // Stutter kinds
    public const string StutterIsolated = "stutter.isolated";
    public const string StutterRepeated = "stutter.repeated";
    public const string StutterFreeze = "stutter.freeze";
    public const string StutterPacing = "stutter.pacing";
    public const string StutterDegradation = "stutter.degradation";

    // Findings
    public const string FindingStutterTitle = "finding.stutter.title";
    public const string FindingStutterDesc = "finding.stutter.desc";
    public const string FindingStutterCause = "finding.stutter.cause";
    public const string FindingStutterAction = "finding.stutter.action";
    public const string FindingStutterNext = "finding.stutter.next";
    public const string FindingStutterVerify = "finding.stutter.verify";

    public const string FindingPacingTitle = "finding.pacing.title";
    public const string FindingPacingDesc = "finding.pacing.desc";
    public const string FindingPacingCause = "finding.pacing.cause";

    public const string FindingCpuTitle = "finding.cpu.title";
    public const string FindingCpuDesc = "finding.cpu.desc";
    public const string FindingCpuCause = "finding.cpu.cause";
    public const string FindingCpuAction = "finding.cpu.action";
    public const string FindingCpuNext = "finding.cpu.next";
    public const string FindingCpuVerify = "finding.cpu.verify";

    public const string FindingCpuThermalTitle = "finding.cpu_thermal.title";
    public const string FindingCpuThermalDesc = "finding.cpu_thermal.desc";
    public const string FindingCpuThermalCause = "finding.cpu_thermal.cause";
    public const string FindingCpuThermalNext = "finding.cpu_thermal.next";
    public const string FindingCpuThermalVerify = "finding.cpu_thermal.verify";

    public const string FindingGpuTitle = "finding.gpu.title";
    public const string FindingGpuDesc = "finding.gpu.desc";
    public const string FindingGpuCause = "finding.gpu.cause";

    public const string FindingGpuThermalTitle = "finding.gpu_thermal.title";
    public const string FindingGpuThermalDesc = "finding.gpu_thermal.desc";
    public const string FindingGpuThermalCause = "finding.gpu_thermal.cause";

    public const string FindingMemoryTitle = "finding.memory.title";
    public const string FindingMemoryDesc = "finding.memory.desc";
    public const string FindingMemoryCause = "finding.memory.cause";
    public const string FindingMemoryNext = "finding.memory.next";
    public const string FindingMemoryVerify = "finding.memory.verify";

    public const string FindingStorageTitle = "finding.storage.title";
    public const string FindingStorageDesc = "finding.storage.desc";
    public const string FindingStorageCause = "finding.storage.cause";

    public const string FindingNetworkTitle = "finding.network.title";
    public const string FindingNetworkDesc = "finding.network.desc";
    public const string FindingNetworkCause = "finding.network.cause";

    public const string FindingShortCaptureTitle = "finding.short_capture.title";
    public const string FindingShortCaptureDesc = "finding.short_capture.desc";

    public const string FindingNoAnomalyTitle = "finding.no_anomaly.title";
    public const string FindingNoAnomalyDesc = "finding.no_anomaly.desc";

    public const string FindingHighTempTitle = "finding.high_temp.title";
    public const string FindingHighTempDesc = "finding.high_temp.desc";
    public const string FindingHighTempCause = "finding.high_temp.cause";

    public const string FindingProcessCpuTitle = "finding.process_cpu.title";
    public const string FindingProcessCpuDesc = "finding.process_cpu.desc";

    // Evidence
    public const string EvFpsAvg = "ev.fps_avg";
    public const string EvFpsLow = "ev.fps_low";
    public const string EvP95 = "ev.p95";
    public const string EvP99 = "ev.p99";
    public const string EvMedian = "ev.median";
    public const string EvStutterCount = "ev.stutter_count";
    public const string EvStutterPeak = "ev.stutter_peak";
    public const string EvCpuAvg = "ev.cpu_avg";
    public const string EvCpuCoreMax = "ev.cpu_core_max";
    public const string EvGpuAvg = "ev.gpu_avg";
    public const string EvGpuBusy = "ev.gpu_busy";
    public const string EvCpuTemp = "ev.cpu_temp";
    public const string EvGpuTemp = "ev.gpu_temp";
    public const string EvCpuFreqDrop = "ev.cpu_freq_drop";
    public const string EvGpuClockDrop = "ev.gpu_clock_drop";
    public const string EvRamUsed = "ev.ram_used";
    public const string EvRamAvail = "ev.ram_avail";
    public const string EvCommit = "ev.commit";
    public const string EvDiskActive = "ev.disk_active";
    public const string EvNetLoss = "ev.net_loss";
    public const string EvNetJitter = "ev.net_jitter";
    public const string EvNetRtt = "ev.net_rtt";
    public const string EvPacing = "ev.pacing";
    public const string EvSlowFrames = "ev.slow_frames";
    public const string EvFrameCount = "ev.frame_count";
    public const string EvDuration = "ev.duration";
    public const string EvEventTime = "ev.event_time";
    public const string EvEventCpu = "ev.event_cpu";
    public const string EvEventGpu = "ev.event_gpu";
    public const string EvEventCpuTemp = "ev.event_cpu_temp";
    public const string EvEventGpuTemp = "ev.event_gpu_temp";
    public const string EvEventRam = "ev.event_ram";
    public const string EvProcessCpu = "ev.process_cpu";
    public const string EvGpuMem = "ev.gpu_mem";
    public const string EvContraGpuHigh = "ev.contra_gpu_high";
    public const string EvContraTempNormal = "ev.contra_temp_normal";
    public const string EvContraNoClockDrop = "ev.contra_no_clock_drop";
    public const string EvContraRamOk = "ev.contra_ram_ok";
    public const string EvContraDiskLow = "ev.contra_disk_low";

    // Missing measurements
    public const string MissCpuTemp = "miss.cpu_temp";
    public const string MissGpuTemp = "miss.gpu_temp";
    public const string MissGpuBusy = "miss.gpu_busy";
    public const string MissCpuPower = "miss.cpu_power";
    public const string MissProchot = "miss.prochot";
    public const string MissPageFaults = "miss.page_faults";
    public const string MissPerProcessIo = "miss.per_process_io";
    public const string MissNetwork = "miss.network";
    public const string MissGameServerLatency = "miss.game_server_latency";
    public const string MissGpuClock = "miss.gpu_clock";
    public const string MissCpuClock = "miss.cpu_clock";
    public const string MissRam = "miss.ram";

    // Limitations
    public const string LimSynthetic = "lim.synthetic";
    public const string LimNoAdmin = "lim.no_admin";
    public const string LimIcmp = "lim.icmp";
    public const string LimNoNetwork = "lim.no_network";
    public const string LimPresentMon = "lim.presentmon";
    public const string LimShortCapture = "lim.short_capture";
    public const string LimSyntheticNeverReal = "lim.synthetic_never_real";

    // Recommendations
    public const string RecBackgroundTitle = "rec.background.title";
    public const string RecBackgroundWhy = "rec.background.why";
    public const string RecBackgroundCheck = "rec.background.check";
    public const string RecBackgroundConfirm = "rec.background.confirm";

    public const string RecThermalTitle = "rec.thermal.title";
    public const string RecThermalWhy = "rec.thermal.why";
    public const string RecThermalCheck = "rec.thermal.check";
    public const string RecThermalConfirm = "rec.thermal.confirm";

    public const string RecBaselineTitle = "rec.baseline.title";
    public const string RecBaselineWhy = "rec.baseline.why";
    public const string RecBaselineCheck = "rec.baseline.check";
    public const string RecBaselineConfirm = "rec.baseline.confirm";

    public const string RecGraphicsTitle = "rec.graphics.title";
    public const string RecGraphicsWhy = "rec.graphics.why";
    public const string RecGraphicsCheck = "rec.graphics.check";
    public const string RecGraphicsConfirm = "rec.graphics.confirm";

    public const string RecMemoryTitle = "rec.memory.title";
    public const string RecMemoryWhy = "rec.memory.why";
    public const string RecMemoryCheck = "rec.memory.check";
    public const string RecMemoryConfirm = "rec.memory.confirm";

    public const string RecStorageTitle = "rec.storage.title";
    public const string RecStorageWhy = "rec.storage.why";
    public const string RecStorageCheck = "rec.storage.check";
    public const string RecStorageConfirm = "rec.storage.confirm";

    public const string RecNetworkTitle = "rec.network.title";
    public const string RecNetworkWhy = "rec.network.why";
    public const string RecNetworkCheck = "rec.network.check";
    public const string RecNetworkConfirm = "rec.network.confirm";

    public const string RecDriverTitle = "rec.driver.title";
    public const string RecDriverWhy = "rec.driver.why";
    public const string RecDriverCheck = "rec.driver.check";
    public const string RecDriverConfirm = "rec.driver.confirm";

    public const string RecCaptureLongerTitle = "rec.capture_longer.title";
    public const string RecCaptureLongerWhy = "rec.capture_longer.why";
    public const string RecCaptureLongerCheck = "rec.capture_longer.check";
    public const string RecCaptureLongerConfirm = "rec.capture_longer.confirm";

    public const string RecVerifyTitle = "rec.verify.title";
    public const string RecVerifyWhy = "rec.verify.why";
    public const string RecVerifyCheck = "rec.verify.check";
    public const string RecVerifyConfirm = "rec.verify.confirm";

    // Summary
    public const string SummaryNormal = "summary.normal";
    public const string SummaryPotentialIssue = "summary.potential_issue";
    public const string SummaryPerformanceInstability = "summary.performance_instability";
    public const string SummaryInsufficientData = "summary.insufficient_data";

    // Baseline
    public const string VerdictImproved = "verdict.improved";
    public const string VerdictRegressed = "verdict.regressed";
    public const string VerdictNoChange = "verdict.no_change";
    public const string VerdictNotComparable = "verdict.not_comparable";
    public const string WarnDifferentGame = "warn.different_game";
    public const string WarnDifferentResolution = "warn.different_resolution";
    public const string WarnShortDuration = "warn.short_duration";
    public const string WarnDurationMismatch = "warn.duration_mismatch";
    public const string WarnDifferentMode = "warn.different_mode";
    public const string WarnDifferentRefresh = "warn.different_refresh";

    // AI
    public const string AiReasonDisabled = "ai.reason.disabled";
    public const string AiReasonNoConsent = "ai.reason.no_consent";
    public const string AiReasonNoKey = "ai.reason.no_key";
    public const string AiReasonError = "ai.reason.error";
    public const string AiReasonOk = "ai.reason.ok";

    // Report
    public const string ReportTitle = "report.title";
    public const string ReportGenerated = "report.generated";
    public const string ReportSession = "report.session";
    public const string ReportGame = "report.game";
    public const string ReportDuration = "report.duration";
    public const string ReportMode = "report.mode";
    public const string ReportModePresentMon = "report.mode.presentmon";
    public const string ReportModeSynthetic = "report.mode.synthetic";
    public const string ReportHardware = "report.hardware";
    public const string ReportTestConditions = "report.test_conditions";
    public const string ReportKeyStats = "report.key_stats";
    public const string ReportCharts = "report.charts";
    public const string ReportFindings = "report.findings";
    public const string ReportRecommendations = "report.recommendations";
    public const string ReportLimitations = "report.limitations";
    public const string ReportNotes = "report.notes";
    public const string ReportNoFindings = "report.no_findings";
    public const string ReportConfidence = "report.confidence";
    public const string ReportSeverity = "report.severity";
    public const string ReportEvidence = "report.evidence";
    public const string ReportContradicting = "report.contradicting";
    public const string ReportMissing = "report.missing";
    public const string ReportCause = "report.cause";
    public const string ReportAction = "report.action";
    public const string ReportNextTest = "report.next_test";
    public const string ReportVerification = "report.verification";
    public const string ReportWhy = "report.why";
    public const string ReportCheck = "report.check";
    public const string ReportConfirm = "report.confirm";
    public const string ReportFrameChart = "report.frame_chart";
    public const string ReportCpuChart = "report.cpu_chart";
    public const string ReportGpuChart = "report.gpu_chart";
    public const string ReportTempChart = "report.temp_chart";
    public const string ReportRamChart = "report.ram_chart";
    public const string ReportStutterTimeline = "report.stutter_timeline";
    public const string ReportSyntheticNotice = "report.synthetic_notice";
    public const string ReportFooter = "report.footer";
    public const string ReportSummary = "report.summary";
    public const string ReportStatus = "report.status";
    public const string ReportNoData = "report.no_data";

    // Local explanation
    public const string ExplainTitle = "explain.title";
    public const string ExplainKeyNumbers = "explain.key_numbers";
    public const string ExplainFindings = "explain.findings";
    public const string ExplainRecs = "explain.recs";
    public const string ExplainLimits = "explain.limits";
    public const string ExplainFooter = "explain.footer";
    public const string ExplainNoFindings = "explain.no_findings";
    public const string ExplainEvidence = "explain.evidence";
    public const string ExplainContradicting = "explain.contradicting";
    public const string ExplainMissing = "explain.missing";
    public const string ExplainNextTest = "explain.next_test";
    public const string ExplainVerification = "explain.verification";
    public const string ExplainWhy = "explain.why";
    public const string ExplainCheck = "explain.check";
    public const string ExplainConfirm = "explain.confirm";
    public const string ExplainSynthetic = "explain.synthetic";
}
